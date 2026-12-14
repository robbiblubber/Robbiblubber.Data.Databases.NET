namespace Robbiblubber.Data.Databases.UnitTests;

using Amazon.Runtime;

using Azure.Core;
using Azure.Identity;

using Npgsql;

using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Aws;
using Robbiblubber.Data.Databases.PostgreSql.Azure;



/// <summary>This class tests the cloud sign-in of PostgreSQL: the registry of the sign-ins, the data source of the provider, and the
///          add-ons for Microsoft Entra ID and AWS IAM.</summary>
/// <remarks>The tests run without a cloud. The test with a server runs only if the environment variable
///          <c>RQOON_TEST_POSTGRESQL</c> holds a connection string; it signs in with a fake sign-in that returns the password of
///          that connection string.</remarks>
[TestFixture]
[NonParallelizable]
public class PostgreSqlSignInTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes registered sign-ins and forgets cached credentials and tokens.</summary>
	[SetUp]
	[TearDown]
	public void Reset()
	{
		PostgreSqlSignIns.Unregister(PostgreSqlAuthentication.ENTRA_ID);
		PostgreSqlSignIns.Unregister(PostgreSqlAuthentication.AWS_IAM);
		PostgreSqlEntraSignIn.Reset();
		PostgreSqlAwsSignIn.Reset();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the settings of the test server, or ignores the test if no server is configured.</summary>
	/// <returns>Returns the settings.</returns>
	private static NpgsqlConnectionStringBuilder _Server()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }
		return new NpgsqlConnectionStringBuilder(cs);
	}


	/// <summary>Gets the settings that a sign-in receives for a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the settings.</returns>
	private static NpgsqlConnectionStringBuilder _Settings(PostgreSqlProvider provider)
	{
		return new NpgsqlConnectionStringBuilder(provider.ConnectionString);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: provider                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the cloud settings are settings of the provider, in their own group.</summary>
	[Test]
	public void Settings_Cloud()
	{
		DbProviders.Register(new PostgreSqlProviderDescriptor());
		DbProviderSetting[] cloud = DbProviders.Find("postgresql")!.Settings.Where(m => m.Group == "postgresql:group.cloud").ToArray();

		Assert.That(cloud.Select(m => m.Name), Is.EqualTo(new[] { "EntraMode", "EntraTenant", "EntraClientId", "ClientSecret", "AwsRegion", "AwsProfile" }));
	}


	/// <summary>Tests that the password is not part of the connection string with a cloud sign-in.</summary>
	[Test]
	public void ConnectionString_WithoutPassword()
	{
		PostgreSqlProvider p = new() { Host = "db", Username = "alex", Password = "secret", Authentication = PostgreSqlAuthentication.ENTRA_ID };

		Assert.That(_Settings(p).Password, Is.Null);
		p.Authentication = PostgreSqlAuthentication.AWS_IAM;
		Assert.That(_Settings(p).Password, Is.Null);
	}


	/// <summary>Tests that the add-ons are found, and that a registered sign-in takes precedence.</summary>
	[Test]
	public void SignIns_Discovery()
	{
		Assert.That(PostgreSqlSignIns.Find(PostgreSqlAuthentication.ENTRA_ID), Is.InstanceOf<PostgreSqlEntraSignIn>());
		Assert.That(PostgreSqlSignIns.Find(PostgreSqlAuthentication.AWS_IAM), Is.InstanceOf<PostgreSqlAwsSignIn>());

		_FakeSignIn fake = new(PostgreSqlAuthentication.AWS_IAM, "x");
		PostgreSqlSignIns.Register(fake);
		Assert.That(PostgreSqlSignIns.Get(PostgreSqlAuthentication.AWS_IAM), Is.SameAs(fake));

		PostgreSqlSignIns.Unregister(PostgreSqlAuthentication.AWS_IAM);
		Assert.That(PostgreSqlSignIns.Get(PostgreSqlAuthentication.AWS_IAM), Is.InstanceOf<PostgreSqlAwsSignIn>());
	}


	/// <summary>Tests the error when there is no sign-in for a way of signing in.</summary>
	[Test]
	public void SignIns_Missing()
	{
		Assert.That(PostgreSqlSignIns.Find(PostgreSqlAuthentication.PASSWORD), Is.Null);
		Assert.That(() => PostgreSqlSignIns.Get(PostgreSqlAuthentication.PASSWORD), Throws.InstanceOf<NotSupportedException>());
		Assert.That(PostgreSqlSignIns.AddOns[PostgreSqlAuthentication.ENTRA_ID], Is.EqualTo("Robbiblubber.Data.Databases.PostgreSql.Azure"));
		Assert.That(PostgreSqlSignIns.AddOns[PostgreSqlAuthentication.AWS_IAM], Is.EqualTo("Robbiblubber.Data.Databases.PostgreSql.Aws"));
	}


	/// <summary>Tests a connection that gets its password from a sign-in, once for each connection.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task SignIn_Connects()
	{
		NpgsqlConnectionStringBuilder server = _Server();
		_FakeSignIn fake = new(PostgreSqlAuthentication.ENTRA_ID, server.Password ?? string.Empty);
		PostgreSqlSignIns.Register(fake);

		await using PostgreSqlProvider p = new()
		{
			Host = server.Host!, Port = server.Port, Database = server.Database ?? string.Empty, Username = server.Username ?? string.Empty,
			Password = "wrong", Authentication = PostgreSqlAuthentication.ENTRA_ID
		};

		await p.OpenAsync();
		Assert.That(p.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(fake.Calls, Is.EqualTo(1));
		Assert.That(fake.Username, Is.EqualTo(server.Username));

		await p.CloseAsync();
		await p.OpenAsync();
		Assert.That(fake.Calls, Is.EqualTo(2));
		await p.CloseAsync();

		fake.Password = "wrong";
		Assert.That(async () => await p.OpenAsync(), Throws.InstanceOf<PostgresException>());
		Assert.That(p.State, Is.EqualTo(DbProviderState.CLOSED));

		fake.Error = new InvalidOperationException("No token.");
		Assert.That(async () => await p.OpenAsync(), Throws.InvalidOperationException.With.Message.EqualTo("No token."));
		Assert.That(async () => await p.OpenConnectionAsync(), Throws.InvalidOperationException.With.Message.EqualTo("No token."));
	}


	/// <summary>Tests that an enhanced connection string connects without the sign-in.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task SignIn_NotWithEnhancedConnectionString()
	{
		NpgsqlConnectionStringBuilder server = _Server();
		_FakeSignIn fake = new(PostgreSqlAuthentication.AWS_IAM, "wrong");
		PostgreSqlSignIns.Register(fake);

		await using PostgreSqlProvider p = new() { EnhancedConnectionString = server.ConnectionString, Authentication = PostgreSqlAuthentication.AWS_IAM };
		await p.OpenAsync();

		Assert.That(p.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(fake.Calls, Is.EqualTo(0));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: Entra ID                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the credentials of the ways of getting an Entra token.</summary>
	[Test]
	public void Entra_Credentials()
	{
		PostgreSqlProvider p = new() { Host = "db.postgres.database.azure.com", Username = "alex@contoso.com", Authentication = PostgreSqlAuthentication.ENTRA_ID };

		Assert.That(PostgreSqlEntraSignIn.CreateCredential(p), Is.InstanceOf<DefaultAzureCredential>());

		p.EntraMode = PostgreSqlEntraMode.INTERACTIVE;
		Assert.That(PostgreSqlEntraSignIn.CreateCredential(p), Is.InstanceOf<InteractiveBrowserCredential>());

		p.EntraMode = PostgreSqlEntraMode.DEVICE_CODE;
		Assert.That(PostgreSqlEntraSignIn.CreateCredential(p), Is.InstanceOf<DeviceCodeCredential>());

		p.EntraMode = PostgreSqlEntraMode.CLIENT_SECRET;
		Assert.That(() => PostgreSqlEntraSignIn.CreateCredential(p), Throws.InvalidOperationException);
		p.EntraTenant = "contoso.onmicrosoft.com";
		p.EntraClientId = "00000000-0000-0000-0000-000000000001";
		Assert.That(() => PostgreSqlEntraSignIn.CreateCredential(p), Throws.InvalidOperationException);
		p.ClientSecret = "secret";
		Assert.That(PostgreSqlEntraSignIn.CreateCredential(p), Is.InstanceOf<ClientSecretCredential>());
	}


	/// <summary>Tests that Entra tokens are requested for the scope of PostgreSQL, kept, and renewed before they expire.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Entra_Tokens()
	{
		_FakeCredential credential = new() { Lifetime = TimeSpan.FromHours(1) };
		int created = 0;
		PostgreSqlEntraSignIn signIn = new(_ => { created++; return credential; });
		PostgreSqlProvider p = new() { Host = "db", Username = "alex@contoso.com", Authentication = PostgreSqlAuthentication.ENTRA_ID };

		Assert.That(await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None), Is.EqualTo("token1"));
		Assert.That(await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None), Is.EqualTo("token1"));
		Assert.That(credential.Scopes, Is.EqualTo(new[] { PostgreSqlEntraSignIn.SCOPE }));
		Assert.That(credential.Calls, Is.EqualTo(1));

		p.EntraTenant = "other";
		Assert.That(await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None), Is.EqualTo("token2"));
		Assert.That(created, Is.EqualTo(2));

		PostgreSqlEntraSignIn.Reset();
		credential.Lifetime = TimeSpan.FromMinutes(2);
		Assert.That(await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None), Is.EqualTo("token3"));
		Assert.That(await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None), Is.EqualTo("token4"));
		Assert.That(created, Is.EqualTo(3));
	}


	/// <summary>Tests the errors of the Entra sign-in.</summary>
	[Test]
	public void Entra_Errors()
	{
		_FakeCredential credential = new() { Fail = true };
		PostgreSqlEntraSignIn signIn = new(_ => credential);
		PostgreSqlProvider p = new() { Host = "db", Authentication = PostgreSqlAuthentication.ENTRA_ID };

		Assert.That(async () => await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None), Throws.InvalidOperationException);
		Assert.That(credential.Calls, Is.EqualTo(0));

		p.Username = "alex@contoso.com";
		Assert.That(async () => await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None),
					Throws.InvalidOperationException.With.InnerException.InstanceOf<AuthenticationFailedException>());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: AWS IAM                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the region of the server.</summary>
	[Test]
	public void Aws_Region()
	{
		PostgreSqlProvider p = new() { Host = "mydb.c9akciq32.eu-central-1.rds.amazonaws.com" };
		Assert.That(PostgreSqlAwsSignIn.GetRegion(p), Is.EqualTo("eu-central-1"));

		p.Host = "mycluster.cluster-ro-c9akciq32.US-GOV-WEST-1.rds.amazonaws.com";
		Assert.That(PostgreSqlAwsSignIn.GetRegion(p), Is.EqualTo("us-gov-west-1"));

		p.Host = "mydb.c9akciq32.cn-north-1.rds.amazonaws.com.cn";
		Assert.That(PostgreSqlAwsSignIn.GetRegion(p), Is.EqualTo("cn-north-1"));

		p.Host = "localhost";
		Assert.That(PostgreSqlAwsSignIn.GetRegion(p), Is.Null);

		p.AwsRegion = " ap-southeast-2 ";
		Assert.That(PostgreSqlAwsSignIn.GetRegion(p), Is.EqualTo("ap-southeast-2"));
	}


	/// <summary>Tests the authentication tokens of RDS, signed without a network.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Aws_Tokens()
	{
		int calls = 0;
		PostgreSqlAwsSignIn signIn = new(_ => { calls++; return new BasicAWSCredentials("AKIDEXAMPLE", "wJalrXUtnFEMI/K7MDENG+bPxRfiCYEXAMPLEKEY"); });
		PostgreSqlProvider p = new() { Host = "mydb.c9akciq32.eu-central-1.rds.amazonaws.com", Port = 5433, Username = "app", Authentication = PostgreSqlAuthentication.AWS_IAM };

		string token = await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None);
		Assert.That(token, Does.StartWith("mydb.c9akciq32.eu-central-1.rds.amazonaws.com:5433/?"));
		Assert.That(token, Does.Contain("Action=connect").And.Contain("DBUser=app").And.Contain("X-Amz-Credential=AKIDEXAMPLE%2F").And.Contain("%2Feu-central-1%2Frds-db%2Faws4_request"));
		Assert.That(token, Does.Contain("X-Amz-Signature="));

		Assert.That(await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None), Is.EqualTo(token));
		Assert.That(calls, Is.EqualTo(1));

		p.Username = "other";
		Assert.That(await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None), Does.Contain("DBUser=other"));
		Assert.That(calls, Is.EqualTo(2));
	}


	/// <summary>Tests the errors of the AWS sign-in.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Aws_Errors()
	{
		PostgreSqlAwsSignIn signIn = new(_ => new BasicAWSCredentials("AKIDEXAMPLE", "secret"));
		PostgreSqlProvider p = new() { Host = "localhost", Authentication = PostgreSqlAuthentication.AWS_IAM };

		Assert.That(async () => await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None), Throws.InvalidOperationException);
		p.Username = "app";
		Assert.That(async () => await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None), Throws.InvalidOperationException);
		p.AwsRegion = "eu-central-1";
		Assert.That(await signIn.GetPasswordAsync(p, _Settings(p), CancellationToken.None), Does.StartWith("localhost:5432/?"));

		p.AwsProfile = "rqoon-test-" + Guid.NewGuid().ToString("N");
		Assert.That(() => PostgreSqlAwsSignIn.GetCredentials(p), Throws.InvalidOperationException);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _FakeSignIn                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a sign-in that returns a fixed password.</summary>
	private sealed class _FakeSignIn: IPostgreSqlSignIn
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="authentication">Way of signing in.</param>
		/// <param name="password">Password.</param>
		public _FakeSignIn(PostgreSqlAuthentication authentication, string password)
		{
			Authentication = authentication;
			Password = password;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets the password.</summary>
		public string Password
		{
			get; set;
		}


		/// <summary>Gets the number of calls.</summary>
		public int Calls
		{
			get; private set;
		}


		/// <summary>Gets or sets the exception that is thrown instead of returning the password, NULL for none.</summary>
		public Exception? Error
		{
			get; set;
		}


		/// <summary>Gets the user of the last call.</summary>
		public string? Username
		{
			get; private set;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IPostgreSqlSignIn                                                                                //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public PostgreSqlAuthentication Authentication
		{
			get;
		}


		/// <inheritdoc/>
		public ValueTask<string> GetPasswordAsync(PostgreSqlProvider provider, NpgsqlConnectionStringBuilder settings, CancellationToken cancellationToken)
		{
			Calls++;
			Username = settings.Username;
			if(Error is not null) { throw Error; }
			return ValueTask.FromResult(Password);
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



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [override] TokenCredential                                                                                   //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
		{
			if(Fail) { Calls++; throw new AuthenticationFailedException("No."); }

			Scopes = requestContext.Scopes;
			return new AccessToken("token" + (++Calls), DateTimeOffset.UtcNow + Lifetime);
		}


		/// <inheritdoc/>
		public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken)
		{
			return ValueTask.FromResult(GetToken(requestContext, cancellationToken));
		}
	}
}
