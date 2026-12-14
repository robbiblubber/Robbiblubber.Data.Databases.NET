namespace Robbiblubber.Data.Databases.SqlServer;

using Microsoft.Data.SqlClient;

using Robbiblubber.Localization;



/// <remarks>SSH tunnel support: the tunnel replaces the data source with <c>tcp:127.0.0.1,port</c>. A named instance needs a
///          fixed port (in the server name or <see cref="DbProviderBase.SshTargetPort"/>), because the SQL Server Browser
///          (UDP 1434) cannot be tunnelled. The host name in the server certificate is checked against the original host
///          (<c>HostNameInCertificate</c>), and integrated security uses the SPN of the original host (<c>ServerSPN</c>).</remarks>
[DbSshTunnel]
public sealed partial class SqlServerProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default port of SQL Server.</summary>
	private const int _SSH_DEFAULT_PORT = 1433;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the endpoint of a connection string, with the reason if there is none.</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <returns>Returns the endpoint, NULL if there is none, and the message key and text that explain why.</returns>
	private (DbEndpoint? Endpoint, string? Key, string? Text) _ParseEndpoint(string connectionString)
	{
		string source = (new SqlConnectionStringBuilder(connectionString).DataSource ?? string.Empty).Trim();

		if(source.Length == 0) { return (null, null, null); }
		if(source.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase)) { source = source[4..].Trim(); }
		else if(source.StartsWith("np:", StringComparison.OrdinalIgnoreCase) || source.StartsWith("lpc:", StringComparison.OrdinalIgnoreCase) ||
				source.StartsWith(@"\\") || source.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase))
		{
			return (null, "databases:ssh.error.socket", "A local socket or pipe cannot be reached through an SSH tunnel.");
		}
		else if(source.StartsWith("admin:", StringComparison.OrdinalIgnoreCase)) { return (null, null, null); }

		string[] parts = source.Split(',');
		if(parts.Length > 2) { return (null, null, null); }

		string host = parts[0].Trim();
		string? instance = null;
		int backslash = host.IndexOf('\\');
		if(backslash >= 0)
		{
			instance = host[(backslash + 1)..].Trim();
			host = host[..backslash].Trim();
		}
		if((host == ".") || host.Equals("(local)", StringComparison.OrdinalIgnoreCase)) { host = "localhost"; }
		if(host.Length == 0) { return (null, null, null); }

		int port;
		if(parts.Length == 2)
		{
			if((!int.TryParse(parts[1].Trim(), out port)) || (port < 1) || (port > 65535)) { return (null, null, null); }
		}
		else if(!string.IsNullOrEmpty(instance))
		{
			if(SshTargetPort <= 0)
			{
				return (null, "databases:ssh.error.instance", "A named instance needs a port, because the SQL Server Browser cannot be reached through an SSH tunnel. Enter the port of the instance in \"Database port (seen from the SSH server)\".");
			}
			port = SshTargetPort;
		}
		else { port = _SSH_DEFAULT_PORT; }

		if(host.StartsWith('[') && host.EndsWith(']')) { host = host[1..^1]; }
		return (new(host, port), null, null);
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
	/// <remarks>Unless the connection string sets them, <c>HostNameInCertificate</c> becomes the original host, and with
	///          integrated security <c>ServerSPN</c> becomes <c>MSSQLSvc/host:port</c> of the original endpoint.
	///          <c>MultiSubnetFailover</c> is switched off, it does not work with a single local address.</remarks>
	protected override string _SetEndpoint(string connectionString, DbEndpoint endpoint, DbEndpoint original)
	{
		SqlConnectionStringBuilder rval = new(connectionString);

		rval.DataSource = ("tcp:" + (endpoint.Host.Contains(':') ? ("[" + endpoint.Host + "]") : endpoint.Host) + "," + endpoint.Port.ToString());
		rval.MultiSubnetFailover = false;
		if(string.IsNullOrEmpty(rval.HostNameInCertificate)) { rval.HostNameInCertificate = original.Host; }
		if((rval.IntegratedSecurity || (rval.Authentication is SqlAuthenticationMethod.ActiveDirectoryIntegrated)) && string.IsNullOrEmpty(rval.ServerSPN))
		{
			rval.ServerSPN = ("MSSQLSvc/" + original.Host + ":" + original.Port.ToString());
		}
		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Reports pipes, shared memory and named instances without port as errors.</remarks>
	protected override void _ValidateSshTunnel(string connectionString, ICollection<DbSettingIssue> issues)
	{
		(DbEndpoint? _, string? key, string? text) = _ParseEndpoint(connectionString);
		if(key is not null) { issues.Add(new(nameof(SshEnabled), key.LookUp(text!))); }
	}
}
