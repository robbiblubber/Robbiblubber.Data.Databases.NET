namespace Robbiblubber.Data.Databases;



/// <summary>This class represents a folder in a connection file.</summary>
/// <remarks><para>Folders contain providers and further folders in a user-defined order. The root folder of a file is
///          <see cref="ConnectionFile.Root"/>; it has no parent and its name is the name of the file.</para>
///          <para>Providers in a folder derive from <see cref="DbProviderBase"/>. Changes to the items mark the file as
///          modified.</para></remarks>
public sealed class ConnectionFolder: IConnectionItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Items.</summary>
	private readonly List<IConnectionItem> _Items = [];

	/// <summary>Connection file, only set for the root folder.</summary>
	private readonly ConnectionFile? _File;

	/// <summary>Name.</summary>
	private string _Name;

	/// <summary>Parent folder.</summary>
	private ConnectionFolder? _Parent;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="file">Connection file, NULL for folders other than the root folder.</param>
	/// <param name="parent">Parent folder, NULL for the root folder.</param>
	/// <param name="name">Name.</param>
	internal ConnectionFolder(ConnectionFile? file, ConnectionFolder? parent, string name)
	{
		_File = file;
		_Parent = parent;
		_Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the parent of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="parent">Parent folder.</param>
	private static void _SetParent(IConnectionItem item, ConnectionFolder? parent)
	{
		if(item is ConnectionFolder f)
		{
			f._Parent = parent;
		}
		else if(item is DbProviderBase p) { p._Parent = parent; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Raises <see cref="ItemsChanged"/> and marks the file as modified.</summary>
	private void _Changed()
	{
		ItemsChanged?.Invoke(this, EventArgs.Empty);
		File._SetModified();
	}


	/// <summary>Gets if a folder is this folder or one of its ancestors.</summary>
	/// <param name="folder">Folder.</param>
	/// <returns>Returns TRUE if the folder is this folder or an ancestor, otherwise returns FALSE.</returns>
	private bool _IsSelfOrAncestor(ConnectionFolder folder)
	{
		for(ConnectionFolder? i = this; i is not null; i = i._Parent)
		{
			if(i == folder) { return true; }
		}
		return false;
	}


	/// <summary>Sets the name without raising events; used for the root folder when its file has been renamed.</summary>
	/// <param name="name">Name.</param>
	internal void _SetName(string name)
	{
		_Name = name;
	}


	/// <summary>Adds a folder without raising events.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the new folder.</returns>
	internal ConnectionFolder _AddFolder(string name)
	{
		ConnectionFolder rval = new(null, this, name);

		_Items.Add(rval);
		return rval;
	}


	/// <summary>Adds a provider without raising events.</summary>
	/// <param name="provider">Provider.</param>
	/// <exception cref="ArgumentException">Thrown when the provider does not derive from <see cref="DbProviderBase"/>.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the provider is already part of a connection file.</exception>
	internal void _Add(IDbProvider provider)
	{
		if(provider is not DbProviderBase p) { throw new ArgumentException("Providers have to derive from DbProviderBase.", nameof(provider)); }
		if(p._Parent is not null) { throw new InvalidOperationException("The provider is already part of a connection file."); }

		_Items.Add(p);
		p._Parent = this;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the items of this folder have changed (added, removed, moved or renamed).</summary>
	public event EventHandler? ItemsChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the connection file.</summary>
	/// <exception cref="InvalidOperationException">Thrown when the folder has been removed from its file.</exception>
	public ConnectionFile File
	{
		get { return (_File ?? _Parent?.File ?? throw new InvalidOperationException("The folder is not part of a connection file.")); }
	}


	/// <summary>Gets or sets the name of the folder.</summary>
	/// <exception cref="InvalidOperationException">Thrown when the root folder is renamed.</exception>
	public string Name
	{
		get { return _Name; }
		set
		{
			ArgumentNullException.ThrowIfNull(value);
			if(_File is not null) { throw new InvalidOperationException("The root folder cannot be renamed."); }
			if(value == _Name) { return; }

			_Name = value;
			_Parent?._Changed();
		}
	}


	/// <summary>Gets the items of this folder in their order.</summary>
	public IReadOnlyList<IConnectionItem> Items
	{
		get { return _Items.AsReadOnly(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a new folder at the end of this folder.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the new folder.</returns>
	public ConnectionFolder AddFolder(string name)
	{
		ArgumentNullException.ThrowIfNull(name);

		ConnectionFolder rval = _AddFolder(name);
		_Changed();
		return rval;
	}


	/// <summary>Adds a provider at the end of this folder.</summary>
	/// <param name="provider">Provider; it must derive from <see cref="DbProviderBase"/> and must not be part of a connection
	///                        file.</param>
	/// <exception cref="ArgumentException">Thrown when the provider does not derive from <see cref="DbProviderBase"/>.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the provider is already part of a connection file.</exception>
	public void Add(IDbProvider provider)
	{
		ArgumentNullException.ThrowIfNull(provider);

		_Add(provider);
		_Changed();
	}


	/// <summary>Removes an item from this folder.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE if the item has been removed, FALSE if it is not an item of this folder.</returns>
	public bool Remove(IConnectionItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		if(!_Items.Remove(item)) { return false; }

		_SetParent(item, null);
		_Changed();
		return true;
	}


	/// <summary>Moves an item to a position in this folder.</summary>
	/// <remarks>The item can come from another folder of the same file or of another file.</remarks>
	/// <param name="item">Item.</param>
	/// <param name="index">Target index, the position of the item after the move; values outside the valid range are clamped.</param>
	/// <exception cref="InvalidOperationException">Thrown when a folder is moved into itself or one of its subfolders, or the item
	///                                             is a root folder.</exception>
	public void Move(IConnectionItem item, int index)
	{
		ArgumentNullException.ThrowIfNull(item);

		if(item is ConnectionFolder f)
		{
			if(f._File is not null) { throw new InvalidOperationException("A root folder cannot be moved."); }
			if(_IsSelfOrAncestor(f)) { throw new InvalidOperationException("A folder cannot be moved into itself."); }
		}

		ConnectionFolder? old = item.Parent;
		if(old is not null)
		{
			old._Items.Remove(item);
			if(old != this) { old._Changed(); }
		}
		else if(item is not (ConnectionFolder or DbProviderBase)) { throw new ArgumentException("Providers have to derive from DbProviderBase.", nameof(item)); }

		_Items.Insert(Math.Clamp(index, 0, _Items.Count), item);
		_SetParent(item, this);
		_Changed();
	}


	/// <summary>Finds a provider by its path relative to this folder.</summary>
	/// <param name="path">Path, folder names and the provider name separated by slashes; comparison ignores case.</param>
	/// <returns>Returns the provider, NULL if it does not exist.</returns>
	public IDbProvider? Find(string path)
	{
		ArgumentNullException.ThrowIfNull(path);

		string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		ConnectionFolder folder = this;

		if(parts.Length == 0) { return null; }

		for(int i = 0; i < parts.Length - 1; i++)
		{
			ConnectionFolder? next = folder._Items.OfType<ConnectionFolder>().FirstOrDefault(m => string.Equals(m.Name, parts[i], StringComparison.OrdinalIgnoreCase));

			if(next is null) { return null; }
			folder = next;
		}
		return folder._Items.OfType<IDbProvider>().FirstOrDefault(m => string.Equals(m.Name, parts[^1], StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Gets all providers of this folder and its subfolders, depth first in their order.</summary>
	/// <returns>Returns the providers.</returns>
	public IEnumerable<IDbProvider> GetProviders()
	{
		foreach(IConnectionItem i in _Items.ToArray())
		{
			if(i is ConnectionFolder f)
			{
				foreach(IDbProvider j in f.GetProviders()) { yield return j; }
			}
			else if(i is IDbProvider p) { yield return p; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IConnectionItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public ConnectionFolder? Parent
	{
		get { return _Parent; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Name;
	}
}
