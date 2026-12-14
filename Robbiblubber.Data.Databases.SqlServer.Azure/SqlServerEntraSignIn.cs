namespace Robbiblubber.Data.Databases.SqlServer.Azure;

using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

using global::Azure.Core;
using global::Azure.Identity;
using global::Azure.Identity.Broker;

using Microsoft.Data.SqlClient;

using Robbiblubber.Localization;



/// <summary>This class signs in to Azure SQL Database, Azure SQL Managed Instance, Microsoft Fabric and SQL Server with Azure Arc
///          with Microsoft Entra ID (<see cref="SqlServerAuthentication.ENTRA_ID"/>).</summary>
/// <remarks><para>The connection sends an access token of Microsoft Entra ID for the resource that the server names, usually
///          <see cref="DEFAULT_RESOURCE"/>; <see cref="SqlServerProvider.EntraMode"/> chooses how it is obtained. The token
///          names the Entra user, group, managed identity or application, which needs a login or a contained user in the
///          server.</para>
///          <para>Without <see cref="SqlServerProvider.EntraTenant"/>, the tenant that the server names in its authority is used,
///          so guest accounts sign in to the tenant of the server.</para>
///          <para>Credentials and tokens are kept for the lifetime of the application, per settings, so the user signs in only once;
///          a token is renewed five minutes before it expires.</para>
///          <para>Interactive sign-in uses the Web Account Manager on Windows, with the window of
///          <see cref="DbSignIn.ParentWindow"/>, and the system browser elsewhere. The device code is shown with
///          <see cref="DbSignIn.MessageHandler"/>, or on the standard error stream.</para></remarks>
public sealed class SqlServerEntraSignIn: ISqlServerSignIn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resource of Azure SQL, used when the server names none.</summary>
	public const string DEFAULT_RESOURCE = "https://database.windows.net/";

	/// <summary>Suffix that makes a scope of a resource.</summary>
	public const string SCOPE_SUFFIX = "/.default";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Time before the expiry of a token when it is renewed.</summary>
	private static readonly TimeSpan _RENEW = TimeSpan.FromMinutes(5);

	/// <summary>Tenants that are no tenant of their own.</summary>
	private static readonly string[] _COMMON = ["common", "organizations", "consumers"];

	/// <summary>Credentials and tokens by their keys.</summary>
	private static readonly ConcurrentDictionary<string, _Entry> _Entries = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Function that creates the credential for a provider and a tenant.</summary>
	private readonly Func<SqlServerProvider, string?, TokenCredential> _Factory;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public SqlServerEntraSignIn(): this(CreateCredential)
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="factory">Function that creates the credential for a provider and a tenant (NULL for the home tenant), for
	///                       example for tests.</param>
	public SqlServerEntraSignIn(Func<SqlServerProvider, string?, TokenCredential> factory)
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
	private static string? _OrNull(string? value)
	{
		value = value?.Trim();
		return (string.IsNullOrEmpty(value) ? null : value);
	}


	/// <summary>Gets the key of the settings of a provider; providers with the same key share credential and tokens.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="tenant">Tenant, NULL for the home tenant.</param>
	/// <returns>Returns the key.</returns>
	private static string _GetKey(SqlServerProvider provider, string? tenant)
	{
		string secret = ((provider.EntraMode == SqlServerEntraMode.CLIENT_SECRET) ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(provider.ClientSecret))) : string.Empty);
		string hint = ((provider.EntraMode == SqlServerEntraMode.INTERACTIVE) ? provider.Username.Trim().ToLowerInvariant() : string.Empty);
		return string.Join("\n", provider.EntraMode, (tenant ?? string.Empty).ToLowerInvariant(), provider.EntraClientId.Trim().ToLowerInvariant(), secret, hint);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the tenant of a connection: <see cref="SqlServerProvider.EntraTenant"/>, otherwise the tenant of the
	///          authority that the server names.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="authority">Authority, for example <c>https://login.microsoftonline.com/&lt;tenant&gt;</c>; NULL or empty for
	///                         none.</param>
	/// <returns>Returns the tenant, NULL for the home tenant of the account.</returns>
	public static string? GetTenant(SqlServerProvider provider, string? authority)
	{
		ArgumentNullException.ThrowIfNull(provider);

		string? rval = _OrNull(provider.EntraTenant);
		if((rval is null) && Uri.TryCreate(_OrNull(authority), UriKind.Absolute, out Uri? uri))
		{
			rval = _OrNull(uri.AbsolutePath.Trim('/').Split('/')[0]);
			if((rval is not null) && _COMMON.Contains(rval, StringComparer.OrdinalIgnoreCase)) { rval = null; }
		}
		return rval;
	}


	/// <summary>Gets the scope of the tokens for a resource, as SqlClient forms it.</summary>
	/// <param name="resource">Resource that the server names, NULL or empty for <see cref="DEFAULT_RESOURCE"/>.</param>
	/// <returns>Returns the scope, for example <c>https://database.windows.net//.default</c>.</returns>
	public static string GetScope(string? resource)
	{
		string rval = (_OrNull(resource) ?? DEFAULT_RESOURCE);
		return (rval.EndsWith(SCOPE_SUFFIX, StringComparison.Ordinal) ? rval : (rval + SCOPE_SUFFIX));
	}


	/// <summary>Creates the credential for the settings of a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="tenant">Tenant, NULL for the home tenant of the account (<see cref="GetTenant"/>).</param>
	/// <returns>Returns the credential.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the settings for a client secret are incomplete.</exception>
	public static TokenCredential CreateCredential(SqlServerProvider provider, string? tenant)
	{
		ArgumentNullException.ThrowIfNull(provider);

		tenant = _OrNull(tenant);
		string? client = _OrNull(provider.EntraClientId);

		switch(provider.EntraMode)
		{
			case SqlServerEntraMode.INTERACTIVE:
				InteractiveBrowserCredentialOptions iopt = (OperatingSystem.IsWindows() ? new InteractiveBrowserCredentialBrokerOptions(_GetParentWindow()) : new InteractiveBrowserCredentialOptions());
				iopt.TenantId = tenant;
				if(client is not null) { iopt.ClientId = client; }
				if(provider.Username.Trim().Length > 0) { iopt.LoginHint = provider.Username.Trim(); }
				return new InteractiveBrowserCredential(iopt);
			case SqlServerEntraMode.DEVICE_CODE:
				DeviceCodeCredentialOptions dopt = new() { TenantId = tenant, DeviceCodeCallback = _ShowDeviceCodeAsync };
				if(client is not null) { dopt.ClientId = client; }
				return new DeviceCodeCredential(dopt);
			case SqlServerEntraMode.CLIENT_SECRET:
				if((tenant is null) || (client is null) || (provider.ClientSecret.Length == 0))
				{
					throw new InvalidOperationException("sqlserver:signin.error.clientsecret".LookUp("Signing in with a client secret needs the Entra tenant, the Entra client ID and the client secret."));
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
	// [interface] ISqlServerSignIn                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the way of signing in that this class implements.</summary>
	public SqlServerAuthentication Authentication
	{
		get { return SqlServerAuthentication.ENTRA_ID; }
	}


	/// <summary>Gets the access token of Microsoft Entra ID for a connection.</summary>
	/// <param name="provider">Provider with the settings of the connection.</param>
	/// <param name="resource">Resource that the server asks the token for.</param>
	/// <param name="authority">Authority that the server names, NULL or empty for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the access token with its expiry.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the settings are incomplete or no token can be obtained.</exception>
	public async ValueTask<SqlAuthenticationToken> GetTokenAsync(SqlServerProvider provider, string resource, string? authority, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(provider);

		string? tenant = GetTenant(provider, authority);
		string scope = GetScope(resource);

		_Entry entry = _Entries.GetOrAdd(_GetKey(provider, tenant), _ => new _Entry());
		await entry.Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			if(entry.Tokens.TryGetValue(scope, out AccessToken t) && (t.ExpiresOn - _RENEW > DateTimeOffset.UtcNow)) { return new SqlAuthenticationToken(t.Token, t.ExpiresOn); }

			entry.Credential ??= _Factory(provider, tenant);
			try
			{
				AccessToken token = await entry.Credential.GetTokenAsync(new TokenRequestContext([scope]), cancellationToken).ConfigureAwait(false);
				entry.Tokens[scope] = token;
				return new SqlAuthenticationToken(token.Token, token.ExpiresOn);
			}
			catch(AuthenticationFailedException ex)
			{
				throw new InvalidOperationException("sqlserver:signin.error.failed".LookUp("Signing in with $name failed: $message", ("name", "sqlserver:setting.authentication.entra_id".LookUp("Microsoft Entra ID")), ("message", ex.Message)), ex);
			}
		}
		finally { entry.Lock.Release(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Entry                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class holds the credential and the tokens of a key.</summary>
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


		/// <summary>Gets the last tokens by their scopes.</summary>
		public Dictionary<string, AccessToken> Tokens
		{
			get;
		} = new(StringComparer.Ordinal);
	}
}
