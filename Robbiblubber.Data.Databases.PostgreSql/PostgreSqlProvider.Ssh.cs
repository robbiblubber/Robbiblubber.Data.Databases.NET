namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Collections.Concurrent;

using Npgsql;

using Robbiblubber.Localization;



/// <remarks>SSH tunnel support: the tunnel replaces <c>Host</c> and <c>Port</c>. A list of hosts and a Unix socket cannot be
///          tunnelled. Sign-ins that create tokens for the server (<see cref="PostgreSqlAuthentication.AWS_IAM"/>) see the original
///          host and port (<see cref="_RestoreEndpoint"/>).</remarks>
[DbSshTunnel]
public sealed partial class PostgreSqlProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Original endpoints of the database per local endpoint of a tunnel.</summary>
	private static readonly ConcurrentDictionary<DbEndpoint, DbEndpoint> _SshOriginals = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the original host and port for the settings of a connection that runs through an SSH tunnel.</summary>
	/// <param name="settings">Settings of the connection.</param>
	/// <returns>Returns a copy of the settings with the original host and port if the connection runs through an SSH tunnel,
	///          otherwise the settings.</returns>
	private static NpgsqlConnectionStringBuilder _RestoreEndpoint(NpgsqlConnectionStringBuilder settings)
	{
		if(string.IsNullOrEmpty(settings.Host) || (settings.Port <= 0)) { return settings; }
		if(!_SshOriginals.TryGetValue(new(settings.Host, settings.Port), out DbEndpoint? original)) { return settings; }

		return new(settings.ConnectionString) { Host = original.Host, Port = original.Port };
	}


	/// <summary>Gets the endpoint of a connection string, with the reason if there is none.</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <returns>Returns the endpoint, NULL if there is none, and the message key and text that explain why.</returns>
	private static (DbEndpoint? Endpoint, string? Key, string? Text) _ParseEndpoint(string connectionString)
	{
		NpgsqlConnectionStringBuilder cs = new(connectionString);
		string host = (cs.Host ?? string.Empty).Trim();

		if(host.Length == 0) { return (null, null, null); }
		if(host.Contains(',')) { return (null, "databases:ssh.error.multihost", "Only a single host can be reached through an SSH tunnel."); }
		if(host.StartsWith('/') || host.StartsWith('@'))
		{
			return (null, "databases:ssh.error.socket", "A local socket or pipe cannot be reached through an SSH tunnel.");
		}

		return (DbEndpoint.Parse(host, ((cs.Port > 0) ? cs.Port : DEFAULT_PORT)), null, null);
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


	/// <summary>Gets the original host and port for the settings of a connection (for tests).</summary>
	/// <param name="settings">Settings of the connection.</param>
	/// <returns>Returns the settings with the original endpoint.</returns>
	internal static NpgsqlConnectionStringBuilder _RestoreEndpointForTest(NpgsqlConnectionStringBuilder settings)
	{
		return _RestoreEndpoint(settings);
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
	/// <remarks>Sets <c>Host</c> and <c>Port</c>; the original endpoint is remembered for the sign-in.</remarks>
	protected override string _SetEndpoint(string connectionString, DbEndpoint endpoint, DbEndpoint original)
	{
		NpgsqlConnectionStringBuilder rval = new(connectionString) { Host = endpoint.Host, Port = endpoint.Port };

		_SshOriginals[endpoint] = original;
		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Reports host lists and sockets as errors, and <c>VerifyFull</c> as a warning, because the server certificate is
	///          checked against <c>127.0.0.1</c>.</remarks>
	protected override void _ValidateSshTunnel(string connectionString, ICollection<DbSettingIssue> issues)
	{
		(DbEndpoint? _, string? key, string? text) = _ParseEndpoint(connectionString);
		if(key is not null) { issues.Add(new(nameof(SshEnabled), key.LookUp(text!))); }

		if(new NpgsqlConnectionStringBuilder(connectionString).SslMode == Npgsql.SslMode.VerifyFull)
		{
			issues.Add(new(nameof(SshEnabled), "databases:ssh.warning.hostname".LookUp("Through an SSH tunnel, the check of the host name in the server certificate fails. Check only the certificate authority (VerifyCA) instead."),
						   DbSettingIssueSeverity.WARNING));
		}
	}
}
