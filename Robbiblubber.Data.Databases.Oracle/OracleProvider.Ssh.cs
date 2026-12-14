namespace Robbiblubber.Data.Databases.Oracle;

using System.Text.RegularExpressions;

using global::Oracle.ManagedDataAccess.Client;

using Robbiblubber.Localization;



/// <remarks>SSH tunnel support: the tunnel replaces host and port of an Easy Connect data source
///          (<see cref="OracleConnectionType.EASY_CONNECT"/>, <c>//host:port/service</c>). Net service names and connect descriptors cannot be
///          tunnelled. A listener that redirects the client to another host or port (shared servers, RAC) does not work through a
///          tunnel either.</remarks>
[DbSshTunnel]
public sealed partial class OracleProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the regular expression for Easy Connect data sources.</summary>
	/// <returns>Returns the regular expression.</returns>
	[GeneratedRegex(@"^\s*(?:(?<protocol>tcps?)://|//)?(?<host>\[[^\]]+\]|[^:/\s\[\]()]+)(?::(?<port>\d+))?(?<rest>/.*)?\s*$", RegexOptions.IgnoreCase)]
	private static partial Regex _EasyConnect();


	/// <summary>Parses an Easy Connect data source.</summary>
	/// <param name="source">Data source.</param>
	/// <returns>Returns the match, NULL if the data source is no Easy Connect string with a host.</returns>
	private static Match? _ParseEasyConnect(string? source)
	{
		if(string.IsNullOrWhiteSpace(source) || source.Contains('(')) { return null; }

		Match rval = _EasyConnect().Match(source);
		if(!rval.Success) { return null; }

		// a plain name without "//", port or service is a net service name
		if((!source.TrimStart().StartsWith("//")) && (!rval.Groups["protocol"].Success) && (!rval.Groups["port"].Success) && (!rval.Groups["rest"].Success)) { return null; }
		return rval;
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
		Match? m = _ParseEasyConnect(new OracleConnectionStringBuilder(connectionString).DataSource);
		if(m is null) { return null; }

		string host = m.Groups["host"].Value.Trim('[', ']');
		int port = DEFAULT_PORT;
		if(m.Groups["port"].Success && ((!int.TryParse(m.Groups["port"].Value, out port)) || (port < 1) || (port > 65535))) { return null; }

		return new(host, port);
	}


	/// <inheritdoc/>
	protected override string _SetEndpoint(string connectionString, DbEndpoint endpoint, DbEndpoint original)
	{
		OracleConnectionStringBuilder rval = new(connectionString);
		Match m = (_ParseEasyConnect(rval.DataSource) ?? throw new NotSupportedException("The data source is no Easy Connect string."));

		string host = (endpoint.Host.Contains(':') ? ("[" + endpoint.Host + "]") : endpoint.Host);
		string prefix = (m.Groups["protocol"].Success ? (m.Groups["protocol"].Value + "://") : "//");
		rval.DataSource = (prefix + host + ":" + endpoint.Port.ToString() + m.Groups["rest"].Value);
		return rval.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Reports net service names and connect descriptors as errors, and TCPS as a warning, because the server certificate
	///          is checked against <c>127.0.0.1</c>.</remarks>
	protected override void _ValidateSshTunnel(string connectionString, ICollection<DbSettingIssue> issues)
	{
		Match? m = _ParseEasyConnect(new OracleConnectionStringBuilder(connectionString).DataSource);

		if(m is null)
		{
			issues.Add(new(nameof(SshEnabled), "databases:ssh.error.tns".LookUp("Only Easy Connect (host, port and service) can be reached through an SSH tunnel, net service names and connect descriptors cannot.")));
		}
		else if(m.Groups["protocol"].Value.Equals("tcps", StringComparison.OrdinalIgnoreCase))
		{
			issues.Add(new(nameof(SshEnabled), "databases:ssh.warning.hostname".LookUp("Through an SSH tunnel, the check of the host name in the server certificate fails. Check only the certificate authority (VerifyCA) instead."),
						   DbSettingIssueSeverity.WARNING));
		}
	}
}
