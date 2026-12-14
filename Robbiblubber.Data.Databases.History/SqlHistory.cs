namespace Robbiblubber.Data.Databases.History;

using System.Data.Common;
using System.Security.Cryptography;

using Microsoft.Data.Sqlite;

using Robbiblubber.Spellbook;



/// <summary>This class represents the statement history of one connection.</summary>
/// <remarks><para>An entry with the same text as the most recent one is not added again; the time of the existing entry is updated
///          instead.</para>
///          <para>In an encrypted history, statement texts and error messages are encrypted with AES-GCM. Searching decrypts the
///          entries and filters them in memory; entries that cannot be decrypted with the key of the history are skipped.
///          Unencrypted entries, for example from before the connection was switched to an encrypted history, are shown in both
///          kinds of history.</para>
///          <para>Entries added through <see cref="Attach"/> or <see cref="Enqueue"/> are written in the background in their
///          order; a failure to write the history never affects the execution.</para>
///          <para>The history keeps at most <see cref="MaxCount"/> entries; adding an entry deletes the oldest entries beyond
///          it.</para></remarks>
public sealed class SqlHistory: IAsyncDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default maximum number of entries.</summary>
	public const int DEFAULT_MAX_COUNT = 10000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Key, NULL for an unencrypted history.</summary>
	private readonly byte[]? _Key;

	/// <summary>Lock for the write queue.</summary>
	private readonly object _QueueLock = new();

	/// <summary>Write queue: the task that completes when all queued entries have been written.</summary>
	private Task _Queue = Task.CompletedTask;

	/// <summary>Maximum number of entries.</summary>
	private int _MaxCount = DEFAULT_MAX_COUNT;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="store">Store.</param>
	/// <param name="connectionId">Identifier of the connection.</param>
	/// <param name="key">Key, NULL for an unencrypted history.</param>
	internal SqlHistory(SqlHistoryStore store, string connectionId, byte[]? key)
	{
		Store = store;
		ConnectionId = connectionId;
		_Key = (byte[]?) key?.Clone();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Encodes a text for the database.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text, or the encrypted text in an encrypted history; NULL for NULL.</returns>
	private object? _Encode(string? text)
	{
		return _SqlCipher._Encode(text, _Key);
	}


	/// <summary>Decodes a text from the database.</summary>
	/// <param name="value">Value.</param>
	/// <param name="encrypted">Determines if the value is encrypted.</param>
	/// <param name="text">Returns the text.</param>
	/// <returns>Returns TRUE if the value could be decoded, otherwise returns FALSE.</returns>
	private bool _TryDecode(object? value, bool encrypted, out string? text)
	{
		return _SqlCipher._TryDecode(value, encrypted, _Key, out text);
	}


	/// <summary>Raises the <see cref="Changed"/> event.</summary>
	/// <remarks>Errors of the handlers are written to the error log.</remarks>
	private void _OnChanged()
	{
		try
		{
			Changed?.Invoke(this, EventArgs.Empty);
		}
		catch(Exception ex) { ErrorLog.Write(ex, "history: " + nameof(Changed)); }
	}


	/// <summary>Writes an error of an entry added in the background to the error log and raises the <see cref="WriteFailed"/> event.</summary>
	/// <param name="exception">Error.</param>
	private void _OnWriteFailed(Exception exception)
	{
		ErrorLog.Write(exception, "history: write");
		try
		{
			WriteFailed?.Invoke(this, new ErrorEventArgs(exception));
		}
		catch(Exception ex) { ErrorLog.Write(ex, "history: " + nameof(WriteFailed)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when entries have been added, changed or deleted through this instance.</summary>
	/// <remarks>The event is raised on the thread that has written the entries, usually a thread pool thread. Changes made by
	///          other instances, for example in the shell, do not raise it.</remarks>
	public event EventHandler? Changed;


	/// <summary>Occurs when an entry added in the background (<see cref="Enqueue"/>) could not be written.</summary>
	/// <remarks>The event is raised on the thread that has tried to write the entry, usually a thread pool thread. The error has been
	///          written to the error log.</remarks>
	public event EventHandler<ErrorEventArgs>? WriteFailed;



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


	/// <summary>Gets if the history is encrypted.</summary>
	public bool IsEncrypted
	{
		get { return (_Key is not null); }
	}


	/// <summary>Gets or sets the maximum number of entries; 0 for no limit.</summary>
	/// <remarks>The limit is applied when an entry is added. The default is <see cref="DEFAULT_MAX_COUNT"/>.</remarks>
	public int MaxCount
	{
		get { return _MaxCount; }
		set { _MaxCount = Math.Max(0, value); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds the statements an interpreter executes to this history.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <returns>Returns an object that ends the attachment when it is disposed.</returns>
	public IDisposable Attach(ISqlInterpreter interpreter)
	{
		ArgumentNullException.ThrowIfNull(interpreter);

		return new _Attachment(this, interpreter);
	}


	/// <summary>Adds an entry in the background; entries are written in the order they have been queued.</summary>
	/// <param name="entry">Entry.</param>
	/// <remarks>Errors are written to the error log and raise <see cref="WriteFailed"/>. <see cref="FlushAsync"/> waits until the queued
	///          entries have been written.</remarks>
	public void Enqueue(SqlHistoryEntry entry)
	{
		ArgumentNullException.ThrowIfNull(entry);

		lock(_QueueLock)
		{
			_Queue = _Queue.ContinueWith(async _ =>
			{
				try
				{
					await AddAsync(entry).ConfigureAwait(false);
				}
				catch(Exception ex) { _OnWriteFailed(ex); }
			}, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default).Unwrap();
		}
	}


	/// <summary>Adds an entry.</summary>
	/// <param name="entry">Entry.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the entry has been added.</returns>
	public async Task AddAsync(SqlHistoryEntry entry, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(entry);
		if(string.IsNullOrWhiteSpace(entry.Text)) { return; }

		await using SqliteConnection cn = await Store._OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
		await using DbTransaction tx = await cn.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
		long? id = null;

		await using(SqliteCommand cmd = cn.CreateCommand())
		{
			cmd.Transaction = (SqliteTransaction) tx;
			cmd.CommandText = "SELECT id, encrypted, text FROM history WHERE connection = @c ORDER BY id DESC LIMIT 1";
			cmd.Parameters.AddWithValue("@c", ConnectionId);

			await using SqliteDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
			if(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
			{
				if(_TryDecode(re.GetValue(2), (re.GetInt64(1) != 0), out string? last) && (last == entry.Text)) { id = re.GetInt64(0); }
			}
		}

		await using(SqliteCommand cmd = cn.CreateCommand())
		{
			cmd.Transaction = (SqliteTransaction) tx;
			cmd.CommandText = ((id is null) ? "INSERT INTO history (connection, time, elapsed, row_count, encrypted, text, error) VALUES (@c, @t, @e, @r, @x, @s, @f)"
											: "UPDATE history SET time = @t, elapsed = @e, row_count = @r, error = @f, encrypted = @x, text = @s WHERE id = @i");
			cmd.Parameters.AddWithValue("@c", ConnectionId);
			cmd.Parameters.AddWithValue("@t", entry.Time.ToUnixTimeMilliseconds());
			cmd.Parameters.AddWithValue("@e", entry.Elapsed.Ticks);
			cmd.Parameters.AddWithValue("@r", ((object?) entry.RowCount ?? DBNull.Value));
			cmd.Parameters.AddWithValue("@x", (IsEncrypted ? 1 : 0));
			cmd.Parameters.AddWithValue("@s", _Encode(entry.Text)!);
			cmd.Parameters.AddWithValue("@f", (_Encode(entry.Error) ?? DBNull.Value));
			cmd.Parameters.AddWithValue("@i", ((object?) id ?? DBNull.Value));

			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}

		int max = _MaxCount;
		if(max > 0)
		{
			await using SqliteCommand cmd = cn.CreateCommand();
			cmd.Transaction = (SqliteTransaction) tx;
			cmd.CommandText = "DELETE FROM history WHERE connection = @c AND id <= (SELECT id FROM history WHERE connection = @c ORDER BY id DESC LIMIT 1 OFFSET @n)";
			cmd.Parameters.AddWithValue("@c", ConnectionId);
			cmd.Parameters.AddWithValue("@n", max);

			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}

		await tx.CommitAsync(cancellationToken).ConfigureAwait(false);
		_OnChanged();
	}


	/// <summary>Searches the history.</summary>
	/// <param name="filter">Text the statements contain, case-insensitively; NULL for all entries.</param>
	/// <param name="maxCount">Maximum number of entries.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the entries, newest first.</returns>
	public async Task<IReadOnlyList<SqlHistoryEntry>> SearchAsync(string? filter = null, int maxCount = 1000, CancellationToken cancellationToken = default)
	{
		List<SqlHistoryEntry> rval = new();
		if(maxCount <= 0) { return rval; }

		await using SqliteConnection cn = await Store._OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
		await using SqliteCommand cmd = cn.CreateCommand();

		cmd.CommandText = "SELECT id, time, elapsed, row_count, encrypted, text, error FROM history WHERE connection = @c ORDER BY id DESC";
		cmd.Parameters.AddWithValue("@c", ConnectionId);

		await using SqliteDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while((rval.Count < maxCount) && await re.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			bool encrypted = (re.GetInt64(4) != 0);

			if(!_TryDecode(re.GetValue(5), encrypted, out string? text) || (text is null)) { continue; }
			if(!string.IsNullOrEmpty(filter) && (!text.Contains(filter, StringComparison.CurrentCultureIgnoreCase))) { continue; }
			if(!_TryDecode(re.GetValue(6), encrypted, out string? error)) { continue; }

			rval.Add(new SqlHistoryEntry(re.GetInt64(0), text, DateTimeOffset.FromUnixTimeMilliseconds(re.GetInt64(1)).ToLocalTime(), TimeSpan.FromTicks(re.GetInt64(2)),
										 (re.IsDBNull(3) ? null : re.GetInt64(3)), error));
		}
		return rval;
	}


	/// <summary>Deletes entries.</summary>
	/// <param name="ids">Identifiers of the entries (<see cref="SqlHistoryEntry.Id"/>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the entries have been deleted.</returns>
	/// <remarks>Only entries of this connection are deleted; unknown identifiers are ignored.</remarks>
	public async Task DeleteAsync(IEnumerable<long> ids, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(ids);

		List<long> list = ids.Distinct().ToList();
		if(list.Count == 0) return;

		await FlushAsync().ConfigureAwait(false);
		await using SqliteConnection cn = await Store._OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
		await using DbTransaction tx = await cn.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
		await using(SqliteCommand cmd = cn.CreateCommand())
		{
			cmd.Transaction = (SqliteTransaction) tx;
			cmd.CommandText = "DELETE FROM history WHERE connection = @c AND id = @i";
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


	/// <summary>Deletes all entries; the favorites of the connection are kept.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the entries have been deleted.</returns>
	public async Task ClearAsync(CancellationToken cancellationToken = default)
	{
		await FlushAsync().ConfigureAwait(false);
		await using(SqliteConnection cn = await Store._OpenConnectionAsync(cancellationToken).ConfigureAwait(false))
		{
			await using SqliteCommand cmd = cn.CreateCommand();
			cmd.CommandText = "DELETE FROM history WHERE connection = @c";
			cmd.Parameters.AddWithValue("@c", ConnectionId);
			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}
		_OnChanged();
	}


	/// <summary>Waits until the entries added in the background have been written.</summary>
	/// <returns>Returns a task that completes when the queue is empty.</returns>
	public Task FlushAsync()
	{
		lock(_QueueLock) { return _Queue; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IAsyncDisposable                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Waits until the entries added in the background have been written and clears the key.</remarks>
	public async ValueTask DisposeAsync()
	{
		await FlushAsync().ConfigureAwait(false);
		if(_Key is not null) { CryptographicOperations.ZeroMemory(_Key); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Attachment                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class attaches a history to an interpreter.</summary>
	private sealed class _Attachment: IDisposable
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private members                                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>History.</summary>
		private readonly SqlHistory _History;

		/// <summary>Interpreter, NULL when the attachment has ended.</summary>
		private ISqlInterpreter? _Interpreter;



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="history">History.</param>
		/// <param name="interpreter">Interpreter.</param>
		public _Attachment(SqlHistory history, ISqlInterpreter interpreter)
		{
			_History = history;
			_Interpreter = interpreter;
			interpreter.Executed += _Interpreter_Executed;
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// event handlers                                                                                               //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Adds an executed statement to the history.</summary>
		/// <param name="sender">Sender.</param>
		/// <param name="e">Event arguments.</param>
		private void _Interpreter_Executed(object? sender, SqlExecutedEventArgs e)
		{
			_History.Enqueue(new SqlHistoryEntry(e));
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IDisposable                                                                                      //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public void Dispose()
		{
			ISqlInterpreter? interpreter = Interlocked.Exchange(ref _Interpreter, null);
			if(interpreter is not null) { interpreter.Executed -= _Interpreter_Executed; }
		}
	}
}
