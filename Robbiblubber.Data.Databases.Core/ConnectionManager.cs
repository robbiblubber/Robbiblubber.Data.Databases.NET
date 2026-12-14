namespace Robbiblubber.Data.Databases;



/// <summary>This class manages the connection files loaded by a user.</summary>
/// <remarks><para>Per user, only the list of loaded files and their order is kept, in an <see cref="IConnectionListStore"/>. Files are
///          the topmost level; there are no folders above them.</para>
///          <para>Files are loaded asynchronously; encrypted files stay locked until they are unlocked, usually when the user opens
///          them for the first time.</para>
///          <para>Paths of files that cannot be loaded are kept in the store, so the files reappear when they become available
///          again. Changes to the list are written to the store immediately.</para></remarks>
public sealed class ConnectionManager
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>All paths of the store in their order, including paths of files that could not be loaded.</summary>
	private readonly List<string> _Paths = new();

	/// <summary>Loaded files by their full path.</summary>
	private readonly Dictionary<string, ConnectionFile> _Loaded = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Loaded files in their order.</summary>
	private List<ConnectionFile> _Files = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="store">Store for the list of loaded files, NULL for a <see cref="DdnConnectionListStore"/> with default
	///                     settings.</param>
	public ConnectionManager(IConnectionListStore? store = null)
	{
		Store = (store ?? new DdnConnectionListStore());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the index of a path in the list of all paths.</summary>
	/// <param name="path">Full path.</param>
	/// <returns>Returns the index, -1 if the path is not in the list.</returns>
	private int _IndexOf(string path)
	{
		return _Paths.FindIndex(m => string.Equals(m, path, StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Gets the position in the list of all paths for a position in the list of loaded files.</summary>
	/// <param name="index">Position in the list of loaded files, NULL for the end of the list.</param>
	/// <returns>Returns the position in the list of all paths.</returns>
	private int _PathIndex(int? index)
	{
		if((index is null) || (index.Value >= _Files.Count)) { return _Paths.Count; }

		return _IndexOf(_Files[Math.Max(index.Value, 0)].Path);
	}


	/// <summary>Rebuilds the list of loaded files, saves the list and raises <see cref="FilesChanged"/>.</summary>
	private void _Update()
	{
		_Files = _Paths.Where(m => _Loaded.ContainsKey(m)).Select(m => _Loaded[m]).ToList();
		Store.Save(_Paths.ToArray());

		FilesChanged?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when files have been added, removed or moved.</summary>
	public event EventHandler? FilesChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the store for the list of loaded files.</summary>
	public IConnectionListStore Store
	{
		get;
	}


	/// <summary>Gets the loaded files in their order.</summary>
	public IReadOnlyList<ConnectionFile> Files
	{
		get { return _Files; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads all files from the store.</summary>
	/// <remarks>Files that cannot be read stay in the list of the store, so they reappear when they become available again; they
	///          are reported in the result. Files that have been loaded before are replaced.</remarks>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the paths and exceptions of files that could not be loaded.</returns>
	public async Task<IReadOnlyList<(string Path, Exception Error)>> LoadAsync(CancellationToken cancellationToken = default)
	{
		List<(string Path, Exception Error)> rval = new();
		List<string> paths = new();
		Dictionary<string, ConnectionFile> loaded = new(StringComparer.OrdinalIgnoreCase);

		foreach(string i in Store.Load())
		{
			string path;

			try
			{
				path = Path.GetFullPath(i);
			}
			catch(Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
			{
				rval.Add((i, ex));
				continue;
			}

			if(paths.Any(m => string.Equals(m, path, StringComparison.OrdinalIgnoreCase))) { continue; }
			paths.Add(path);

			try
			{
				loaded.Add(path, await ConnectionFile.LoadAsync(path, cancellationToken).ConfigureAwait(false));
			}
			catch(OperationCanceledException) { throw; }
			catch(Exception ex) { rval.Add((path, ex)); }
		}

		_Paths.Clear();
		_Paths.AddRange(paths);
		_Loaded.Clear();
		foreach(KeyValuePair<string, ConnectionFile> i in loaded) { _Loaded.Add(i.Key, i.Value); }

		_Files = _Paths.Where(m => _Loaded.ContainsKey(m)).Select(m => _Loaded[m]).ToList();
		FilesChanged?.Invoke(this, EventArgs.Empty);

		return rval;
	}


	/// <summary>Adds a file to the list.</summary>
	/// <param name="file">Connection file.</param>
	/// <param name="index">Position in <see cref="Files"/>, NULL for the end of the list.</param>
	/// <exception cref="InvalidOperationException">Thrown when a file with the same path is already in the list.</exception>
	public void Add(ConnectionFile file, int? index = null)
	{
		ArgumentNullException.ThrowIfNull(file);
		if(_Loaded.ContainsKey(file.Path)) { throw new InvalidOperationException("The connection file is already in the list."); }

		int n = _IndexOf(file.Path);
		if(n >= 0) { _Paths.RemoveAt(n); }

		_Paths.Insert(_PathIndex(index), file.Path);
		_Loaded.Add(file.Path, file);
		_Update();
	}


	/// <summary>Removes a file from the list; the file itself is not deleted.</summary>
	/// <param name="file">Connection file.</param>
	/// <returns>Returns TRUE if the file has been removed, FALSE if it is not in the list.</returns>
	public bool Remove(ConnectionFile file)
	{
		ArgumentNullException.ThrowIfNull(file);
		if(!(_Loaded.TryGetValue(file.Path, out ConnectionFile? f) && ReferenceEquals(f, file))) { return false; }

		_Loaded.Remove(file.Path);
		_Paths.RemoveAt(_IndexOf(file.Path));
		_Update();

		return true;
	}


	/// <summary>Moves a file to a position in the list.</summary>
	/// <param name="file">Connection file.</param>
	/// <param name="index">Target index in <see cref="Files"/>, the position of the file after the move; values outside the valid
	///                     range are clamped.</param>
	/// <exception cref="ArgumentException">Thrown when the file is not in the list.</exception>
	public void Move(ConnectionFile file, int index)
	{
		ArgumentNullException.ThrowIfNull(file);

		int from = _Files.IndexOf(file);
		if(from < 0) { throw new ArgumentException("The connection file is not in the list.", nameof(file)); }

		index = Math.Clamp(index, 0, _Files.Count - 1);
		if(index == from) { return; }

		_Paths.RemoveAt(_IndexOf(file.Path));
		_Files.RemoveAt(from);
		_Paths.Insert(_PathIndex(index), file.Path);
		_Update();
	}


	/// <summary>Renames or moves a file of the list; the file is moved on disk and keeps its position in the list.</summary>
	/// <param name="file">Connection file.</param>
	/// <param name="path">New path.</param>
	/// <remarks>A path that differs only in case renames the file. A path of a file that could not be loaded is removed from the
	///          list.</remarks>
	/// <exception cref="ArgumentException">Thrown when the file is not in the list.</exception>
	/// <exception cref="InvalidOperationException">Thrown when another file with the new path is in the list.</exception>
	/// <exception cref="IOException">Thrown when the file cannot be moved, for example because a file with the new path
	///                                exists.</exception>
	public void MoveFile(ConnectionFile file, string path)
	{
		ArgumentNullException.ThrowIfNull(file);
		ArgumentException.ThrowIfNullOrEmpty(path);
		if(!(_Loaded.TryGetValue(file.Path, out ConnectionFile? f) && ReferenceEquals(f, file)))
		{
			throw new ArgumentException("The connection file is not in the list.", nameof(file));
		}

		string full = Path.GetFullPath(path);
		string old = file.Path;
		if(string.Equals(full, old, StringComparison.Ordinal)) { return; }
		if((!string.Equals(full, old, StringComparison.OrdinalIgnoreCase)) && _Loaded.ContainsKey(full))
		{
			throw new InvalidOperationException("The connection file is already in the list.");
		}

		file._Move(full);

		int n = _IndexOf(old);
		for(int i = _Paths.Count - 1; i >= 0; i--)
		{
			if((i != n) && string.Equals(_Paths[i], full, StringComparison.OrdinalIgnoreCase)) { _Paths.RemoveAt(i); }
		}

		_Loaded.Remove(old);
		_Loaded.Add(full, file);
		_Paths[_IndexOf(old)] = full;
		_Update();
	}


	/// <summary>Finds a provider by its path.</summary>
	/// <remarks>The path starts with the file name followed by folder names and the provider name, separated by slashes; for a
	///          single connection the file name alone is sufficient. Locked files are not searched.</remarks>
	/// <param name="path">Path; comparison ignores case.</param>
	/// <returns>Returns the provider, NULL if it does not exist.</returns>
	public IDbProvider? Find(string path)
	{
		ArgumentNullException.ThrowIfNull(path);

		string[] parts = path.Split('/', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if(parts.Length == 0) { return null; }

		foreach(ConnectionFile i in _Files)
		{
			if(i.IsLocked || !string.Equals(i.Name, parts[0], StringComparison.OrdinalIgnoreCase)) { continue; }

			IDbProvider? rval = ((parts.Length == 1) ? (i.IsSingleConnection ? (IDbProvider) i.Root.Items[0] : null) : i.Root.Find(parts[1]));
			if(rval is not null) { return rval; }
		}

		return null;
	}
}
