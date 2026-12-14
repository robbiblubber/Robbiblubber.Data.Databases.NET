namespace Robbiblubber.Data.Databases.UnitTests;

using Npgsql;

using Robbiblubber.Data.Databases.MariaDb;
using Robbiblubber.Data.Databases.MySql;
using Robbiblubber.Data.Databases.Oracle;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.SqlServer;

using Microsoft.Data.SqlClient;



/// <summary>This class tests how the providers find and replace the endpoint of the database for SSH tunnels. The tests need no
///          server.</summary>
[NonParallelizable]
public class SshProviderTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the SSH issues of a provider.</summary>
	/// <param name="provider">Provider; SSH is switched on.</param>
	/// <returns>Returns the issues of the setting <see cref="DbProviderBase.SshEnabled"/>.</returns>
	private static DbSettingIssue[] _SshIssues(DbProviderBase provider)
	{
		provider.Name = "Test";
		provider.SshEnabled = true;
		provider.SshHost = "bastion";
		provider.SshUser = "alex";
		DbSsh.Connector ??= new SshTestConnector();

		return provider.ValidateSettings().Where(m => m.Setting == nameof(DbProviderBase.SshEnabled)).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the providers.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new PostgreSqlProviderDescriptor());
		DbProviders.Register(new MySqlProviderDescriptor());
		DbProviders.Register(new MariaDbProviderDescriptor());
		DbProviders.Register(new SqlServerProviderDescriptor());
		DbProviders.Register(new OracleProviderDescriptor());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the providers declare SSH support.</summary>
	[Test]
	public void Support()
	{
		Assert.That(new PostgreSqlProvider().SupportsSshTunnel, Is.True);
		Assert.That(new MySqlProvider().SupportsSshTunnel, Is.True);
		Assert.That(new MariaDbProvider().SupportsSshTunnel, Is.True);
		Assert.That(new SqlServerProvider().SupportsSshTunnel, Is.True);
		Assert.That(new OracleProvider().SupportsSshTunnel, Is.True);
		Assert.That(new MariaDbProvider().Descriptor.Settings.Any(m => m.Name == nameof(DbProviderBase.SshHost)), Is.True);
	}


	/// <summary>Tests the endpoint of PostgreSQL.</summary>
	[Test]
	public void PostgreSql_Endpoint()
	{
		PostgreSqlProvider p = new();

		Assert.That(p._GetEndpointForTest("Host=db.example.org;Port=5433"), Is.EqualTo(new DbEndpoint("db.example.org", 5433)));
		Assert.That(p._GetEndpointForTest("Host=db.example.org"), Is.EqualTo(new DbEndpoint("db.example.org", 5432)));
		Assert.That(p._GetEndpointForTest("Host=db.example.org:5434"), Is.EqualTo(new DbEndpoint("db.example.org", 5434)));
		Assert.That(p._GetEndpointForTest("Host=a,b"), Is.Null);
		Assert.That(p._GetEndpointForTest("Host=/var/run/postgresql"), Is.Null);

		NpgsqlConnectionStringBuilder cs = new(p._SetEndpointForTest("Host=db.example.org;Port=5433;Database=sales;SSL Mode=Require",
																	 new("127.0.0.1", 40001), new("db.example.org", 5433)));
		Assert.That(cs.Host, Is.EqualTo("127.0.0.1"));
		Assert.That(cs.Port, Is.EqualTo(40001));
		Assert.That(cs.Database, Is.EqualTo("sales"));
		Assert.That(cs.SslMode, Is.EqualTo(SslMode.Require));
	}


	/// <summary>Tests that the sign-in of PostgreSQL sees the original endpoint.</summary>
	[Test]
	public void PostgreSql_RestoreEndpoint()
	{
		PostgreSqlProvider p = new();
		string cs = p._SetEndpointForTest("Host=mydb.abc.eu-central-1.rds.amazonaws.com;Port=5432;Username=alex", new("127.0.0.1", 40002),
										  new("mydb.abc.eu-central-1.rds.amazonaws.com", 5432));

		NpgsqlConnectionStringBuilder restored = PostgreSqlProvider._RestoreEndpointForTest(new(cs));
		Assert.That(restored.Host, Is.EqualTo("mydb.abc.eu-central-1.rds.amazonaws.com"));
		Assert.That(restored.Port, Is.EqualTo(5432));
		Assert.That(restored.Username, Is.EqualTo("alex"));

		NpgsqlConnectionStringBuilder other = new("Host=other;Port=5432");
		Assert.That(PostgreSqlProvider._RestoreEndpointForTest(other), Is.SameAs(other));
	}


	/// <summary>Tests the SSH issues of PostgreSQL.</summary>
	[Test]
	public void PostgreSql_Issues()
	{
		DbSettingIssue[] issues = _SshIssues(new PostgreSqlProvider() { Host = "a,b" });
		Assert.That(issues.Length, Is.EqualTo(1));
		Assert.That(issues[0].IsError, Is.True);
		Assert.That(issues[0].Message, Does.Contain("single host"));

		issues = _SshIssues(new PostgreSqlProvider() { Host = "db", SslMode = PostgreSqlSslMode.VERIFY_FULL });
		Assert.That(issues.Length, Is.EqualTo(1));
		Assert.That(issues[0].IsError, Is.False);

		Assert.That(_SshIssues(new PostgreSqlProvider() { Host = "db" }), Is.Empty);
	}


	/// <summary>Tests the endpoint of MySQL and MariaDB.</summary>
	[Test]
	public void MySql_Endpoint()
	{
		MySqlProvider p = new();
		MariaDbProvider q = new();

		Assert.That(p._GetEndpointForTest("Server=db.example.org;Port=3307"), Is.EqualTo(new DbEndpoint("db.example.org", 3307)));
		Assert.That(q._GetEndpointForTest("Server=db.example.org"), Is.EqualTo(new DbEndpoint("db.example.org", 3306)));
		Assert.That(p._GetEndpointForTest("Server=a,b"), Is.Null);
		Assert.That(p._GetEndpointForTest("Server=.;Protocol=Pipe"), Is.Null);
		Assert.That(q._GetEndpointForTest("Server=db;Connection Protocol=Unix"), Is.Null);
		Assert.That(p._GetEndpointForTest("Server=/var/run/mysqld/mysqld.sock"), Is.Null);

		string cs = q._SetEndpointForTest("Server=db.example.org;Port=3307;Database=sales", new("127.0.0.1", 40003), new("db.example.org", 3307));
		Assert.That(q._GetEndpointForTest(cs), Is.EqualTo(new DbEndpoint("127.0.0.1", 40003)));
		Assert.That(cs, Does.Contain("sales"));
	}


	/// <summary>Tests the SSH issues of MySQL.</summary>
	[Test]
	public void MySql_Issues()
	{
		DbSettingIssue[] issues = _SshIssues(new MySqlProvider() { Host = "db", Protocol = Databases.MySqlBase.MySqlBaseProtocol.NAMED_PIPE });
		Assert.That(issues.Length, Is.EqualTo(1));
		Assert.That(issues[0].Message, Does.Contain("pipe"));

		issues = _SshIssues(new MariaDbProvider() { Host = "db", SslMode = Databases.MySqlBase.MySqlBaseSslMode.VERIFY_FULL });
		Assert.That(issues.Length, Is.EqualTo(1));
		Assert.That(issues[0].IsError, Is.False);

		Assert.That(_SshIssues(new MySqlProvider() { Host = "db" }), Is.Empty);
	}


	/// <summary>Tests the endpoint of SQL Server.</summary>
	[Test]
	public void SqlServer_Endpoint()
	{
		SqlServerProvider p = new();

		Assert.That(p._GetEndpointForTest("Data Source=db.example.org"), Is.EqualTo(new DbEndpoint("db.example.org", 1433)));
		Assert.That(p._GetEndpointForTest("Data Source=tcp:db.example.org,1500"), Is.EqualTo(new DbEndpoint("db.example.org", 1500)));
		Assert.That(p._GetEndpointForTest(@"Data Source=db\SQLEXPRESS,1501"), Is.EqualTo(new DbEndpoint("db", 1501)));
		Assert.That(p._GetEndpointForTest(@"Data Source=db\SQLEXPRESS"), Is.Null);
		Assert.That(p._GetEndpointForTest("Data Source=."), Is.EqualTo(new DbEndpoint("localhost", 1433)));
		Assert.That(p._GetEndpointForTest(@"Data Source=np:\\db\pipe\sql\query"), Is.Null);
		Assert.That(p._GetEndpointForTest(@"Data Source=(localdb)\MSSQLLocalDB"), Is.Null);

		p.SshTargetPort = 1502;
		Assert.That(p._GetEndpointForTest(@"Data Source=db\SQLEXPRESS"), Is.EqualTo(new DbEndpoint("db", 1502)));
	}


	/// <summary>Tests that SQL Server checks the certificate and the SPN against the original host.</summary>
	[Test]
	public void SqlServer_SetEndpoint()
	{
		SqlServerProvider p = new();

		SqlConnectionStringBuilder cs = new(p._SetEndpointForTest(@"Data Source=db.example.org\SQL,1500;Initial Catalog=sales;Integrated Security=true;MultiSubnetFailover=true",
																  new("127.0.0.1", 40004), new("db.example.org", 1500)));
		Assert.That(cs.DataSource, Is.EqualTo("tcp:127.0.0.1,40004"));
		Assert.That(cs.InitialCatalog, Is.EqualTo("sales"));
		Assert.That(cs.HostNameInCertificate, Is.EqualTo("db.example.org"));
		Assert.That(cs.ServerSPN, Is.EqualTo("MSSQLSvc/db.example.org:1500"));
		Assert.That(cs.MultiSubnetFailover, Is.False);

		cs = new(p._SetEndpointForTest("Data Source=db;User ID=sa;HostNameInCertificate=cert.example.org", new("127.0.0.1", 40005), new("db", 1433)));
		Assert.That(cs.HostNameInCertificate, Is.EqualTo("cert.example.org"));
		Assert.That(cs.ServerSPN, Is.Empty);
	}


	/// <summary>Tests the SSH issues of SQL Server.</summary>
	[Test]
	public void SqlServer_Issues()
	{
		DbSettingIssue[] issues = _SshIssues(new SqlServerProvider() { Server = @"db\SQLEXPRESS" });
		Assert.That(issues.Length, Is.EqualTo(1));
		Assert.That(issues[0].Message, Does.Contain("named instance"));

		SqlServerProvider p = new() { Server = @"db\SQLEXPRESS" };
		p.SshTargetPort = 1433;
		Assert.That(_SshIssues(p), Is.Empty);
	}


	/// <summary>Tests the endpoint of Oracle.</summary>
	[Test]
	public void Oracle_Endpoint()
	{
		OracleProvider p = new();

		Assert.That(p._GetEndpointForTest("Data Source=//db.example.org:1522/ORCLPDB1"), Is.EqualTo(new DbEndpoint("db.example.org", 1522)));
		Assert.That(p._GetEndpointForTest("Data Source=db.example.org/ORCLPDB1"), Is.EqualTo(new DbEndpoint("db.example.org", 1521)));
		Assert.That(p._GetEndpointForTest("Data Source=tcps://db.example.org:2484/ORCLPDB1"), Is.EqualTo(new DbEndpoint("db.example.org", 2484)));
		Assert.That(p._GetEndpointForTest("Data Source=//[::1]:1523/X"), Is.EqualTo(new DbEndpoint("::1", 1523)));
		Assert.That(p._GetEndpointForTest("Data Source=ORCL"), Is.Null);
		Assert.That(p._GetEndpointForTest("Data Source=(DESCRIPTION=(ADDRESS=(PROTOCOL=TCP)(HOST=db)(PORT=1521))(CONNECT_DATA=(SERVICE_NAME=X)))"), Is.Null);

		string cs = p._SetEndpointForTest("Data Source=tcps://db.example.org:2484/ORCLPDB1;User Id=scott", new("127.0.0.1", 40006), new("db.example.org", 2484));
		Assert.That(cs, Does.Contain("tcps://127.0.0.1:40006/ORCLPDB1"));
		Assert.That(cs, Does.Contain("scott"));
	}


	/// <summary>Tests the SSH issues of Oracle.</summary>
	[Test]
	public void Oracle_Issues()
	{
		DbSettingIssue[] issues = _SshIssues(new OracleProvider() { ConnectionType = OracleConnectionType.TNS_ALIAS, TnsAlias = "ORCL" });
		Assert.That(issues.Length, Is.EqualTo(1));
		Assert.That(issues[0].Message, Does.Contain("Easy Connect"));

		Assert.That(_SshIssues(new OracleProvider() { Host = "db", ServiceName = "ORCLPDB1" }), Is.Empty);
	}
}
