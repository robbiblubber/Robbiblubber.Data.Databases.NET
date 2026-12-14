namespace Robbiblubber.Data.Databases;

using Robbiblubber.Spellbook;



/// <summary>This class implements a host key store that keeps the keys in a ddn file.</summary>
/// <remarks>Every operation reads the file and every change writes it, so rqoon and rqsh can share the file. Keys are stored in
///          the section <c>keys</c> with host, port, algorithm and the key in Base64.</remarks>
public sealed class DdnSshHostKeyStore: IDbSshHostKeyStore
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default file name.</summary>
	public const string DEFAULT_FILE_NAME = "ssh.knownhosts";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock object.</summary>
	private readonly object _Lock = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="file">File. A relative path is relative to the user configuration path of the application; NULL or empty for
	///                    <see cref="DEFAULT_FILE_NAME"/>.</param>
	public DdnSshHostKeyStore(string? file = null)
	{
		if(string.IsNullOrWhiteSpace(file)) { file = DEFAULT_FILE_NAME; }

		FileName = (Path.IsPathRooted(file) ? file : Path.Combine(PathOp.UserConfigurationPath, file.TrimStart(' ', '\\', '/')));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads all keys.</summary>
	/// <returns>Returns the keys; entries that cannot be read are skipped.</returns>
	private List<DbSshHostKey> _Read()
	{
		List<DbSshHostKey> rval = new();
		if(!File.Exists(FileName)) { return rval; }

		DdnElement cfg = Ddn.Open(FileName, true);
		int length = cfg["keys/length"];

		for(int i = 0; i < length; i++)
		{
			DdnElement e = cfg["keys/[" + i.ToString() + "]"];
			try
			{
				string? host = e["host"];
				string? algorithm = e["algorithm"];
				string? key = e["key"];
				int port = e["port"];

				if(string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(algorithm) || string.IsNullOrWhiteSpace(key)) { continue; }
				rval.Add(new(host, port, algorithm, Convert.FromBase64String(key)));
			}
			catch(FormatException) {}
		}
		return rval;
	}


	/// <summary>Writes all keys.</summary>
	/// <param name="keys">Keys.</param>
	private void _Write(List<DbSshHostKey> keys)
	{
		DdnElement cfg = (File.Exists(FileName) ? Ddn.Open(FileName, true) : Ddn.Create());
		cfg.Remove("keys");

		for(int i = 0; i < keys.Count; i++)
		{
			string p = "keys/[" + i.ToString() + "]/";
			cfg[p + "host"] = keys[i].Host;
			cfg[p + "port"] = keys[i].Port;
			cfg[p + "algorithm"] = keys[i].Algorithm;
			cfg[p + "key"] = Convert.ToBase64String(keys[i].Key);
		}
		cfg["keys/length"] = keys.Count;

		string? dir = Path.GetDirectoryName(FileName);
		if(!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); }

		cfg.Save(FileName);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the full path of the file.</summary>
	public string FileName
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbSshHostKeyStore                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public IReadOnlyList<DbSshHostKey> Find(string host, int port)
	{
		ArgumentNullException.ThrowIfNull(host);
		lock(_Lock)
		{
			return _Read().Where(m => string.Equals(m.Host, host.Trim(), StringComparison.OrdinalIgnoreCase) && (m.Port == port)).ToList();
		}
	}


	/// <inheritdoc/>
	public void Save(DbSshHostKey key)
	{
		ArgumentNullException.ThrowIfNull(key);
		lock(_Lock)
		{
			List<DbSshHostKey> keys = _Read();
			keys.RemoveAll(m => (m.Host == key.Host) && (m.Port == key.Port) && (m.Algorithm == key.Algorithm));
			keys.Add(key);
			_Write(keys);
		}
	}


	/// <inheritdoc/>
	public bool Remove(string host, int port)
	{
		ArgumentNullException.ThrowIfNull(host);
		lock(_Lock)
		{
			List<DbSshHostKey> keys = _Read();
			if(keys.RemoveAll(m => string.Equals(m.Host, host.Trim(), StringComparison.OrdinalIgnoreCase) && (m.Port == port)) == 0) { return false; }
			_Write(keys);
			return true;
		}
	}
}
