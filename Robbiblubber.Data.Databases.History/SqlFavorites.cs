namespace Robbiblubber.Data.Databases.History;

using System.Data.Common;
using System.Security.Cryptography;

using Microsoft.Data.Sqlite;



/// <summary>This class represents the favorite statements of one connection.</summary>
/// <remarks><para>A favorite is a statement, or a script, with an optional name. Adding a statement that is already a favorite
///          does not add it again; a name given then renames the existing favorite.</para>
///          <para>Favorites are kept in the same database as the history. In encrypted favorites, names and statement texts
///          are encrypted with AES-GCM; listing decrypts the favorites and filters and sorts them in memory, favorites that cannot
///          be decrypted with the key are skipped. Unencrypted favorites are shown in both kinds.</para></remarks>
public sealed class SqlFavorites: IAsyncDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Key, NULL for unencrypted favorites.</summary>
	private readonly byte[]? _Key;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="store">Store.</param>
	/// <param name="connectionId">Identifier of the connection.</param>
	/// <param name="key">Key, NULL for unencrypted favorites.</param>
	internal SqlFavorites(SqlHistoryStore store, string connectionId, byte[]? key)
	{
		Store = store;
		ConnectionId = connectionId;
		_Key = (byte[]?) key?.Clone();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Raises the <see cref="Changed"/> event.</summary>
	private void _OnChanged()
	{
		try
		{
			Changed?.Invoke(this, EventArgs.Empty);
		}
		catch(Exception) {}
	}


	/// <summary>Reads all favorites of the connection that can be decoded.</summary>
	/// <param name="cn">Open connection.</param>
	/// <param name="tx">Transaction, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the favorites in the order they have been added.</returns>
	private async Task<List<SqlFavorite>> _ReadAsync(SqliteConnection cn, SqliteTransaction? tx, CancellationToken cancellationToken)
	{
		List<SqlFavorite> rval = new();

		await using SqliteCommand cmd = cn.CreateCommand();
		cmd.Transaction = tx;
		cmd.CommandText = "SELECT id, time, encrypted, name, text FROM favorites WHERE connection = @c ORDER BY id";
		cmd.Parameters.AddWithValue("@c", ConnectionId);

		await using SqliteDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			bool encrypted = (re.GetInt64(2) != 0);

			if(!_SqlCipher._TryDecode(re.GetValue(4), encrypted, _Key, out string? text) || (text is null)) { continue; }
			if(!_SqlCipher._TryDecode(re.GetValue(3), encrypted, _Key, out string? name)) { continue; }

			rval.Add(new SqlFavorite(re.GetInt64(0), name, text, DateTimeOffset.FromUnixTimeMilliseconds(re.GetInt64(1)).ToLocalTime()));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when favorites have been added, changed or deleted through this instance.</summary>
	/// <remarks>The event is raised on the thread that has written the favorites. Changes made by other instances do not raise
	///          it.</remarks>
	public event EventHandler? Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the store.</summary>
	public SqlHistoryStore Store
	{
		get;
	}


	/// <summary>Gets the identifier of the connection.</summary>
	public string ConnectionId
	{
		get;
	}


	/// <summary>Gets if the favorites are encrypted.</summary>
	public bool IsEncrypted
	{
		get { return (_Key is not null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a favorite.</summary>
	/// <param name="text">Statement text.</param>
	/// <param name="name">Name, NULL or empty for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the favorite. If the statement is already a favorite, the existing favorite is returned; it is renamed
	///          if a name is given.</returns>
	/// <exception cref="ArgumentException">Thrown when the text is empty.</exception>
	public async Task<SqlFavorite> AddAsync(string text, string? name = null, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(text);
		text = text.Trim();
		name = (string.IsNullOrWhiteSpace(name) ? null : name.Trim());

		await using SqliteConnection cn = await Store._OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
		await using DbTransaction tx = await cn.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

		SqlFavorite? existing = (await _ReadAsync(cn, (SqliteTransaction) tx, cancellationToken).ConfigureAwait(false)).FirstOrDefault(m => m.Text == text);
		SqlFavorite rval;

		await using(SqliteCommand cmd = cn.CreateCommand())
		{
			cmd.Transaction = (SqliteTransaction) tx;
			if(existing is null)
			{
				DateTimeOffset now = DateTimeOffset.Now;
				cmd.CommandText = "INSERT INTO favorites (connection, time, encrypted, name, text) VALUES (@c, @t, @x, @n, @s); SELECT last_insert_rowid();";
				cmd.Parameters.AddWithValue("@c", ConnectionId);
				cmd.Parameters.AddWithValue("@t", now.ToUnixTimeMilliseconds());
				cmd.Parameters.AddWithValue("@x", (IsEncrypted ? 1 : 0));
				cmd.Parameters.AddWithValue("@n", (_SqlCipher._Encode(name, _Key) ?? DBNull.Value));
				cmd.Parameters.AddWithValue("@s", _SqlCipher._Encode(text, _Key)!);

				long id = Convert.ToInt64(await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false));
				rval = new SqlFavorite(id, name, text, DateTimeOffset.FromUnixTimeMilliseconds(now.ToUnixTimeMilliseconds()).ToLocalTime());
			}
			else if((name is not null) && (name != existing.Name))
			{
				cmd.CommandText = "UPDATE favorites SET encrypted = @x, name = @n, text = @s WHERE id = @i";
				cmd.Parameters.AddWithValue("@x", (IsEncrypted ? 1 : 0));
				cmd.Parameters.AddWithValue("@n", _SqlCipher._Encode(name, _Key)!);
				cmd.Parameters.AddWithValue("@s", _SqlCipher._Encode(text, _Key)!);
				cmd.Parameters.AddWithValue("@i", existing.Id);

				await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
				rval = new SqlFavorite(existing.Id, name, text, existing.Time);
			}
			else { rval = existing; }
		}

		await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
		if(rval != existing) { _OnChanged(); }
		return rval;
	}


	/// <summary>Changes the name and the statement of a favorite.</summary>
	/// <param name="id">Identifier of the favorite (<see cref="SqlFavorite.Id"/>).</param>
	/// <param name="text">New statement text.</param>
	/// <param name="name">New name, NULL or empty to remove the name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the changed favorite, NULL if it does not exist.</returns>
	/// <exception cref="ArgumentException">Thrown when the text is empty.</exception>
	/// <exception cref="InvalidOperationException">Thrown when another favorite has the same statement.</exception>
	/// <remarks>The favorite is stored again with the key of this instance, so an unencrypted favorite changed in encrypted
	///          favorites becomes encrypted. It keeps the time it has been added.</remarks>
	public async Task<SqlFavorite?> UpdateAsync(long id, string text, string? name, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(text);
		text = text.Trim();
		name = (string.IsNullOrWhiteSpace(name) ? null : name.Trim());

		await using SqliteConnection cn = await Store._OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
		await using DbTransaction tx = await cn.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

		List<SqlFavorite> all = await _ReadAsync(cn, (SqliteTransaction) tx, cancellationToken).ConfigureAwait(false);
		SqlFavorite? existing = all.FirstOrDefault(m => m.Id == id);
		if(existing is null) { return null; }
		if(all.Any(m => (m.Id != id) && (m.Text == text))) { throw new InvalidOperationException("The statement is already a favorite."); }

		await using(SqliteCommand cmd = cn.CreateCommand())
		{
			cmd.Transaction = (SqliteTransaction) tx;
			cmd.CommandText = "UPDATE favorites SET encrypted = @x, name = @n, text = @s WHERE id = @i AND connection = @c";
			cmd.Parameters.AddWithValue("@x", (IsEncrypted ? 1 : 0));
			cmd.Parameters.AddWithValue("@n", (_SqlCipher._Encode(name, _Key) ?? DBNull.Value));
			cmd.Parameters.AddWithValue("@s", _SqlCipher._Encode(text, _Key)!);
			cmd.Parameters.AddWithValue("@i", id);
			cmd.Parameters.AddWithValue("@c", ConnectionId);

			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}

		await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
		_OnChanged();
		return new SqlFavorite(id, name, text, existing.Time);
	}


	/// <summary>Lists the favorites.</summary>
	/// <param name="filter">Text the names or statements contain, case-insensitively; NULL for all favorites.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the favorites, sorted by <see cref="SqlFavorite.DisplayName"/>.</returns>
	public async Task<IReadOnlyList<SqlFavorite>> ListAsync(string? filter = null, CancellationToken cancellationToken = default)
	{
		await using SqliteConnection cn = await Store._OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

		IEnumerable<SqlFavorite> rval = await _ReadAsync(cn, null, cancellationToken).ConfigureAwait(false);
		if(!string.IsNullOrEmpty(filter))
		{
			rval = rval.Where(m => m.Text.Contains(filter, StringComparison.CurrentCultureIgnoreCase) ||
								   ((m.Name is not null) && m.Name.Contains(filter, StringComparison.CurrentCultureIgnoreCase)));
		}
		return rval.OrderBy(m => m.DisplayName, StringComparer.CurrentCultureIgnoreCase).ThenBy(m => m.Id).ToList();
	}


	/// <summary>Deletes favorites.</summary>
	/// <param name="ids">Identifiers of the favorites (<see cref="SqlFavorite.Id"/>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the favorites have been deleted.</returns>
	/// <remarks>Only favorites of this connection are deleted; unknown identifiers are ignored.</remarks>
	public async Task DeleteAsync(IEnumerable<long> ids, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(ids);

		List<long> list = ids.Distinct().ToList();
		if(list.Count == 0) return;

		await using SqliteConnection cn = await Store._OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
		await using DbTransaction tx = await cn.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
		await using(SqliteCommand cmd = cn.CreateCommand())
		{
			cmd.Transaction = (SqliteTransaction) tx;
			cmd.CommandText = "DELETE FROM favorites WHERE connection = @c AND id = @i";
			cmd.Parameters.AddWithValue("@c", ConnectionId);
			SqliteParameter id = cmd.Parameters.Add("@i", SqliteType.Integer);

			foreach(long i in list)
			{
				id.Value = i;
				await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
			}
		}
		await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
		_OnChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IAsyncDisposable                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Clears the key.</remarks>
	public ValueTask DisposeAsync()
	{
		if(_Key is not null) { CryptographicOperations.ZeroMemory(_Key); }
		return ValueTask.CompletedTask;
	}
}
