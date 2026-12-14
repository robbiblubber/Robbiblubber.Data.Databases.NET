namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.H2;
using Robbiblubber.Data.Databases.MariaDb;
using Robbiblubber.Data.Databases.MongoDb;
using Robbiblubber.Data.Databases.MySql;
using Robbiblubber.Data.Databases.MySqlBase;
using Robbiblubber.Data.Databases.Odbc;
using Robbiblubber.Data.Databases.Oracle;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.Remote;
using Robbiblubber.Data.Databases.Sqlite;
using Robbiblubber.Data.Databases.SqlServer;
using Robbiblubber.Data.MongoDb;
using Robbiblubber.Spellbook;



/// <summary>This class tests which settings of the providers apply (<see cref="IDbProvider.IsApplicable"/>) and how the
///          providers check their settings (<see cref="IDbProvider.ValidateSettings"/>).</summary>
[TestFixture]
[NonParallelizable]
public class ProviderSettingRulesTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the providers.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqlServerProviderDescriptor());
		DbProviders.Register(new PostgreSqlProviderDescriptor());
		DbProviders.Register(new MySqlProviderDescriptor());
		DbProviders.Register(new MariaDbProviderDescriptor());
		DbProviders.Register(new OracleProviderDescriptor());
		DbProviders.Register(new JdbcProviderDescriptor());
		DbProviders.Register(new H2ProviderDescriptor());
		DbProviders.Register(new OdbcProviderDescriptor());
		DbProviders.Register(new SqliteProviderDescriptor());
		if(DbProviders.Find(typeof(MongoDbProvider)) is null) { DbProviders.Register(new MongoDbProviderDescriptor()); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a setting of a provider applies.</summary>
	/// <param name="p">Provider.</param>
	/// <param name="name">Setting name.</param>
	/// <returns>Returns TRUE if the setting applies, otherwise returns FALSE.</returns>
	private static bool _Applies(IDbProvider p, string name)
	{
		return p.IsApplicable(p.Descriptor.Settings.Single(m => m.Name == name));
	}


	/// <summary>Gets the settings with errors.</summary>
	/// <param name="p">Provider.</param>
	/// <returns>Returns the names of the settings that have errors.</returns>
	private static string?[] _Errors(IDbProvider p)
	{
		return p.ValidateSettings().Where(m => m.IsError).Select(m => m.Setting).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: SQL Server                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the settings of the ways to sign in to SQL Server.</summary>
	[Test]
	public void SqlServer_Authentication()
	{
		SqlServerProvider p = new() { Name = "x", Authentication = SqlServerAuthentication.SQL_SERVER };
		Assert.That(_Applies(p, "Username") && _Applies(p, "Password"), Is.True);
		Assert.That(_Applies(p, "EntraMode") || _Applies(p, "EntraTenant") || _Applies(p, "ClientSecret"), Is.False);

		p.Authentication = SqlServerAuthentication.WINDOWS;
		Assert.That(_Applies(p, "Username") || _Applies(p, "Password"), Is.False);

		p.Authentication = SqlServerAuthentication.ENTRA_ID;
		Assert.That(_Applies(p, "EntraMode") && _Applies(p, "EntraTenant") && _Applies(p, "EntraClientId"), Is.True);
		Assert.That(_Applies(p, "Username") || _Applies(p, "Password") || _Applies(p, "ClientSecret"), Is.False);

		p.EntraMode = SqlServerEntraMode.INTERACTIVE;
		Assert.That(_Applies(p, "Username"), Is.True, "The login is the suggested account.");

		p.EntraMode = SqlServerEntraMode.CLIENT_SECRET;
		Assert.That(_Applies(p, "ClientSecret"), Is.True);
		Assert.That(_Errors(p), Is.EquivalentTo(new[] { "ClientSecret", "EntraClientId" }));

		p.ClientSecret = "s";
		p.EntraClientId = "c";
		Assert.That(_Errors(p), Is.Empty);
	}


	/// <summary>Tests that the server certificate is not trusted blindly with strict encryption.</summary>
	[Test]
	public void SqlServer_Encryption()
	{
		SqlServerProvider p = new() { Encrypt = SqlServerEncryption.MANDATORY };
		Assert.That(_Applies(p, "TrustServerCertificate"), Is.True);

		p.Encrypt = SqlServerEncryption.STRICT;
		Assert.That(_Applies(p, "TrustServerCertificate"), Is.False);
	}


	/// <summary>Tests that the client secret is its own setting and the password is not saved for Microsoft Entra ID.</summary>
	[Test]
	public void SqlServer_SaveClientSecret()
	{
		SqlServerProvider p = new()
		{
			Name = "x", Authentication = SqlServerAuthentication.ENTRA_ID, EntraMode = SqlServerEntraMode.CLIENT_SECRET,
			Password = "old", ClientSecret = "s3cret", EntraClientId = "c", SaveSecrets = true
		};
		DdnElement e = Ddn.Create();
		p.Save(e);

		Assert.That(e["Password"].Exists, Is.False);
		Assert.That(e["ClientSecret"].Exists, Is.True);

		SqlServerProvider q = (SqlServerProvider) DbProviders.Load(e);
		Assert.That(q.ClientSecret, Is.EqualTo("s3cret"));
		Assert.That(q.Password, Is.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: PostgreSQL                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the settings of the ways to sign in to PostgreSQL.</summary>
	[Test]
	public void PostgreSql_Authentication()
	{
		PostgreSqlProvider p = new() { Name = "x", Authentication = PostgreSqlAuthentication.PASSWORD };
		Assert.That(_Applies(p, "Password"), Is.True);
		Assert.That(_Applies(p, "KerberosServiceName") || _Applies(p, "AwsRegion") || _Applies(p, "EntraMode"), Is.False);

		p.Authentication = PostgreSqlAuthentication.KERBEROS;
		Assert.That(_Applies(p, "KerberosServiceName"), Is.True);
		Assert.That(_Applies(p, "Password"), Is.False);
		Assert.That(_Applies(p, "Username"), Is.True);

		p.Authentication = PostgreSqlAuthentication.AWS_IAM;
		Assert.That(_Applies(p, "AwsRegion") && _Applies(p, "AwsProfile"), Is.True);

		p.Authentication = PostgreSqlAuthentication.ENTRA_ID;
		p.EntraMode = PostgreSqlEntraMode.CLIENT_SECRET;
		Assert.That(_Applies(p, "ClientSecret"), Is.True);
		Assert.That(_Errors(p), Is.EquivalentTo(new[] { "ClientSecret", "EntraTenant", "EntraClientId" }));

		p.ClientSecret = "s";
		p.EntraTenant = "contoso.com";
		p.EntraClientId = "c";
		Assert.That(_Errors(p), Is.Empty);
	}


	/// <summary>Tests the settings of SSL.</summary>
	[Test]
	public void PostgreSql_Ssl()
	{
		PostgreSqlProvider p = new() { SslMode = PostgreSqlSslMode.DISABLE };
		Assert.That(_Applies(p, "RootCertificate") || _Applies(p, "ClientCertificate") || _Applies(p, "ClientKey"), Is.False);

		p.SslMode = PostgreSqlSslMode.REQUIRE;
		Assert.That(_Applies(p, "ClientCertificate"), Is.True);
		Assert.That(_Applies(p, "RootCertificate") || _Applies(p, "ClientKey") || _Applies(p, "ClientKeyPassword"), Is.False);

		p.SslMode = PostgreSqlSslMode.VERIFY_FULL;
		p.ClientCertificate = "client.pem";
		Assert.That(_Applies(p, "RootCertificate") && _Applies(p, "ClientKey") && _Applies(p, "ClientKeyPassword"), Is.True);
	}


	/// <summary>Tests that the settings of the interpreter apply with a connection string.</summary>
	[Test]
	public void PostgreSql_ConnectionString()
	{
		PostgreSqlProvider p = new() { EnhancedConnectionString = "Host=db" };

		Assert.That(_Applies(p, "StatementSavepoints") && _Applies(p, "NotificationInterval"), Is.True);
		Assert.That(_Applies(p, "Host") || _Applies(p, "SearchPath"), Is.False);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: MySQL and MariaDB                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the settings of the ways to reach the server.</summary>
	[Test]
	public void MySql_Protocol()
	{
		MySqlProvider p = new() { Name = "x", Protocol = MySqlBaseProtocol.TCP, Host = string.Empty };
		List<string> names = p.Descriptor.Settings.Select(m => m.Name).ToList();

		Assert.That(names.IndexOf("Protocol"), Is.LessThan(names.IndexOf("Host")));
		Assert.That(p.Descriptor.Settings.Single(m => m.Name == "Protocol").Group, Is.Null);
		Assert.That(_Applies(p, "Port"), Is.True);
		Assert.That(_Applies(p, "PipeName"), Is.False);
		Assert.That(_Errors(p), Is.EqualTo(new[] { "Host" }));

		p.Protocol = MySqlBaseProtocol.NAMED_PIPE;
		Assert.That(_Applies(p, "Port"), Is.False);
		Assert.That(_Applies(p, "PipeName"), Is.True);
		Assert.That(_Errors(p), Is.Empty, "A named pipe works without host.");

		p.Protocol = MySqlBaseProtocol.UNIX_SOCKET;
		Assert.That(_Applies(p, "Port") || _Applies(p, "PipeName"), Is.False);
		Assert.That(_Errors(p), Is.EqualTo(new[] { "Host" }));
	}


	/// <summary>Tests the settings of SSL.</summary>
	[Test]
	public void MySql_Ssl()
	{
		MySqlProvider p = new() { SslMode = MySqlBaseSslMode.NONE };
		Assert.That(_Applies(p, "AllowPublicKeyRetrieval"), Is.True);
		Assert.That(_Applies(p, "CaCertificate") || _Applies(p, "ClientCertificate"), Is.False);

		p.SslMode = MySqlBaseSslMode.VERIFY_CA;
		Assert.That(_Applies(p, "AllowPublicKeyRetrieval"), Is.False);
		Assert.That(_Applies(p, "CaCertificate") && _Applies(p, "ClientCertificate"), Is.True);
		Assert.That(_Applies(p, "ClientKey"), Is.False);

		MariaDbProvider q = new() { SslMode = MySqlBaseSslMode.REQUIRED, ClientCertificate = "c.pem" };
		Assert.That(_Applies(q, "ClientKey") && _Applies(q, "ClientCertificatePassword"), Is.True);
		Assert.That(_Applies(q, "CaCertificate"), Is.False);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: Oracle                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the settings of the ways to name the database.</summary>
	[Test]
	public void Oracle_ConnectionType()
	{
		OracleProvider p = new() { Name = "x", ConnectionType = OracleConnectionType.EASY_CONNECT, Host = string.Empty };
		Assert.That(_Applies(p, "Host") && _Applies(p, "Port") && _Applies(p, "ServiceName"), Is.True);
		Assert.That(_Applies(p, "TnsAlias") || _Applies(p, "ConnectDescriptor"), Is.False);
		Assert.That(_Errors(p), Is.EqualTo(new[] { "Host" }));

		p.ConnectionType = OracleConnectionType.TNS_ALIAS;
		Assert.That(_Applies(p, "Host") || _Applies(p, "ConnectDescriptor"), Is.False);
		Assert.That(_Applies(p, "TnsAdmin") && _Applies(p, "WalletLocation"), Is.True);
		Assert.That(_Errors(p), Is.EqualTo(new[] { "TnsAlias" }));

		p.ConnectionType = OracleConnectionType.DESCRIPTOR;
		Assert.That(_Errors(p), Is.EqualTo(new[] { "ConnectDescriptor" }));

		p.EnhancedConnectionString = "Data Source=db";
		Assert.That(_Errors(p), Is.Empty);
		Assert.That(_Applies(p, "ServerOutput") && _Applies(p, "Container"), Is.True);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: H2                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the settings of the ways to reach an H2 database.</summary>
	[Test]
	public void H2_Mode()
	{
		H2Provider p = new() { Name = "x", Mode = H2ConnectionMode.FILE };
		Assert.That(_Applies(p, "File"), Is.True);
		Assert.That(_Applies(p, "Host") || _Applies(p, "Database") || _Applies(p, "Url"), Is.False);
		Assert.That(_Errors(p), Is.EqualTo(new[] { "File" }));

		p.Mode = H2ConnectionMode.SERVER;
		Assert.That(_Applies(p, "Host") && _Applies(p, "Port") && _Applies(p, "Database"), Is.True);
		Assert.That(_Errors(p), Is.EqualTo(new[] { "Database" }));

		p.Mode = H2ConnectionMode.MEMORY;
		Assert.That(_Applies(p, "Host"), Is.False);
		Assert.That(_Applies(p, "Database"), Is.True);

		p.Mode = H2ConnectionMode.URL;
		Assert.That(_Errors(p), Is.EqualTo(new[] { "Url" }));
		p.Url = "jdbc:sqlite:x.db";
		Assert.That(_Errors(p), Is.EqualTo(new[] { "Url" }));
		p.Url = "jdbc:h2:mem:x";
		Assert.That(_Errors(p), Is.Empty);
		Assert.That(_Applies(p, "Options"), Is.True);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: MongoDB                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the settings of the ways to sign in to MongoDB and of TLS.</summary>
	[Test]
	public void MongoDb_Authentication()
	{
		MongoDbProvider p = new() { Name = "x", Server = "localhost", Authentication = MongoDbAuthentication.SCRAM };
		Assert.That(_Applies(p, "Username") && _Applies(p, "Password") && _Applies(p, "AuthSource") && _Applies(p, "Tls"), Is.True);
		Assert.That(_Applies(p, "TlsInsecure") || _Applies(p, "TlsCertificateFile"), Is.False);

		p.Tls = true;
		Assert.That(_Applies(p, "TlsInsecure") && _Applies(p, "TlsCAFile") && _Applies(p, "TlsCertificateFile"), Is.True);
		Assert.That(_Applies(p, "TlsCertificatePassword"), Is.False);

		p.Tls = false;
		p.Authentication = MongoDbAuthentication.X509;
		Assert.That(_Applies(p, "Username") || _Applies(p, "Password") || _Applies(p, "Tls"), Is.False);
		Assert.That(_Applies(p, "TlsCertificateFile"), Is.True, "X.509 always uses TLS.");
		Assert.That(_Errors(p), Is.EqualTo(new[] { "TlsCertificateFile" }));

		p.TlsCertificateFile = "me.pfx";
		Assert.That(_Applies(p, "TlsCertificatePassword"), Is.True);
		Assert.That(_Errors(p), Is.Empty);
	}


	/// <summary>Tests the settings of a DNS seed list.</summary>
	[Test]
	public void MongoDb_Srv()
	{
		MongoDbProvider p = new() { Name = "x", Server = "cluster0.example.mongodb.net", UseSrv = true };
		Assert.That(_Applies(p, "Tls") || _Applies(p, "DirectConnection"), Is.False);
		Assert.That(_Applies(p, "TlsCAFile"), Is.True);
		Assert.That(_Errors(p), Is.Empty);

		p.Server = "cluster0.example.mongodb.net:27017";
		Assert.That(_Errors(p), Is.EqualTo(new[] { "Server" }));
		p.Server = "a.example.net,b.example.net";
		Assert.That(_Errors(p), Is.EqualTo(new[] { "Server" }));
	}


	/// <summary>Tests the port of hosts without their own port.</summary>
	[Test]
	public void MongoDb_Port()
	{
		MongoDbProvider p = new() { Server = "localhost", Port = 27040 };
		Assert.That(_Applies(p, "Port"), Is.True);
		Assert.That(new MongoDbConnectionStringBuilder(p.ConnectionString).Port, Is.EqualTo(27040));

		p.Port = MongoDbProvider.DEFAULT_PORT;
		Assert.That(new MongoDbConnectionStringBuilder(p.ConnectionString).Port, Is.Null);

		p.UseSrv = true;
		Assert.That(_Applies(p, "Port"), Is.False);
	}


	/// <summary>Tests that the settings of the results apply to a connection string as well.</summary>
	[Test]
	public void MongoDb_ConnectionString()
	{
		MongoDbProvider p = new() { EnhancedConnectionString = "Server=db", ResultShape = MongoDbResultShape.DOCUMENT, AllowFileAccess = true };
		Assert.That(_Applies(p, "ResultShape") && _Applies(p, "AllowFileAccess") && _Applies(p, "JavaScript"), Is.True);
		Assert.That(_Applies(p, "SampleSize"), Is.False, "The sample size only applies to columns.");

		MongoDbConnectionStringBuilder b = new(p.ConnectionString);
		Assert.That(b.ResultShape, Is.EqualTo(MongoDbResultShape.DOCUMENT));
		Assert.That(b.AllowFileAccess, Is.True);

		p.EnhancedConnectionString = "Server=db;Result Shape=Columns;Allow File Access=false";
		b = new(p.ConnectionString);
		Assert.That(b.ResultShape, Is.EqualTo(MongoDbResultShape.COLUMNS), "The connection string wins.");
		Assert.That(b.AllowFileAccess, Is.False);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: ODBC and SQLite                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the settings of a data source and a driver.</summary>
	[Test]
	public void Odbc_DataSource()
	{
		OdbcProvider p = new() { Name = "x" };
		Assert.That(_Applies(p, "Driver"), Is.True);
		Assert.That(_Errors(p), Is.EqualTo(new[] { "DataSource" }));

		p.Attributes = ["driver={SQLite3 ODBC Driver}", "Database=x.db"];
		Assert.That(_Errors(p), Is.Empty, "The driver can be an attribute.");

		p.Attributes = [];
		p.DataSource = "Sales";
		Assert.That(_Applies(p, "Driver"), Is.False);
		Assert.That(_Errors(p), Is.Empty);

		p.EnhancedConnectionString = "DSN=Sales";
		Assert.That(_Applies(p, "TreatAs") && _Applies(p, "Timeout") && _Applies(p, "CommandTimeout"), Is.True);
		Assert.That(_Applies(p, "DataSource"), Is.False);
	}


	/// <summary>Tests that a read-only database is not created.</summary>
	[Test]
	public void Sqlite_ReadOnly()
	{
		SqliteProvider p = new() { File = "x.db" };
		Assert.That(_Applies(p, "CreateIfMissing"), Is.True);

		p.ReadOnly = true;
		Assert.That(_Applies(p, "CreateIfMissing"), Is.False);
	}
}
