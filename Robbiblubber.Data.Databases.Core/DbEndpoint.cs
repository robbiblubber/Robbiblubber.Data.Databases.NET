namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a network endpoint: a host and a TCP port.</summary>
public sealed class DbEndpoint: IEquatable<DbEndpoint>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="host">Host name or IP address.</param>
	/// <param name="port">Port.</param>
	/// <exception cref="ArgumentException">Thrown when the host is empty.</exception>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the port is not between 1 and 65535.</exception>
	public DbEndpoint(string host, int port)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(host);
		ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535);

		Host = host.Trim();
		Port = port;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the host name or IP address.</summary>
	public string Host
	{
		get;
	}


	/// <summary>Gets the port.</summary>
	public int Port
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Parses a host with an optional port.</summary>
	/// <remarks>Accepted are <c>host</c>, <c>host:port</c>, <c>[IPv6]</c>, <c>[IPv6]:port</c> and an IPv6 address without brackets
	///          (which has no port then). Lists of hosts, paths and invalid ports are not accepted.</remarks>
	/// <param name="text">Text.</param>
	/// <param name="defaultPort">Port if the text has none.</param>
	/// <returns>Returns the endpoint, NULL if the text is not a single host with an optional port.</returns>
	public static DbEndpoint? Parse(string? text, int defaultPort)
	{
		if(string.IsNullOrWhiteSpace(text)) { return null; }

		text = text.Trim();
		if(text.IndexOfAny([',', ';', '/', '\\', ' ', '(', ')', '=']) >= 0) { return null; }

		string host = text;
		string? port = null;
		if(text.StartsWith('['))
		{
			int end = text.IndexOf(']');
			if(end < 2) { return null; }

			host = text[1..end];
			string rest = text[(end + 1)..];
			if(rest.Length > 0)
			{
				if(!rest.StartsWith(':')) { return null; }
				port = rest[1..];
			}
		}
		else if(text.Count(m => (m == ':')) == 1)
		{
			int i = text.IndexOf(':');
			host = text[..i];
			port = text[(i + 1)..];
		}

		int rval = defaultPort;
		if((port is not null) && ((!int.TryParse(port, System.Globalization.NumberStyles.None, null, out rval)))) { return null; }
		if((host.Length == 0) || (rval < 1) || (rval > 65535)) { return null; }

		return new(host, rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IEquatable<DbEndpoint>                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Host names are compared case-insensitively.</remarks>
	public bool Equals(DbEndpoint? other)
	{
		if(other is null) { return false; }
		return (string.Equals(Host, other.Host, StringComparison.OrdinalIgnoreCase) && (Port == other.Port));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool Equals(object? obj)
	{
		return Equals(obj as DbEndpoint);
	}


	/// <inheritdoc/>
	public override int GetHashCode()
	{
		return HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(Host), Port);
	}


	/// <inheritdoc/>
	/// <remarks>IPv6 addresses are written in brackets, for example <c>[::1]:5432</c>.</remarks>
	public override string ToString()
	{
		return ((Host.Contains(':') ? ("[" + Host + "]") : Host) + ":" + Port.ToString());
	}
}
