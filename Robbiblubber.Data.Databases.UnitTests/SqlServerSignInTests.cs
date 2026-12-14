namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;
using System.Reflection;

using Azure.Core;
using Azure.Identity;

using Microsoft.Data.SqlClient;

using Robbiblubber.Data.Databases.SqlServer;
using Robbiblubber.Data.Databases.SqlServer.Azure;



/// <summary>This class tests the cloud sign-in of SQL Server: the registry of the sign-ins, the token callback of the provider, and
///          the add-on for Microsoft Entra ID.</summary>
/// <remarks>The tests run without a cloud. The test with a server runs only if the environment variable
///          <c>RQOON_TEST_SQLSERVER</c> holds a connection string; a server without Entra ID never asks for a token, so it only
///          shows that the connection is refused without a login.</remarks>
[TestFixture]
[NonParallelizable]
public class SqlServerSignInTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_SQLSERVER";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes registered sign-ins and forgets cached credentials and tokens.</summary>
	[SetUp]
	[TearDown]
	public void Reset()
	{
		SqlServerSignIns.Unregister(SqlServerAuthentication.ENTRA_ID);
		SqlServerEntraSignIn.Reset();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the connection of a provider, as it is opened.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the connection.</returns>
	private static SqlConnection _CreateConnection(SqlServerProvider provider)
	{
		MethodInfo m = typeof(SqlServerProvider).GetMethod("_CreateConnection", BindingFlags.Instance | BindingFlags.NonPublic)!;
		try { return (SqlConnection) m.Invoke(provider, [provider.ConnectionString])!; }
		catch(TargetInvocationException ex) { throw ex.InnerException!; }
	}



	/// <summary>Creates the parameters that SqlClient passes to the token callback.</summary>
	/// <param name="resource">Resource.</param>
	/// <param name="authority">Authority, NULL for none.</param>
	/// <returns>Returns the parameters.</returns>
	private static SqlAuthenticationParameters _Parameters(string resource, string? authority)
	{
		return new SqlAuthenticationParameters(SqlAuthenticationMethod.NotSpecified, "db.database.windows.net", "sales", resource, authority!, null!, null!, Guid.NewGuid(), 15);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: provider                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the cloud settings are settings of the provider, in their own group.</summary>
	[Test]
	public void Settings_Cloud()
	{
		DbProviders.Register(new SqlServerProviderDescriptor());
		DbProviderSetting[] cloud = DbProviders.Find("sqlserver")!.Settings.Where(m => m.Group == "sqlserver:group.cloud").ToArray();

		Assert.That(cloud.Select(m => m.Name), Is.EqualTo(new[] { "EntraMode", "EntraTenant", "EntraClientId", "ClientSecret" }));
	}


	/// <summary>Tests that neither login nor password is part of the connection string with Entra ID, and that no credentials are
	///          asked for.</summary>
	[Test]
	public void ConnectionString_WithoutCredentials()
	{
		SqlServerProvider p = new() { Server = "db.database.windows.net", Username = "alex@contoso.com", Password = "secret", Authentication = SqlServerAuthentication.ENTRA_ID };
		SqlConnectionStringBuilder b = new(p.ConnectionString);

		Assert.That(b.UserID, Is.Empty);
		Assert.That(b.Password, Is.Empty);
		Assert.That(b.IntegratedSecurity, Is.False);
		Assert.That(b.Authentication, Is.EqualTo(SqlAuthenticationMethod.NotSpecified));
		Assert.That(p.SupportsCredentials, Is.False, "Entra ID signs in with tokens.");

		p.EnhancedConnectionString = "Server=db;User ID=app;Password=x";
		Assert.That(p.SupportsCredentials, Is.True);
	}


	/// <summary>Tests that the add-on is found, and that a registered sign-in takes precedence.</summary>
	[Test]
	public void SignIns_Discovery()
	{
		Assert.That(SqlServerSignIns.Find(SqlServerAuthentication.ENTRA_ID), Is.InstanceOf<SqlServerEntraSignIn>());

		_FakeSignIn fake = new();
		SqlServerSignIns.Register(fake);
		Assert.That(SqlServerSignIns.Get(SqlServerAuthentication.ENTRA_ID), Is.SameAs(fake));

		SqlServerSignIns.Unregister(SqlServerAuthentication.ENTRA_ID);
		Assert.That(SqlServerSignIns.Get(SqlServerAuthentication.ENTRA_ID), Is.InstanceOf<SqlServerEntraSignIn>());
	}


	/// <summary>Tests the error when there is no sign-in for a way of signing in.</summary>
	[Test]
	public void SignIns_Missing()
	{
		Assert.That(SqlServerSignIns.Find(SqlServerAuthentication.SQL_SERVER), Is.Null);
		Assert.That(() => SqlServerSignIns.Get(SqlServerAuthentication.WINDOWS), Throws.InstanceOf<NotSupportedException>().With.Message.Contains("Robbiblubber.Data.Databases.SqlServer."));
		Assert.That(SqlServerSignIns.AddOns[SqlServerAuthentication.ENTRA_ID], Is.EqualTo("Robbiblubber.Data.Databases.SqlServer.Azure"));
	}


	/// <summary>Tests that a connection with Entra ID gets its tokens from the sign-in, and only then.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task SignIn_Callback()
	{
		_FakeSignIn fake = new();
		SqlServerSignIns.Register(fake);

		SqlServerProvider p = new() { Server = "db.database.windows.net", Authentication = SqlServerAuthentication.ENTRA_ID };
		await using SqlConnection c = _CreateConnection(p);
		Assert.That(c.AccessTokenCallback, Is.Not.Null);

		SqlAuthenticationToken token = await c.AccessTokenCallback!(_Parameters("https://database.windows.net/", "https://login.microsoftonline.com/contoso.com"), CancellationToken.None);
		Assert.That(token.AccessToken, Is.EqualTo("token1"));
		Assert.That(fake.Provider, Is.SameAs(p));
		Assert.That(fake.Resource, Is.EqualTo("https://database.windows.net/"));
		Assert.That(fake.Authority, Is.EqualTo("https://login.microsoftonline.com/contoso.com"));

		fake.Error = new InvalidOperationException("No token.");
		Assert.That(async () => await c.AccessTokenCallback!(_Parameters("https://database.windows.net/", null), CancellationToken.None), Throws.InvalidOperationException.With.Message.EqualTo("No token."));

		p.Authentication = SqlServerAuthentication.SQL_SERVER;
		await using SqlConnection s = _CreateConnection(p);
		Assert.That(s.AccessTokenCallback, Is.Null);

		p.Authentication = SqlServerAuthentication.ENTRA_ID;
		p.EnhancedConnectionString = "Server=db;User ID=app;Password=x";
		await using SqlConnection e = _CreateConnection(p);
		Assert.That(e.AccessTokenCallback, Is.Null, "An enhanced connection string is used as it is.");
	}


	/// <summary>Tests that a server without Entra ID refuses the connection as a failed login, without asking for a token.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task SignIn_ServerWithoutEntra()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }
		SqlConnectionStringBuilder server = new(cs);

		_FakeSignIn fake = new();
		SqlServerSignIns.Register(fake);

		await using SqlServerProvider p = new() { Server = server.DataSource, TrustServerCertificate = true, Authentication = SqlServerAuthentication.ENTRA_ID };
		SqlException ex = (await Assert.ThrowsAsync<SqlException>(async () => await p.OpenAsync()))!;

		Assert.That(ex.Number, Is.EqualTo(18456));
		Assert.That(p.IsAuthenticationError(ex), Is.True);
		Assert.That(p.State, Is.EqualTo(DbProviderState.CLOSED));
		Assert.That(fake.Calls, Is.EqualTo(0));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: Entra ID                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the tenant and the scope of a connection.</summary>
	[Test]
	public void Entra_TenantAndScope()
	{
		SqlServerProvider p = new() { Server = "db.database.windows.net", Authentication = SqlServerAuthentication.ENTRA_ID };

		Assert.That(SqlServerEntraSignIn.GetTenant(p, "https://login.microsoftonline.com/72f988bf-86f1-41af-91ab-2d7cd011db47"), Is.EqualTo("72f988bf-86f1-41af-91ab-2d7cd011db47"));
		Assert.That(SqlServerEntraSignIn.GetTenant(p, "https://login.microsoftonline.com/contoso.onmicrosoft.com/"), Is.EqualTo("contoso.onmicrosoft.com"));
		Assert.That(SqlServerEntraSignIn.GetTenant(p, "https://login.microsoftonline.com/common"), Is.Null);
		Assert.That(SqlServerEntraSignIn.GetTenant(p, "https://login.microsoftonline.com/"), Is.Null);
		Assert.That(SqlServerEntraSignIn.GetTenant(p, null), Is.Null);
		Assert.That(SqlServerEntraSignIn.GetTenant(p, "no uri"), Is.Null);

		p.EntraTenant = " fabrikam.com ";
		Assert.That(SqlServerEntraSignIn.GetTenant(p, "https://login.microsoftonline.com/contoso.com"), Is.EqualTo("fabrikam.com"));

		Assert.That(SqlServerEntraSignIn.GetScope("https://database.windows.net/"), Is.EqualTo("https://database.windows.net//.default"));
		Assert.That(SqlServerEntraSignIn.GetScope("https://database.usgovcloudapi.net"), Is.EqualTo("https://database.usgovcloudapi.net/.default"));
		Assert.That(SqlServerEntraSignIn.GetScope("https://database.windows.net/.default"), Is.EqualTo("https://database.windows.net/.default"));
		Assert.That(SqlServerEntraSignIn.GetScope(""), Is.EqualTo("https://database.windows.net//.default"));
	}


	/// <summary>Tests the credentials of the ways of getting an Entra token.</summary>
	[Test]
	public void Entra_Credentials()
	{
		SqlServerProvider p = new() { Server = "db.database.windows.net", Username = "alex@contoso.com", Authentication = SqlServerAuthentication.ENTRA_ID };

		Assert.That(SqlServerEntraSignIn.CreateCredential(p, null), Is.InstanceOf<DefaultAzureCredential>());

		p.EntraMode = SqlServerEntraMode.INTERACTIVE;
		Assert.That(SqlServerEntraSignIn.CreateCredential(p, "contoso.com"), Is.InstanceOf<InteractiveBrowserCredential>());

		p.EntraMode = SqlServerEntraMode.DEVICE_CODE;
		Assert.That(SqlServerEntraSignIn.CreateCredential(p, null), Is.InstanceOf<DeviceCodeCredential>());

		p.EntraMode = SqlServerEntraMode.CLIENT_SECRET;
		Assert.That(() => SqlServerEntraSignIn.CreateCredential(p, null), Throws.InvalidOperationException);
		p.EntraClientId = "00000000-0000-0000-0000-000000000001";
		Assert.That(() => SqlServerEntraSignIn.CreateCredential(p, "contoso.onmicrosoft.com"), Throws.InvalidOperationException);
		p.ClientSecret = "secret";
		Assert.That(() => SqlServerEntraSignIn.CreateCredential(p, null), Throws.InvalidOperationException);
		Assert.That(SqlServerEntraSignIn.CreateCredential(p, "contoso.onmicrosoft.com"), Is.InstanceOf<ClientSecretCredential>());
	}


	/// <summary>Tests that Entra tokens are requested for the scope of the resource, kept per settings and tenant, and renewed
	///          before they expire.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Entra_Tokens()
	{
		_FakeCredential credential = new() { Lifetime = TimeSpan.FromHours(1) };
		List<string?> tenants = [];
		SqlServerEntraSignIn signIn = new((_, t) => { tenants.Add(t); return credential; });
		SqlServerProvider p = new() { Server = "db.database.windows.net", Authentication = SqlServerAuthentication.ENTRA_ID };
		const string RESOURCE = "https://database.windows.net/", AUTHORITY = "https://login.microsoftonline.com/contoso.com";

		SqlAuthenticationToken token = await signIn.GetTokenAsync(p, RESOURCE, AUTHORITY, CancellationToken.None);
		Assert.That(token.AccessToken, Is.EqualTo("token1"));
		Assert.That(token.ExpiresOn, Is.EqualTo(credential.ExpiresOn));
		Assert.That((await signIn.GetTokenAsync(p, RESOURCE, AUTHORITY, CancellationToken.None)).AccessToken, Is.EqualTo("token1"));
		Assert.That(credential.Scopes, Is.EqualTo(new[] { "https://database.windows.net//.default" }));
		Assert.That(tenants, Is.EqualTo(new[] { "contoso.com" }));

		Assert.That((await signIn.GetTokenAsync(p, "https://database.fabric.microsoft.com/", AUTHORITY, CancellationToken.None)).AccessToken, Is.EqualTo("token2"));
		Assert.That(credential.Scopes, Is.EqualTo(new[] { "https://database.fabric.microsoft.com//.default" }));
		Assert.That(tenants, Has.Count.EqualTo(1), "Another resource uses the same credential.");

		Assert.That((await signIn.GetTokenAsync(p, RESOURCE, "https://login.microsoftonline.com/fabrikam.com", CancellationToken.None)).AccessToken, Is.EqualTo("token3"));
		p.EntraMode = SqlServerEntraMode.DEVICE_CODE;
		Assert.That((await signIn.GetTokenAsync(p, RESOURCE, AUTHORITY, CancellationToken.None)).AccessToken, Is.EqualTo("token4"));
		Assert.That(tenants, Is.EqualTo(new[] { "contoso.com", "fabrikam.com", "contoso.com" }));

		SqlServerEntraSignIn.Reset();
		credential.Lifetime = TimeSpan.FromMinutes(2);
		Assert.That((await signIn.GetTokenAsync(p, RESOURCE, AUTHORITY, CancellationToken.None)).AccessToken, Is.EqualTo("token5"));
		Assert.That((await signIn.GetTokenAsync(p, RESOURCE, AUTHORITY, CancellationToken.None)).AccessToken, Is.EqualTo("token6"));
		Assert.That(tenants, Has.Count.EqualTo(4));
	}


	/// <summary>Tests the errors of the Entra sign-in.</summary>
	[Test]
	public void Entra_Errors()
	{
		_FakeCredential credential = new() { Fail = true };
		SqlServerEntraSignIn signIn = new((_, _) => credential);
		SqlServerProvider p = new() { Server = "db.database.windows.net", Authentication = SqlServerAuthentication.ENTRA_ID };

		Assert.That(async () => await signIn.GetTokenAsync(p, "https://database.windows.net/", null, CancellationToken.None),
					Throws.InvalidOperationException.With.InnerException.InstanceOf<AuthenticationFailedException>().And.Message.Contains("No."));

		SqlServerEntraSignIn real = new();
		p.EntraMode = SqlServerEntraMode.CLIENT_SECRET;
		Assert.That(async () => await real.GetTokenAsync(p, "https://database.windows.net/", null, CancellationToken.None), Throws.InvalidOperationException.With.InnerException.Null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _FakeSignIn                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a sign-in that returns numbered tokens.</summary>
	private sealed class _FakeSignIn: ISqlServerSignIn
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the number of calls.</summary>
		public int Calls
		{
			get; private set;
		}


		/// <summary>Gets or sets the exception that is thrown instead of returning a token, NULL for none.</summary>
		public Exception? Error
		{
			get; set;
		}


		/// <summary>Gets the provider of the last call.</summary>
		public SqlServerProvider? Provider
		{
			get; private set;
		}


		/// <summary>Gets the resource of the last call.</summary>
		public string? Resource
		{
			get; private set;
		}


		/// <summary>Gets the authority of the last call.</summary>
		public string? Authority
		{
			get; private set;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] ISqlServerSignIn                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public SqlServerAuthentication Authentication
		{
			get { return SqlServerAuthentication.ENTRA_ID; }
		}


		/// <inheritdoc/>
		public ValueTask<SqlAuthenticationToken> GetTokenAsync(SqlServerProvider provider, string resource, string? authority, CancellationToken cancellationToken)
		{
			Calls++;
			Provider = provider;
			Resource = resource;
			Authority = authority;
			if(Error is not null) { throw Error; }
			return ValueTask.FromResult(new SqlAuthenticationToken("token" + Calls, DateTimeOffset.UtcNow.AddHours(1)));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _FakeCredential                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a credential that returns numbered tokens.</summary>
	private sealed class _FakeCredential: TokenCredential
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets the lifetime of the tokens.</summary>
		public TimeSpan Lifetime
		{
			get; set;
		} = TimeSpan.FromHours(1);


		/// <summary>Gets or sets if the credential fails.</summary>
		public bool Fail
		{
			get; set;
		}


		/// <summary>Gets the number of tokens.</summary>
		public int Calls
		{
			get; private set;
		}


		/// <summary>Gets the scopes of the last request.</summary>
		public string[] Scopes
		{
			get; private set;
		} = [];


		/// <summary>Gets the expiry of the last token.</summary>
		public DateTimeOffset ExpiresOn
		{
			get; private set;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [override] TokenCredential                                                                                   //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
		{
			if(Fail) { Calls++; throw new AuthenticationFailedException("No."); }

			Scopes = requestContext.Scopes;
			ExpiresOn = DateTimeOffset.UtcNow + Lifetime;
			return new AccessToken("token" + (++Calls), ExpiresOn);
		}


		/// <inheritdoc/>
		public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken)
		{
			return ValueTask.FromResult(GetToken(requestContext, cancellationToken));
		}
	}
}
