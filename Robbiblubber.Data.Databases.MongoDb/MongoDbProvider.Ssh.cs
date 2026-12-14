namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Driver;
using MongoDB.Driver.Core.Configuration;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;



/// <remarks>SSH tunnel support: the tunnel replaces the host and port, in the keywords or in the URI, and sets
///          <c>directConnection</c>; otherwise the driver would look for the members of a replica set under their own names.
///          DNS seed lists (<c>mongodb+srv</c>) and several hosts cannot be tunnelled.</remarks>
[DbSshTunnel]
public sealed partial class MongoDbProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the endpoint of a connection string, with the reason if there is none.</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <returns>Returns the endpoint, NULL if there is none, the message key and text that explain why, and if the connection
	///          uses TLS with a check of the host name.</returns>
	private static (DbEndpoint? Endpoint, string? Key, string? Text, bool CheckedTls) _ParseEndpoint(string connectionString)
	{
		MongoDbConnectionStringBuilder cs = new(connectionString);
		object? useSrv = cs.UseSrv;
		object? tls = cs.Tls;
		object? insecure = cs.TlsInsecure;
		bool checkedTls = ((tls is true) && (insecure is not true));

		if(cs.Uri.Length > 0)
		{
			MongoUrlBuilder url = new(cs.Uri);
			checkedTls |= (url.UseTls && (!url.AllowInsecureTls) && (insecure is not true));

			if((useSrv is true) || (url.Scheme == ConnectionStringScheme.MongoDBPlusSrv))
			{
				return (null, "databases:ssh.error.srv", "A DNS seed list cannot be reached through an SSH tunnel.", checkedTls);
			}
			MongoServerAddress[] servers = url.Servers.ToArray();
			if(servers.Length > 1) { return (null, "databases:ssh.error.multihost", "Only a single host can be reached through an SSH tunnel.", checkedTls); }
			if(servers.Length == 0) { return (null, null, null, checkedTls); }
			if(servers[0].Host.EndsWith(".sock", StringComparison.OrdinalIgnoreCase) || servers[0].Host.StartsWith('/'))
			{
				return (null, "databases:ssh.error.socket", "A local socket or pipe cannot be reached through an SSH tunnel.", checkedTls);
			}
			return (new(servers[0].Host, ((servers[0].Port > 0) ? servers[0].Port : DEFAULT_PORT)), null, null, checkedTls);
		}

		if(useSrv is true) { return (null, "databases:ssh.error.srv", "A DNS seed list cannot be reached through an SSH tunnel.", checkedTls); }

		string host = (cs.Host ?? string.Empty).Trim();
		if(host.Length == 0) { return (null, null, null, checkedTls); }
		if(host.Contains(',')) { return (null, "databases:ssh.error.multihost", "Only a single host can be reached through an SSH tunnel.", checkedTls); }
		if(host.StartsWith('/') || host.EndsWith(".sock", StringComparison.OrdinalIgnoreCase))
		{
			return (null, "databases:ssh.error.socket", "A local socket or pipe cannot be reached through an SSH tunnel.", checkedTls);
		}

		object? port = cs.Port;
		return (DbEndpoint.Parse(host, (((port is int n) && (n > 0)) ? n : DEFAULT_PORT)), null, null, checkedTls);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the endpoint of a connection string (for tests).</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <returns>Returns the endpoint, NULL if there is none.</returns>
	internal DbEndpoint? _GetEndpointForTest(string connectionString)
	{
		return _GetEndpoint(connectionString);
	}


	/// <summary>Replaces the endpoint of a connection string (for tests).</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <param name="endpoint">New endpoint.</param>
	/// <param name="original">Original endpoint.</param>
	/// <returns>Returns the changed connection string.</returns>
	internal string _SetEndpointForTest(string connectionString, DbEndpoint endpoint, DbEndpoint original)
	{
		return _SetEndpoint(connectionString, endpoint, original);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderBase                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override DbEndpoint? _GetEndpoint(string connectionString)
	{
		return _ParseEndpoint(connectionString).Endpoint;
	}


	/// <inheritdoc/>
	protected override string _SetEndpoint(string connectionString, DbEndpoint endpoint, DbEndpoint original)
	{
		MongoDbConnectionStringBuilder rval = new(connectionString);

		if(rval.Uri.Length > 0)
		{
			MongoUrlBuilder url = new(rval.Uri);
			url.Server = new(endpoint.Host, endpoint.Port);
			url.DirectConnection = true;
			rval.Uri = url.ToMongoUrl().Url;
		}
		else
		{
			rval.Host = endpoint.Host;
			rval.Port = endpoint.Port;
			rval.DirectConnection = true;
		}
		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Reports DNS seed lists, several hosts and sockets as errors, and TLS with a check of the host name as a
	///          warning.</remarks>
	protected override void _ValidateSshTunnel(string connectionString, ICollection<DbSettingIssue> issues)
	{
		(DbEndpoint? _, string? key, string? text, bool checkedTls) = _ParseEndpoint(connectionString);
		if(key is not null) { issues.Add(new(nameof(SshEnabled), key.LookUp(text!))); }

		if(checkedTls)
		{
			issues.Add(new(nameof(SshEnabled), "databases:ssh.warning.tlsname".LookUp("Through an SSH tunnel, the check of the host name in the server certificate fails."),
						   DbSettingIssueSeverity.WARNING));
		}
	}
}
