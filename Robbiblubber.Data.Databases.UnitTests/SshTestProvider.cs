namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data;
using System.Data.Common;



/// <summary>This class implements a provider for SSH tunnel tests: it creates <see cref="SshTestConnection"/>s with a
///          connection string <c>Host=…;Port=…</c>.</summary>
[DbSshTunnel]
public sealed class SshTestProvider: DbProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the connections created by all instances.</summary>
	public static List<SshTestConnection> Connections
	{
		get;
	} = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the host; several hosts separated by commas cannot be tunneled.</summary>
	public string Host
	{
		get; set;
	} = "db.example.com";


	/// <summary>Gets or sets the port.</summary>
	public int Port
	{
		get; set;
	} = 5432;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderBase                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _BuildConnectionString()
	{
		return new DbConnectionStringBuilder() { ["Host"] = Host, ["Port"] = Port }.ConnectionString;
	}


	/// <inheritdoc/>
	protected override DbEndpoint? _GetEndpoint(string connectionString)
	{
		DbConnectionStringBuilder cs = new() { ConnectionString = connectionString };
		string host = (cs.TryGetValue("Host", out object? h) ? (Convert.ToString(h) ?? string.Empty) : string.Empty);
		int port = (cs.TryGetValue("Port", out object? p) ? Convert.ToInt32(p) : 5432);

		if(string.IsNullOrWhiteSpace(host) || host.Contains(',')) { return null; }
		return new(host, port);
	}


	/// <inheritdoc/>
	protected override string _SetEndpoint(string connectionString, DbEndpoint endpoint, DbEndpoint original)
	{
		DbConnectionStringBuilder cs = new() { ConnectionString = connectionString };
		cs["Host"] = endpoint.Host;
		cs["Port"] = endpoint.Port;
		cs["Original"] = original.ToString();

		return cs.ConnectionString;
	}


	/// <inheritdoc/>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		SshTestConnection rval = new(connectionString);
		lock(Connections) { Connections.Add(rval); }
		return rval;
	}


	/// <inheritdoc/>
	protected override ICatalog _CreateCatalog()
	{
		throw new NotSupportedException();
	}
}
