namespace Robbiblubber.Data.Databases.History;

using Microsoft.Data.Sqlite;

using Robbiblubber.Spellbook;



/// <summary>This class stores the statement histories and the favorites of all connections of a user in a local SQLite database.</summary>
/// <remarks><para>The client and the shell use the same database, so both see the same history. Histories are identified by
///          <see cref="IDbProvider.Id"/>, so they stay with a connection when it is renamed or its file is moved.</para>
///          <para><see cref="OpenAsync(IDbProvider, ConnectionFile?, CancellationToken)"/> applies <see cref="IDbProvider.HistoryMode"/>:
///          no history for <see cref="DbHistoryMode.NONE"/>, an unencrypted history for <see cref="DbHistoryMode.PLAIN"/>, and
///          for <see cref="DbHistoryMode.ENCRYPTED"/> a history encrypted with the key from
///          <see cref="ConnectionFile.DeriveKey"/> (purpose <c>history</c>), or none if the file is not encrypted or locked.</para>
///          <para><see cref="OpenFavorites"/> gets the favorites of a connection; they are kept for every connection, encrypted
///          with the key from <see cref="ConnectionFile.DeriveKey"/> (purpose <c>favorites</c>) if the connection file is
///          encrypted, and not available while it is locked.</para>
///          <para>The database is created on first use. It runs in WAL mode, so the client and the shell can write at the same
///          time; every operation uses its own short-lived connection.</para></remarks>
/// <example><code>
/// SqlHistoryStore store = new();
/// SqlHistory? history = await store.OpenAsync(provider, file);
///
/// history?.Attach(interpreter);
/// </code></example>
public sealed class SqlHistoryStore
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default file name.</summary>
	public const string DEFAULT_FILE_NAME = "history.sqlite";

	/// <summary>Key purpose for <see cref="ConnectionFile.DeriveKey"/>.</summary>
	public const string KEY_PURPOSE = "history";

	/// <summary>Key purpose of the favorites for <see cref="ConnectionFile.DeriveKey"/>.</summary>
	public const string FAVORITES_KEY_PURPOSE = "favorites";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Schema version.</summary>
	private const int _VERSION = 2;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the initialization.</summary>
	private readonly SemaphoreSlim _InitLock = new(1, 1);

	/// <summary>Connection string.</summary>
	private readonly string _ConnectionString;

	/// <summary>Determines if the database has been initialized.</summary>
	private volatile bool _Initialized = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="path">Path of the database file, NULL for <c>robbiblubber.org/rqoon/history.sqlite</c> in the local
	///                    application data directory of the user.</param>
	public SqlHistoryStore(string? path = null)
	{
		Path = System.IO.Path.GetFullPath(string.IsNullOrWhiteSpace(path) ? System.IO.Path.Combine(PathOp.SystemUserConfigurationPath, "robbiblubber.org", "rqoon", DEFAULT_FILE_NAME) : path);

		_ConnectionString = new SqliteConnectionStringBuilder()
		{
			DataSource = Path,
			Mode = SqliteOpenMode.ReadWriteCreate,
			Pooling = false,
			DefaultTimeout = 30
		}.ConnectionString;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a connection to the database and creates the database if necessary.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the open connection.</returns>
	internal async Task<SqliteConnection> _OpenConnectionAsync(CancellationToken cancellationToken)
	{
		SqliteConnection rval = new(_ConnectionString);

		try
		{
			if(!_Initialized)
			{
				await _InitLock.WaitAsync(cancellationToken).ConfigureAwait(false);
				try
				{
					if(!_Initialized)
					{
						string? dir = System.IO.Path.GetDirectoryName(Path);
						if(!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); }

						await rval.OpenAsync(cancellationToken).ConfigureAwait(false);
						await using SqliteCommand cmd = rval.CreateCommand();
						cmd.CommandText = "PRAGMA journal_mode = WAL; " +
										  "CREATE TABLE IF NOT EXISTS history (id INTEGER PRIMARY KEY, connection TEXT NOT NULL, time INTEGER NOT NULL, " +
										  "elapsed INTEGER NOT NULL, row_count INTEGER, encrypted INTEGER NOT NULL, text BLOB NOT NULL, error BLOB); " +
										  "CREATE INDEX IF NOT EXISTS ix_history_connection ON history (connection, id); " +
										  "CREATE TABLE IF NOT EXISTS favorites (id INTEGER PRIMARY KEY, connection TEXT NOT NULL, time INTEGER NOT NULL, " +
										  "encrypted INTEGER NOT NULL, name BLOB, text BLOB NOT NULL); " +
										  "CREATE INDEX IF NOT EXISTS ix_favorites_connection ON favorites (connection, id); " +
										  "PRAGMA user_version = " + _VERSION.ToString() + ";";
						await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

						_Initialized = true;
					}
				}
				finally { _InitLock.Release(); }
			}

			if(rval.State != System.Data.ConnectionState.Open) { await rval.OpenAsync(cancellationToken).ConfigureAwait(false); }
			return rval;
		}
		catch(Exception)
		{
			await rval.DisposeAsync().ConfigureAwait(false);
			throw;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of the database file.</summary>
	public string Path
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the history of a connection according to its history mode, without accessing the database.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="file">Connection file of the provider, NULL if the provider is not part of a file.</param>
	/// <returns>Returns the history, NULL if no history is kept for the connection.</returns>
	/// <remarks>The database is created when the history is used first.</remarks>
	public SqlHistory? Open(IDbProvider provider, ConnectionFile? file)
	{
		ArgumentNullException.ThrowIfNull(provider);

		switch(provider.HistoryMode)
		{
			case DbHistoryMode.PLAIN:
				return new SqlHistory(this, provider.Id, null);
			case DbHistoryMode.ENCRYPTED:
				if((file is null) || (!file.IsEncrypted) || file.IsLocked) { return null; }
				return new SqlHistory(this, provider.Id, file.DeriveKey(KEY_PURPOSE));
		}
		return null;
	}


	/// <summary>Gets the favorites of a connection, without accessing the database.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="file">Connection file of the provider, NULL if the provider is not part of a file.</param>
	/// <returns>Returns the favorites; NULL while the connection file is encrypted and locked.</returns>
	/// <remarks>The favorites are encrypted if the connection file is encrypted. The database is created when the favorites are
	///          used first.</remarks>
	public SqlFavorites? OpenFavorites(IDbProvider provider, ConnectionFile? file)
	{
		ArgumentNullException.ThrowIfNull(provider);

		if((file is null) || (!file.IsEncrypted)) { return new SqlFavorites(this, provider.Id, null); }
		if(file.IsLocked) { return null; }

		return new SqlFavorites(this, provider.Id, file.DeriveKey(FAVORITES_KEY_PURPOSE));
	}


	/// <summary>Opens the favorites of a connection.</summary>
	/// <param name="connectionId">Identifier of the connection.</param>
	/// <param name="key">Key to encrypt the favorites with, NULL for unencrypted favorites.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the favorites.</returns>
	public async Task<SqlFavorites> OpenFavoritesAsync(string connectionId, byte[]? key = null, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrEmpty(connectionId);

		await using SqliteConnection cn = await _OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
		return new SqlFavorites(this, connectionId, key);
	}


	/// <summary>Opens the history of a connection according to its history mode.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="file">Connection file of the provider, NULL if the provider is not part of a file.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the history, NULL if no history is kept for the connection.</returns>
	/// <remarks>Unlike <see cref="Open"/>, the database is created first.</remarks>
	public async Task<SqlHistory?> OpenAsync(IDbProvider provider, ConnectionFile? file, CancellationToken cancellationToken = default)
	{
		SqlHistory? rval = Open(provider, file);
		if(rval is not null) { await (await _OpenConnectionAsync(cancellationToken).ConfigureAwait(false)).DisposeAsync().ConfigureAwait(false); }
		return rval;
	}


	/// <summary>Opens the history of a connection.</summary>
	/// <param name="connectionId">Identifier of the connection.</param>
	/// <param name="key">Key to encrypt the entries with, NULL for unencrypted entries.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the history.</returns>
	public async Task<SqlHistory> OpenAsync(string connectionId, byte[]? key = null, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrEmpty(connectionId);

		await using SqliteConnection cn = await _OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
		return new SqlHistory(this, connectionId, key);
	}


	/// <summary>Deletes the history and the favorites of a connection, for example when the connection is deleted.</summary>
	/// <param name="connectionId">Identifier of the connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the history and the favorites have been deleted.</returns>
	public async Task DeleteAsync(string connectionId, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrEmpty(connectionId);

		await using SqliteConnection cn = await _OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
		await using SqliteCommand cmd = cn.CreateCommand();

		cmd.CommandText = "DELETE FROM history WHERE connection = @c; DELETE FROM favorites WHERE connection = @c";
		cmd.Parameters.AddWithValue("@c", connectionId);
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Path;
	}
}
