namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.MongoDb;



/// <summary>This class tests how the MongoDB provider finds and replaces the endpoint of the database for SSH tunnels. The tests
///          need no server.</summary>
[NonParallelizable]
public class SshMongoDbTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new MongoDbProviderDescriptor());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the endpoint in keywords.</summary>
	[Test]
	public void Endpoint_Keywords()
	{
		MongoDbProvider p = new() { Server = "db.example.org", Port = 27018 };
		Assert.That(p.SupportsSshTunnel, Is.True);
		Assert.That(p._GetEndpointForTest(p.ConnectionString), Is.EqualTo(new DbEndpoint("db.example.org", 27018)));

		p = new() { Server = "db.example.org:27019" };
		Assert.That(p._GetEndpointForTest(p.ConnectionString), Is.EqualTo(new DbEndpoint("db.example.org", 27019)));

		p = new() { Server = "a,b" };
		Assert.That(p._GetEndpointForTest(p.ConnectionString), Is.Null);

		p = new() { Server = "cluster.example.org", UseSrv = true };
		Assert.That(p._GetEndpointForTest(p.ConnectionString), Is.Null);

		p = new() { Server = "db.example.org", ReplicaSet = "rs0" };
		string cs = p._SetEndpointForTest(p.ConnectionString, new("127.0.0.1", 40007), new("db.example.org", 27017));
		Assert.That(p._GetEndpointForTest(cs), Is.EqualTo(new DbEndpoint("127.0.0.1", 40007)));
		Assert.That(cs, Does.Contain("rs0"));
	}


	/// <summary>Tests the endpoint in a URI.</summary>
	[Test]
	public void Endpoint_Uri()
	{
		MongoDbProvider p = new() { EnhancedConnectionString = "mongodb://db.example.org:27018/sales?replicaSet=rs0" };
		Assert.That(p._GetEndpointForTest(p.ConnectionString), Is.EqualTo(new DbEndpoint("db.example.org", 27018)));

		string cs = p._SetEndpointForTest(p.ConnectionString, new("127.0.0.1", 40008), new("db.example.org", 27018));
		Assert.That(cs, Does.Contain("127.0.0.1:40008"));
		Assert.That(cs, Does.Contain("directConnection=true"));

		p = new() { EnhancedConnectionString = "mongodb+srv://cluster.example.org/sales" };
		Assert.That(p._GetEndpointForTest(p.ConnectionString), Is.Null);

		p = new() { EnhancedConnectionString = "mongodb://h1,h2:27018/sales" };
		Assert.That(p._GetEndpointForTest(p.ConnectionString), Is.Null);
	}
}
