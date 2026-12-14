namespace Robbiblubber.Data.Databases.Ssh;

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;



/// <summary>This class reads the <c>known_hosts</c> file of OpenSSH.</summary>
/// <remarks>Supported are plain and hashed host names (<c>|1|salt|hash</c>), lists, ports in the form <c>[host]:port</c>,
///          the wildcards <c>*</c> and <c>?</c> and negated patterns. Lines with markers (<c>@cert-authority</c>,
///          <c>@revoked</c>) are skipped. The file is never written.</remarks>
internal static class _KnownHosts
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the default path of the file: <c>.ssh\known_hosts</c> in the profile of the user.</summary>
	internal static string _DefaultFile
	{
		get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh", "known_hosts"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns the name a host has in the file: the host name, or <c>[host]:port</c> for ports other than 22.</summary>
	/// <param name="host">Host name.</param>
	/// <param name="port">Port.</param>
	/// <returns>Returns the name.</returns>
	private static string _GetName(string host, int port)
	{
		return ((port == DbSsh.DEFAULT_PORT) ? host : ("[" + host + "]:" + port.ToString()));
	}


	/// <summary>Returns if a host matches a hashed entry.</summary>
	/// <param name="entry">Entry: <c>|1|salt|hash</c>, both in Base64.</param>
	/// <param name="name">Name of the host (see <see cref="_GetName"/>).</param>
	/// <returns>Returns TRUE if the host matches, otherwise returns FALSE.</returns>
	private static bool _MatchesHashed(string entry, string name)
	{
		string[] parts = entry.Split('|');
		if((parts.Length != 4) || (parts[1] != "1")) { return false; }

		try
		{
			byte[] salt = Convert.FromBase64String(parts[2]);
			byte[] hash = Convert.FromBase64String(parts[3]);
			return CryptographicOperations.FixedTimeEquals(HMACSHA1.HashData(salt, Encoding.ASCII.GetBytes(name)), hash);
		}
		catch(FormatException) { return false; }
	}


	/// <summary>Returns if a host matches a pattern list.</summary>
	/// <param name="patterns">Comma-separated patterns.</param>
	/// <param name="name">Name of the host (see <see cref="_GetName"/>).</param>
	/// <returns>Returns TRUE if a pattern matches and no negated pattern matches, otherwise returns FALSE.</returns>
	private static bool _Matches(string patterns, string name)
	{
		if(patterns.StartsWith('|')) { return _MatchesHashed(patterns, name); }

		bool rval = false;
		foreach(string i in patterns.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
		{
			bool negated = i.StartsWith('!');
			string p = (negated ? i.Substring(1) : i);
			string rx = "^" + Regex.Escape(p).Replace("\\*", ".*").Replace("\\?", ".") + "$";

			if(Regex.IsMatch(name, rx, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
			{
				if(negated) { return false; }
				rval = true;
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the keys of a host from a file.</summary>
	/// <param name="file">File.</param>
	/// <param name="host">Host name or IP address.</param>
	/// <param name="port">Port.</param>
	/// <returns>Returns the keys; an empty list if the file does not exist or cannot be read.</returns>
	internal static IReadOnlyList<DbSshHostKey> _Find(string file, string host, int port)
	{
		List<DbSshHostKey> rval = new();
		string name = _GetName(host.Trim().ToLowerInvariant(), port);

		string[] lines;
		try
		{
			if(!File.Exists(file)) { return rval; }
			lines = File.ReadAllLines(file);
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException) { return rval; }

		foreach(string i in lines)
		{
			string line = i.Trim();
			if((line.Length == 0) || line.StartsWith('#') || line.StartsWith('@')) { continue; }

			string[] parts = line.Split((char[]?) null, 4, StringSplitOptions.RemoveEmptyEntries);
			if(parts.Length < 3) { continue; }
			if(!_Matches(parts[0], name)) { continue; }

			try
			{
				rval.Add(new(host, port, parts[1], Convert.FromBase64String(parts[2])));
			}
			catch(FormatException) {}
		}
		return rval;
	}
}
