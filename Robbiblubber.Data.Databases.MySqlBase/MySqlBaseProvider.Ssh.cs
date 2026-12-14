namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Data.Common;

using Robbiblubber.Localization;



/// <remarks>SSH tunnel support: the tunnel replaces <c>Server</c> and <c>Port</c> in the builder of the driver
///          (<see cref="_CreateConnectionStringBuilder"/>). Only TCP to a single host can be tunnelled; named pipes, Unix sockets,
///          shared memory and lists of hosts cannot.</remarks>
[DbSshTunnel]
public abstract partial class MySqlBaseProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a value of a connection string builder.</summary>
	/// <param name="builder">Builder.</param>
	/// <param name="keyword">Keyword.</param>
	/// <returns>Returns the value as text, NULL if the builder does not know the keyword.</returns>
	private static string? _GetSshValue(DbConnectionStringBuilder builder, string keyword)
	{
		try
		{
			return Convert.ToString(builder[keyword], System.Globalization.CultureInfo.InvariantCulture);
		}
		catch(Exception) { return null; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the endpoint of a connection string, with the reason if there is none.</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <returns>Returns the endpoint, NULL if there is none, and the message key and text that explain why.</returns>
	private (DbEndpoint? Endpoint, string? Key, string? Text) _ParseEndpoint(string connectionString)
	{
		DbConnectionStringBuilder cs = _CreateConnectionStringBuilder();
		cs.ConnectionString = connectionString;

		string server = (_GetSshValue(cs, "Server") ?? string.Empty).Trim();
		string protocol = (_GetSshValue(cs, "Connection Protocol") ?? string.Empty).Trim();

		if(server.Length == 0) { return (null, null, null); }
		if((protocol.Length > 0) && (!protocol.Equals("Sockets", StringComparison.OrdinalIgnoreCase)) &&
		   (!protocol.Equals("Socket", StringComparison.OrdinalIgnoreCase)) && (!protocol.Equals("Tcp", StringComparison.OrdinalIgnoreCase)))
		{
			return (null, "databases:ssh.error.socket", "A local socket or pipe cannot be reached through an SSH tunnel.");
		}
		if(server.StartsWith('/') || (server == "."))
		{
			return (null, "databases:ssh.error.socket", "A local socket or pipe cannot be reached through an SSH tunnel.");
		}
		if(server.Contains(',')) { return (null, "databases:ssh.error.multihost", "Only a single host can be reached through an SSH tunnel."); }

		int port = DEFAULT_PORT;
		if(int.TryParse(_GetSshValue(cs, "Port"), out int n) && (n > 0)) { port = n; }

		return (DbEndpoint.Parse(server, port), null, null);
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
		DbConnectionStringBuilder rval = _CreateConnectionStringBuilder();
		rval.ConnectionString = connectionString;

		rval["Server"] = endpoint.Host;
		rval["Port"] = (uint) endpoint.Port;
		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Reports pipes, sockets and host lists as errors, and <c>VerifyFull</c> as a warning, because the server certificate
	///          is checked against <c>127.0.0.1</c>.</remarks>
	protected override void _ValidateSshTunnel(string connectionString, ICollection<DbSettingIssue> issues)
	{
		(DbEndpoint? _, string? key, string? text) = _ParseEndpoint(connectionString);
		if(key is not null) { issues.Add(new(nameof(SshEnabled), key.LookUp(text!))); }

		DbConnectionStringBuilder cs = _CreateConnectionStringBuilder();
		cs.ConnectionString = connectionString;
		if(string.Equals(_GetSshValue(cs, "SSL Mode"), "VerifyFull", StringComparison.OrdinalIgnoreCase))
		{
			issues.Add(new(nameof(SshEnabled), "databases:ssh.warning.hostname".LookUp("Through an SSH tunnel, the check of the host name in the server certificate fails. Check only the certificate authority (VerifyCA) instead."),
						   DbSettingIssueSeverity.WARNING));
		}
	}
}
