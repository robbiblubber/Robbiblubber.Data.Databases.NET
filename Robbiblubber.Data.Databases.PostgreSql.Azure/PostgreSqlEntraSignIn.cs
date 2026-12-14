namespace Robbiblubber.Data.Databases.PostgreSql.Azure;

using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

using global::Azure.Core;
using global::Azure.Identity;
using global::Azure.Identity.Broker;

using Npgsql;

using Robbiblubber.Localization;



/// <summary>This class signs in to Azure Database for PostgreSQL with Microsoft Entra ID
///          (<see cref="PostgreSqlAuthentication.ENTRA_ID"/>).</summary>
/// <remarks><para>The password of a connection is an access token of Microsoft Entra ID for the scope <see cref="SCOPE"/>;
///          <see cref="PostgreSqlProvider.EntraMode"/> chooses how it is obtained. The user name is the name of the Entra user,
///          group, managed identity or application in the server.</para>
///          <para>Credentials and tokens are kept for the lifetime of the application, per settings, so the user signs in only once;
///          a token is renewed five minutes before it expires.</para>
///          <para>Interactive sign-in uses the Web Account Manager on Windows, with the window of
///          <see cref="DbSignIn.ParentWindow"/>, and the system browser elsewhere. The device code is shown with
///          <see cref="DbSignIn.MessageHandler"/>, or on the standard error stream.</para></remarks>
public sealed class PostgreSqlEntraSignIn: IPostgreSqlSignIn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Scope of the access tokens for Azure Database for PostgreSQL.</summary>
	public const string SCOPE = "https://ossrdbms-aad.database.windows.net/.default";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Time before the expiry of a token when it is renewed.</summary>
	private static readonly TimeSpan _RENEW = TimeSpan.FromMinutes(5);

	/// <summary>Credentials by their keys.</summary>
	private static readonly ConcurrentDictionary<string, _Entry> _Entries = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Function that creates the credential for a provider.</summary>
	private readonly Func<PostgreSqlProvider, TokenCredential> _Factory;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public PostgreSqlEntraSignIn(): this(CreateCredential)
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="factory">Function that creates the credential for a provider, for example for tests.</param>
	public PostgreSqlEntraSignIn(Func<PostgreSqlProvider, TokenCredential> factory)
	{
		ArgumentNullException.ThrowIfNull(factory);
		_Factory = factory;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the foreground window.</summary>
	/// <returns>Returns the window handle.</returns>
	[SupportedOSPlatform("windows")]
	[DllImport("user32.dll", EntryPoint = "GetForegroundWindow")]
	private static extern nint _GetForegroundWindow();


	/// <summary>Gets the window that owns the sign-in window of the Web Account Manager.</summary>
	/// <returns>Returns the window handle.</returns>
	[SupportedOSPlatform("windows")]
	private static nint _GetParentWindow()
	{
		nint rval = (DbSignIn.ParentWindow?.Invoke() ?? 0);
		return ((rval == 0) ? _GetForegroundWindow() : rval);
	}


	/// <summary>Shows a device code message through <see cref="DbSignIn.MessageHandler"/>, or on the standard error stream if no
	///          handler is set.</summary>
	/// <param name="info">Device code.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the message has been shown.</returns>
	private static Task _ShowDeviceCodeAsync(DeviceCodeInfo info, CancellationToken cancellationToken)
	{
		if(DbSignIn.MessageHandler is Func<string, CancellationToken, Task> handler) { return handler(info.Message, cancellationToken); }
		return Console.Error.WriteLineAsync(info.Message);
	}


	/// <summary>Returns a trimmed setting, or NULL if it is empty.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the value or NULL.</returns>
	private static string? _OrNull(string value)
	{
		value = value.Trim();
		return ((value.Length == 0) ? null : value);
	}


	/// <summary>Gets the key of the settings of a provider; providers with the same key share credential and token.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the key.</returns>
	private static string _GetKey(PostgreSqlProvider provider)
	{
		string secret = ((provider.EntraMode == PostgreSqlEntraMode.CLIENT_SECRET) ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(provider.ClientSecret))) : string.Empty);
		return string.Join("\n", provider.EntraMode, provider.EntraTenant.Trim().ToLowerInvariant(), provider.EntraClientId.Trim().ToLowerInvariant(), secret);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the credential for the settings of a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the credential.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the settings for a client secret are incomplete.</exception>
	public static TokenCredential CreateCredential(PostgreSqlProvider provider)
	{
		ArgumentNullException.ThrowIfNull(provider);

		string? tenant = _OrNull(provider.EntraTenant);
		string? client = _OrNull(provider.EntraClientId);

		switch(provider.EntraMode)
		{
			case PostgreSqlEntraMode.INTERACTIVE:
				InteractiveBrowserCredentialOptions iopt = (OperatingSystem.IsWindows() ? new InteractiveBrowserCredentialBrokerOptions(_GetParentWindow()) : new InteractiveBrowserCredentialOptions());
				iopt.TenantId = tenant;
				if(client is not null) { iopt.ClientId = client; }
				if(provider.Username.Trim().Length > 0) { iopt.LoginHint = provider.Username.Trim(); }
				return new InteractiveBrowserCredential(iopt);
			case PostgreSqlEntraMode.DEVICE_CODE:
				DeviceCodeCredentialOptions dopt = new() { TenantId = tenant, DeviceCodeCallback = _ShowDeviceCodeAsync };
				if(client is not null) { dopt.ClientId = client; }
				return new DeviceCodeCredential(dopt);
			case PostgreSqlEntraMode.CLIENT_SECRET:
				if((tenant is null) || (client is null) || (provider.ClientSecret.Length == 0))
				{
					throw new InvalidOperationException("postgresql:signin.error.clientsecret".LookUp("Signing in with a client secret needs the Entra tenant, the Entra client ID and the client secret."));
				}
				return new ClientSecretCredential(tenant, client, provider.ClientSecret);
			default:
				DefaultAzureCredentialOptions opt = new() { ExcludeInteractiveBrowserCredential = true };
				if(tenant is not null) { opt.TenantId = tenant; }
				if(client is not null) { opt.ManagedIdentityClientId = client; }
				return new DefaultAzureCredential(opt);
		}
	}


	/// <summary>Forgets all credentials and tokens, so the next connection signs in again.</summary>
	public static void Reset()
	{
		_Entries.Clear();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IPostgreSqlSignIn                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the way of signing in that this class implements.</summary>
	public PostgreSqlAuthentication Authentication
	{
		get { return PostgreSqlAuthentication.ENTRA_ID; }
	}


	/// <summary>Gets the password for a connection: an access token of Microsoft Entra ID.</summary>
	/// <param name="provider">Provider with the settings of the connection.</param>
	/// <param name="settings">Settings of the connection that is opened.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the access token.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the settings are incomplete or no token can be obtained.</exception>
	public async ValueTask<string> GetPasswordAsync(PostgreSqlProvider provider, NpgsqlConnectionStringBuilder settings, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(provider);

		if(string.IsNullOrWhiteSpace(settings.Username))
		{
			throw new InvalidOperationException("postgresql:signin.error.username".LookUp("Signing in with $name needs a user name.", ("name", "postgresql:setting.authentication.entra_id".LookUp("Microsoft Entra ID"))));
		}

		_Entry entry = _Entries.GetOrAdd(_GetKey(provider), _ => new _Entry());
		await entry.Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			if((entry.Token is AccessToken t) && (t.ExpiresOn - _RENEW > DateTimeOffset.UtcNow)) { return t.Token; }

			entry.Credential ??= _Factory(provider);
			try
			{
				AccessToken token = await entry.Credential.GetTokenAsync(new TokenRequestContext([SCOPE]), cancellationToken).ConfigureAwait(false);
				entry.Token = token;
				return token.Token;
			}
			catch(AuthenticationFailedException ex)
			{
				throw new InvalidOperationException("postgresql:signin.error.failed".LookUp("Signing in with $name failed: $message", ("name", "postgresql:setting.authentication.entra_id".LookUp("Microsoft Entra ID")), ("message", ex.Message)), ex);
			}
		}
		finally { entry.Lock.Release(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Entry                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class holds the credential and the token of a key.</summary>
	private sealed class _Entry
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the lock of the entry, so only one connection signs in at a time.</summary>
		public SemaphoreSlim Lock
		{
			get;
		} = new(1, 1);


		/// <summary>Gets or sets the credential, NULL before the first sign-in.</summary>
		public TokenCredential? Credential
		{
			get; set;
		}


		/// <summary>Gets or sets the last token, NULL for none.</summary>
		public AccessToken? Token
		{
			get; set;
		}
	}
}
