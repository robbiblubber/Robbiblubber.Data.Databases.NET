namespace Robbiblubber.Data.Databases.SharepointTables;

using System.Data;
using System.Data.Common;
using System.Net.Http;

using Robbiblubber.Data.SharepointTables;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class implements a provider for the lists of a SharePoint site, through Microsoft Graph.</summary>
/// <remarks><para>The lists of the site are the tables; the SQL language is the subset of the driver
///          <see cref="SharepointConnection"/> (see <see cref="SharepointLanguage"/>).</para>
///          <para>The connection signs in to Microsoft Entra ID when it is opened (see <see cref="Authentication"/>); connections
///          with the same sign-in settings share their tokens, so the user signs in once. Sign-in messages, for example the device
///          code, are shown through <see cref="DbSignIn"/>.</para>
///          <para>SharePoint lists do not support transactions: every statement takes effect immediately, and
///          <see cref="BeginTransactionAsync"/> throws a <see cref="NotSupportedException"/>.</para>
///          <para>If <see cref="DbProviderBase.EnhancedConnectionString"/> is set, the other settings are ignored.</para></remarks>
public sealed class SharepointProvider: DbProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Connects the sign-in of the driver with <see cref="DbSignIn"/>.</summary>
	static SharepointProvider()
	{
		SharepointTokenProvider.ParentWindow ??= () => (DbSignIn.ParentWindow?.Invoke() ?? 0);
		SharepointTokenProvider.DeviceCodeHandler ??= _ShowSignInMessageAsync;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a device code message through <see cref="DbSignIn.MessageHandler"/>, or on the standard error stream if no
	///          handler is set.</summary>
	/// <param name="message">Message.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the message has been shown.</returns>
	private static Task _ShowSignInMessageAsync(string message, CancellationToken cancellationToken)
	{
		if(DbSignIn.MessageHandler is Func<string, CancellationToken, Task> handler) { return handler(message, cancellationToken); }
		return Console.Error.WriteLineAsync(message);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the site, a URL like <c>https://contoso.sharepoint.com/sites/team</c>.</summary>
	[DbSetting("sharepoint:setting.site", "Site", Order = 100, Required = true,
			   Description = "Address of the SharePoint site, for example https://contoso.sharepoint.com/sites/team.")]
	public string Site
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the client ID of the app registration in Microsoft Entra ID.</summary>
	[DbSetting("sharepoint:setting.clientid", "Client ID", Order = 110, Required = true,
			   Description = "Application (client) ID of the app registration in Microsoft Entra ID.")]
	public string ClientId
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the tenant (domain or ID); empty derives it from the site.</summary>
	[DbSetting("sharepoint:setting.tenant", "Tenant", Order = 120, Description = "Domain or ID of the tenant. Empty derives it from the site.")]
	public string Tenant
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the way the connection signs in.</summary>
	[DbSetting("sharepoint:setting.authentication", "Sign-in", Order = 130)]
	public SharepointAuthentication Authentication
	{
		get; set;
	} = SharepointAuthentication.INTERACTIVE;


	/// <summary>Gets or sets the client secret, for <see cref="SharepointAuthentication.CLIENT_SECRET"/>.</summary>
	[DbSecret]
	[DbSetting("sharepoint:setting.clientsecret", "Client secret", Order = 140, Required = true)]
	[DbSettingCondition(nameof(Authentication), SharepointAuthentication.CLIENT_SECRET)]
	public string ClientSecret
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the certificate file (PFX), for <see cref="SharepointAuthentication.CERTIFICATE"/>.</summary>
	[DbSetting("sharepoint:setting.certificatefile", "Certificate file", Order = 150, Editor = DbSettingEditor.FILE, Filter = "PFX|*.pfx;*.p12|*|*.*")]
	[DbSettingCondition(nameof(Authentication), SharepointAuthentication.CERTIFICATE)]
	public string CertificateFile
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the password of the certificate file.</summary>
	[DbSecret]
	[DbSetting("sharepoint:setting.certificatepassword", "Certificate password", Order = 160)]
	[DbSettingCondition(nameof(Authentication), SharepointAuthentication.CERTIFICATE)]
	public string CertificatePassword
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the thumbprint of a certificate in the store of the current user, instead of a file.</summary>
	[DbSetting("sharepoint:setting.certificatethumbprint", "Certificate thumbprint", Order = 170,
			   Description = "A certificate in the store of the current user, instead of a file.")]
	[DbSettingCondition(nameof(Authentication), SharepointAuthentication.CERTIFICATE)]
	public string CertificateThumbprint
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the interactive sign-in uses the Web Account Manager of Windows.</summary>
	/// <remarks>The app registration then needs the redirect URI <c>ms-appx-web://microsoft.aad.brokerplugin/&lt;client ID&gt;</c>.
	///          The default is FALSE.</remarks>
	[DbSetting("sharepoint:setting.usebroker", "Sign in with the Windows account (Web Account Manager)", Order = 800, Group = "databases:group.advanced", GroupText = "Advanced")]
	[DbSettingCondition(nameof(Authentication), SharepointAuthentication.INTERACTIVE)]
	public bool UseBroker
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if tokens are cached in a protected file of the user, so that the user does not have to sign in again
	///          after a restart.</summary>
	[DbSetting("sharepoint:setting.tokencache", "Remember the sign-in", Order = 810, Group = "databases:group.advanced", GroupText = "Advanced")]
	[DbSettingCondition(nameof(Authentication), SharepointAuthentication.INTERACTIVE, SharepointAuthentication.DEVICE_CODE)]
	public bool TokenCache
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the redirect URI of the interactive sign-in without broker; empty uses <c>http://localhost</c>.</summary>
	[DbSetting("sharepoint:setting.redirecturi", "Redirect URI", Order = 820, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "Empty uses http://localhost.")]
	[DbSettingCondition(nameof(Authentication), SharepointAuthentication.INTERACTIVE)]
	public string RedirectUri
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the scopes, separated by spaces; empty requests the permissions of the app registration.</summary>
	[DbSetting("sharepoint:setting.scopes", "Scopes", Order = 830, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "Separated by spaces. Empty requests the permissions of the app registration.")]
	public string Scopes
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the number of items requested per page.</summary>
	[DbSetting("sharepoint:setting.pagesize", "Items per request", Order = 840, Group = "databases:group.advanced", GroupText = "Advanced")]
	public int PageSize
	{
		get; set;
	} = 500;


	/// <summary>Gets or sets the timeout of a request in seconds.</summary>
	[DbSetting("sharepoint:setting.timeout", "Timeout (seconds)", Order = 850, Group = "databases:group.advanced", GroupText = "Advanced")]
	public int Timeout
	{
		get; set;
	} = 100;


	/// <summary>Gets or sets the token provider of new connections; NULL uses the shared token provider of the sign-in settings.</summary>
	/// <remarks>For tests and applications that sign in in their own way. The property is not saved and not cloned.</remarks>
	[Ddn.Ignore]
	public ISharepointTokenProvider? TokenProvider
	{
		get; set;
	}


	/// <summary>Gets or sets the HTTP message handler of new connections, for example for a proxy or for tests; NULL uses the
	///          shared handler of the driver.</summary>
	/// <remarks>The property is not saved and not cloned.</remarks>
	[Ddn.Ignore]
	public HttpMessageHandler? MessageHandler
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Signs out: the cached accounts and tokens of the sign-in settings are removed, so the next connection signs in
	///          again.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the user has been signed out.</returns>
	public async Task SignOutAsync(CancellationToken cancellationToken = default)
	{
		ISharepointTokenProvider tokens = (TokenProvider ?? SharepointTokenProvider.Get(ConnectionString));
		await tokens.SignOutAsync(cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderBase                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override IReadOnlyList<string> _SecretKeywords
	{
		get { return ["Client Secret", "Certificate Password"]; }
	}


	/// <inheritdoc/>
	/// <remarks>The sign-in with a certificate needs a certificate file or a thumbprint.</remarks>
	protected override void _ValidateSettings(ICollection<DbSettingIssue> issues)
	{
		if((Authentication == SharepointAuthentication.CERTIFICATE) && (CertificateFile.Trim().Length == 0) && (CertificateThumbprint.Trim().Length == 0))
		{
			issues.Add(new(nameof(CertificateFile), "sharepoint:error.certificate".LookUp("Please enter a certificate file or thumbprint.")));
		}
	}


	/// <inheritdoc/>
	protected override string _BuildConnectionString()
	{
		SharepointConnectionStringBuilder rval = new()
		{
			Site = Site.Trim(),
			ClientId = ClientId.Trim(),
			Tenant = Tenant.Trim(),
			Authentication = Authentication,
			ClientSecret = ClientSecret,
			CertificateFile = CertificateFile.Trim(),
			CertificatePassword = CertificatePassword,
			CertificateThumbprint = CertificateThumbprint.Trim(),
			UseBroker = UseBroker,
			TokenCache = TokenCache,
			RedirectUri = RedirectUri.Trim(),
			Scopes = Scopes.Trim()
		};
		if(PageSize > 0) { rval.PageSize = PageSize; }
		if(Timeout > 0) { rval.Timeout = Timeout; }

		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		return new SharepointConnection(connectionString) { TokenProvider = TokenProvider, MessageHandler = MessageHandler };
	}


	/// <inheritdoc/>
	protected override ICatalog _CreateCatalog()
	{
		return new SharepointCatalog(this);
	}


	/// <inheritdoc/>
	/// <exception cref="NotSupportedException">Always thrown; SharePoint lists do not support transactions.</exception>
	public override Task<DbTransaction> BeginTransactionAsync(IsolationLevel? isolationLevel = null, CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException("databases:error.notransactions".LookUp("This database does not support transactions; every statement takes effect immediately."));
	}
}
