namespace Robbiblubber.Data.Databases;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

using Robbiblubber.Spellbook;



/// <summary>This class represents a connection file.</summary>
/// <remarks><para>A connection file contains one or more providers, optionally organized in folders. A file with exactly one provider
///          and no folders is a single connection and is shown as such by the client.</para>
///          <para>A file can be encrypted with a secret. A master key is derived from the secret with Argon2, the contents are
///          encrypted with AES-GCM. Keys for other purposes, such as the history, are derived from the master key with HKDF. An
///          encrypted file is locked after loading and has to be unlocked with <see cref="UnlockAsync"/> before its contents are
///          available.</para>
///          <para>For new providers, the client sets <see cref="IDbProvider.SaveSecrets"/> to TRUE in encrypted files and to FALSE
///          in unencrypted files, and <see cref="IDbProvider.HistoryMode"/> to <see cref="DbHistoryMode.ENCRYPTED"/> in encrypted
///          files and to <see cref="DbHistoryMode.PLAIN"/> in unencrypted files.</para>
///          <para><see cref="IsModified"/> covers the structure of the file (folders, order, adding and removing providers). After
///          changing the settings of a provider, the client saves the file.</para></remarks>
public sealed class ConnectionFile
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default file extension of connection files.</summary>
	public const string FILE_EXTENSION = ".rqoon";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>File format version.</summary>
	private const int _VERSION = 1;

	/// <summary>Salt size in bytes.</summary>
	private const int _SALT_SIZE = 16;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Salt, NULL for an unencrypted file.</summary>
	private byte[]? _Salt = null;

	/// <summary>Master key, NULL for an unencrypted or locked file.</summary>
	private byte[]? _Key = null;

	/// <summary>Encrypted contents, NULL for an unencrypted file or a file that has not been saved yet.</summary>
	private string? _Data = null;

	/// <summary>Root folder, NULL for a locked file.</summary>
	private ConnectionFolder? _Root = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="path">File path.</param>
	private ConnectionFile(string path)
	{
		Path = System.IO.Path.GetFullPath(path);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Derives the master key from a secret.</summary>
	/// <param name="secret">Secret.</param>
	/// <param name="salt">Salt.</param>
	/// <returns>Returns the key.</returns>
	private static byte[] _DeriveMasterKey(string secret, byte[] salt)
	{
		return Argon2.DEFAULT.DeriveKey(Encoding.UTF8.GetBytes(secret), salt);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the items of a folder.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="items">Element that contains the items.</param>
	private void _ReadFolder(ConnectionFolder folder, DdnElement items)
	{
		foreach(DdnElement i in items.Sections)
		{
			DdnElement f = i["folder"];
			DdnElement c = i["connection"];

			if(f.Exists)
			{
				_ReadFolder(folder._AddFolder(f["name"].Value ?? string.Empty), f["items"]);
			}
			else if(c.Exists) { folder._Add(DbProviders.Load(c)); }
		}
	}


	/// <summary>Writes the items of a folder.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="items">Element to write the items to.</param>
	private void _WriteFolder(ConnectionFolder folder, DdnElement items)
	{
		int n = 0;

		foreach(IConnectionItem i in folder.Items)
		{
			DdnElement e = items.Element((n++).ToString(CultureInfo.InvariantCulture));

			if(i is ConnectionFolder f)
			{
				e.Element("folder").Set("name", f.Name);
				_WriteFolder(f, e.Element("folder").Element("items"));
			}
			else if(i is IDbProvider p) { p.Save(e.Element("connection")); }
		}
	}


	/// <summary>Reads the contents.</summary>
	/// <param name="content">Element that contains the contents.</param>
	private void _ReadContent(DdnElement content)
	{
		ConnectionFolder root = new(this, null, Name);

		_ReadFolder(root, content["items"]);
		_Root = root;
	}


	/// <summary>Raises <see cref="Changed"/>.</summary>
	private void _OnChanged()
	{
		Changed?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Marks the file as modified.</summary>
	internal void _SetModified()
	{
		IsModified = true;
		_OnChanged();
	}


	/// <summary>Moves the file to a new path.</summary>
	/// <param name="path">Full path.</param>
	/// <remarks>The file on disk is moved if it exists; the contents are not changed, so a locked file can be moved as well.</remarks>
	/// <exception cref="IOException">Thrown when the file cannot be moved, for example because the target exists.</exception>
	internal void _Move(string path)
	{
		if(File.Exists(Path)) { File.Move(Path, path, false); }

		Path = path;
		_Root?._SetName(Name);
		_OnChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the file has been modified, saved, locked or unlocked.</summary>
	public event EventHandler? Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the full path of the file.</summary>
	/// <remarks>The path changes when the file is renamed with <see cref="ConnectionManager.MoveFile"/>.</remarks>
	public string Path
	{
		get; private set;
	}


	/// <summary>Gets the name of the file, without directory and extension.</summary>
	public string Name
	{
		get { return System.IO.Path.GetFileNameWithoutExtension(Path); }
	}


	/// <summary>Gets if the file is encrypted.</summary>
	public bool IsEncrypted
	{
		get { return (_Salt is not null); }
	}


	/// <summary>Gets if the file is locked.</summary>
	public bool IsLocked
	{
		get { return (_Root is null); }
	}


	/// <summary>Gets if the file has unsaved structural changes.</summary>
	public bool IsModified
	{
		get; private set;
	}


	/// <summary>Gets the root folder.</summary>
	/// <exception cref="InvalidOperationException">Thrown when the file is locked.</exception>
	public ConnectionFolder Root
	{
		get { return (_Root ?? throw new InvalidOperationException("The connection file is locked.")); }
	}


	/// <summary>Gets if the file contains exactly one provider and no folders.</summary>
	/// <remarks>FALSE for a locked file.</remarks>
	public bool IsSingleConnection
	{
		get { return ((_Root is not null) && (_Root.Items.Count == 1) && (_Root.Items[0] is IDbProvider)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new, empty connection file.</summary>
	/// <remarks>The file is written with the first call of <see cref="SaveAsync"/>.</remarks>
	/// <param name="path">File path.</param>
	/// <returns>Returns the connection file.</returns>
	public static ConnectionFile Create(string path)
	{
		ArgumentException.ThrowIfNullOrEmpty(path);

		ConnectionFile rval = new(path);
		rval._Root = new(rval, null, rval.Name);
		rval.IsModified = true;

		return rval;
	}


	/// <summary>Loads a connection file.</summary>
	/// <remarks>An encrypted file is returned locked.</remarks>
	/// <param name="path">File path.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the connection file.</returns>
	/// <exception cref="InvalidDataException">Thrown when the file is not a valid connection file.</exception>
	public static async Task<ConnectionFile> LoadAsync(string path, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrEmpty(path);

		ConnectionFile rval = new(path);
		DdnElement doc = Ddn.Create(await File.ReadAllTextAsync(rval.Path, cancellationToken).ConfigureAwait(false));

		if(doc["encrypted"].Get<bool>())
		{
			try
			{
				rval._Salt = Convert.FromBase64String(doc["salt"].Value ?? string.Empty);
				rval._Data = (doc["data"].Value ?? string.Empty);
			}
			catch(FormatException ex) { throw new InvalidDataException("The connection file is damaged.", ex); }
		}
		else { rval._ReadContent(doc["content"]); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Unlocks an encrypted file.</summary>
	/// <remarks>Deriving the key takes some time; it runs on the thread pool. A file that is not locked is not changed.</remarks>
	/// <param name="secret">Secret.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the file has been unlocked, FALSE if the secret is wrong.</returns>
	public async Task<bool> UnlockAsync(string secret, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(secret);

		if(!IsLocked) { return true; }

		byte[] salt = _Salt!;
		byte[] key = await Task.Run(() => _DeriveMasterKey(secret, salt), cancellationToken).ConfigureAwait(false);
		byte[] plain;

		try
		{
			plain = AESGCM.Decrypt(Convert.FromBase64String(_Data ?? string.Empty), key);
		}
		catch(CryptographicException) { return false; }
		catch(FormatException) { return false; }

		_Key = key;
		_ReadContent(Ddn.Create(Encoding.UTF8.GetString(plain)));
		_OnChanged();

		return true;
	}


	/// <summary>Locks an encrypted file and discards its decrypted contents.</summary>
	/// <remarks>An unencrypted file or a file that has not been saved yet is not changed.</remarks>
	/// <exception cref="InvalidOperationException">Thrown when the file has unsaved changes.</exception>
	public void Lock()
	{
		if((!IsEncrypted) || IsLocked || (_Data is null)) { return; }
		if(IsModified) { throw new InvalidOperationException("The connection file has unsaved changes."); }

		_Root = null;
		if(_Key is not null) { CryptographicOperations.ZeroMemory(_Key); }
		_Key = null;

		_OnChanged();
	}


	/// <summary>Encrypts the file with a new secret, or removes the encryption.</summary>
	/// <remarks>The change is written with the next call of <see cref="SaveAsync"/>.</remarks>
	/// <param name="secret">New secret, NULL to remove the encryption.</param>
	/// <exception cref="InvalidOperationException">Thrown when the file is locked.</exception>
	public void SetSecret(string? secret)
	{
		if(IsLocked) { throw new InvalidOperationException("The connection file is locked."); }

		if(secret is null)
		{
			_Salt = null;
			_Key = null;
		}
		else
		{
			_Salt = RandomNumberGenerator.GetBytes(_SALT_SIZE);
			_Key = _DeriveMasterKey(secret, _Salt);
		}
		_Data = null;
		_SetModified();
	}


	/// <summary>Derives a key from the secret of the file for a purpose, for example to encrypt the history of its connections.</summary>
	/// <remarks>The key is derived with HKDF from the master key; different purposes get unrelated keys.</remarks>
	/// <param name="purpose">Purpose, for example <c>history</c>.</param>
	/// <returns>Returns a 256-bit key.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the file is not encrypted or locked.</exception>
	public byte[] DeriveKey(string purpose)
	{
		ArgumentException.ThrowIfNullOrEmpty(purpose);
		if(_Key is null) { throw new InvalidOperationException("The connection file is not encrypted or locked."); }

		return HKDF.DeriveKey(HashAlgorithmName.SHA256, _Key, 32, _Salt, Encoding.UTF8.GetBytes(purpose));
	}


	/// <summary>Saves the file.</summary>
	/// <remarks>The file is written to a temporary file first and then replaces the old file.</remarks>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the file has been written.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the file is locked.</exception>
	public async Task SaveAsync(CancellationToken cancellationToken = default)
	{
		if(IsLocked) { throw new InvalidOperationException("The connection file is locked."); }

		DdnElement doc = Ddn.Create();
		doc.Set("version", _VERSION);

		if(_Key is not null)
		{
			DdnElement content = Ddn.Create();

			_WriteFolder(Root, content.Element("items"));
			_Data = Convert.ToBase64String(AESGCM.Encrypt(Encoding.UTF8.GetBytes(content.ToString()), _Key));

			doc.Set("encrypted", true);
			doc.Set("salt", Convert.ToBase64String(_Salt!));
			doc.Set("data", _Data);
		}
		else { _WriteFolder(Root, doc.Element("content").Element("items")); }

		string tmp = Path + ".tmp";
		string? dir = System.IO.Path.GetDirectoryName(Path);

		if(!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); }
		try
		{
			await File.WriteAllTextAsync(tmp, doc.ToString(), Encoding.UTF8, cancellationToken).ConfigureAwait(false);
			File.Move(tmp, Path, true);
		}
		catch(Exception)
		{
			try { File.Delete(tmp); }
			catch(Exception) {}                                                 // the error of saving is the one that counts
			throw;
		}

		IsModified = false;
		_OnChanged();
	}


	/// <summary>Gets all providers of the file, depth first in their order.</summary>
	/// <returns>Returns the providers.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the file is locked.</exception>
	public IEnumerable<IDbProvider> GetProviders()
	{
		return Root.GetProviders();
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
