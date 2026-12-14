namespace Robbiblubber.Data.Databases.Sqlite;

using System.Data.Common;
using System.Globalization;
using System.Text.RegularExpressions;

using Microsoft.Data.Sqlite;

using Robbiblubber.Localization;



/// <summary>This class implements the catalog of an SQLite database.</summary>
/// <remarks><para>The root items are the main database and the attached databases of the provider; <see cref="Invalidate"/> updates
///          them after <see cref="SqliteProvider.AttachAsync"/> and <see cref="SqliteProvider.DetachAsync"/>. Objects of the main database
///          have unqualified names (<c>customers</c>), objects of attached databases are qualified with the alias
///          (<c>archive.customers</c>).</para>
///          <para>The catalog reads the schema with the table-valued pragma functions (<c>pragma_table_list</c>,
///          <c>pragma_table_xinfo</c>, ...) and <c>sqlite_schema</c>; names are passed as parameters, never as SQL text.</para></remarks>
public sealed class SqliteCatalog: CatalogBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Databases created last.</summary>
	private IReadOnlyList<SqliteDatabaseItem> _Databases = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	internal SqliteCatalog(SqliteProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the rows of a query.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">SQL.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the rows; database NULL values are NULL.</returns>
	internal static Task<List<object?[]>> _ReadAsync(DbConnection connection, string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		return _ReadAsync(connection, null, sql, cancellationToken, parameters);
	}


	/// <summary>Reads the rows of a query in a transaction.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="transaction">Active transaction, NULL for none.</param>
	/// <param name="sql">SQL.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the rows; database NULL values are NULL.</returns>
	internal static async Task<List<object?[]>> _ReadAsync(DbConnection connection, DbTransaction? transaction, string sql, CancellationToken cancellationToken,
														   params (string Name, object? Value)[] parameters)
	{
		List<object?[]> rval = new();

		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.Transaction = transaction;
		foreach((string Name, object? Value) i in parameters) { cmd.Parameters.Add(new SqliteParameter(i.Name, (i.Value ?? DBNull.Value))); }

		await using DbDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			object?[] row = new object?[re.FieldCount];

			for(int i = 0; i < row.Length; i++) { row[i] = (re.IsDBNull(i) ? null : re.GetValue(i)); }
			rval.Add(row);
		}
		return rval;
	}


	/// <summary>Executes a statement in a transaction.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="transaction">Active transaction, NULL for none.</param>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	internal static async Task _ExecuteAsync(DbConnection connection, DbTransaction? transaction, string sql, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.Transaction = transaction;
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Converts a value to a string.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the string, NULL for NULL.</returns>
	internal static string? _String(object? value)
	{
		return ((value is null) ? null : Convert.ToString(value, CultureInfo.InvariantCulture));
	}


	/// <summary>Converts a value to a number.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the number, 0 for NULL.</returns>
	internal static long _Long(object? value)
	{
		return ((value is null) ? 0 : Convert.ToInt64(value, CultureInfo.InvariantCulture));
	}


	/// <summary>Checks if an item can be renamed.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">New name.</param>
	/// <exception cref="ArgumentException">Thrown when the name is empty.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the item cannot be renamed.</exception>
	internal static void _CheckRename(IRenameableItem item, string name)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		if(!item.CanRename) { throw new InvalidOperationException("The item cannot be renamed."); }
	}


	/// <summary>Gets the error of a rename that SQLite has refused because a trigger or view has an error.</summary>
	/// <param name="ex">Exception of the rename.</param>
	/// <returns>Returns an exception that names the faulty object, NULL if the rename has failed for another reason.</returns>
	/// <remarks>SQLite parses all triggers and views of the schema when it renames a table or a column and fails if one of them has
	///          an error, even if it does not refer to the table.</remarks>
	internal static InvalidOperationException? _GetRenameError(Exception ex)
	{
		Match m = Regex.Match(ex.Message, @"error in (trigger|view) (.+?): (.+?)'?\.?( \(\d+\))?$");
		if(!m.Success) { return null; }

		return new InvalidOperationException("sqlite:error.renamebroken".LookUp("SQLite checks all triggers and views when renaming, and $NAME ($TYPE) has an error: $MESSAGE. Correct or drop it first.",
																				  ("NAME", m.Groups[2].Value), ("TYPE", m.Groups[1].Value), ("MESSAGE", m.Groups[3].Value)), ex);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks if the views of a database work.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="transaction">Active transaction, NULL for none.</param>
	/// <param name="prefix">Quoted schema with a dot, empty for the main database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the error of each view by name, NULL for views that work.</returns>
	private static async Task<Dictionary<string, string?>> _CheckViewsAsync(DbConnection connection, DbTransaction? transaction, string prefix, CancellationToken cancellationToken)
	{
		Dictionary<string, string?> rval = new(StringComparer.OrdinalIgnoreCase);
		foreach(object?[] i in await _ReadAsync(connection, transaction, "SELECT name FROM " + prefix + "sqlite_master WHERE type = 'view'", cancellationToken).ConfigureAwait(false))
		{
			string name = (_String(i[0]) ?? string.Empty);
			try
			{
				await _ReadAsync(connection, transaction, "SELECT * FROM " + prefix + SqliteLanguage.Instance.QuoteIdentifier(name) + " LIMIT 0", cancellationToken).ConfigureAwait(false);
				rval[name] = null;
			}
			catch(DbException ex) { rval[name] = ex.Message; }
		}
		return rval;
	}


	/// <summary>Throws an exception if a view that worked before a change does not work after it.</summary>
	/// <param name="before">Result of <see cref="_CheckViewsAsync"/> before the change.</param>
	/// <param name="after">Result of <see cref="_CheckViewsAsync"/> after the change.</param>
	/// <exception cref="InvalidOperationException">Thrown when a view does not work any more.</exception>
	private static void _ThrowBrokenView(Dictionary<string, string?> before, Dictionary<string, string?> after)
	{
		foreach(KeyValuePair<string, string?> i in after)
		{
			if((i.Value is not null) && before.TryGetValue(i.Key, out string? old) && (old is null))
			{
				throw new InvalidOperationException("sqlite:table.error.view".LookUp("The view $NAME does not work after the change: $MESSAGE", ("NAME", i.Key), ("MESSAGE", i.Value)));
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the rows of a query on the catalog connection.</summary>
	/// <param name="sql">SQL.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the rows; database NULL values are NULL.</returns>
	internal Task<List<object?[]>> _QueryAsync(string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		return UseConnectionAsync((m, n) => _ReadAsync(m, sql, n, parameters), cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a table or changes an existing table.</summary>
	/// <param name="original">Definition of the existing table, NULL to create the table.</param>
	/// <param name="target">New definition.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the definition or the change is invalid, a view does not work after
	///                                              a rebuild or the rows violate a foreign key.</exception>
	/// <remarks><para>The steps are those of <see cref="SqliteTableDefinition.GetStatements"/>, executed in one transaction; the
	///          indexes and triggers that a rebuild creates again are read after the renames.</para>
	///          <para>For a rebuild foreign keys are switched off before the transaction and on again afterwards, if they are on;
	///          before the commit the views of the database are checked and <c>PRAGMA foreign_key_check</c> must not find a
	///          violation.</para>
	///          <para>If SQLite refuses to rename the table because a trigger or view has an error, the table is renamed in the legacy
	///          mode, as <see cref="SqliteTableItem.RenameAsync"/> does, provided that nothing refers to the table.</para></remarks>
	public async Task ApplyTableAsync(SqliteTableDefinition? original, SqliteTableDefinition target, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(target);
		if(target.Error is string error) { throw new InvalidOperationException(error); }

		if(original is null)
		{
			await ExecuteScriptAsync([target.GetCreateStatement()], cancellationToken).ConfigureAwait(false);
			return;
		}

		_SqliteTableAlter alter = new(original, target);
		await UseConnectionAsync(async (connection, n) =>
		{
			DbTransaction? transaction = null;

			Task Execute(string sql) => _ExecuteAsync(connection, transaction, sql, n);
			Task<List<object?[]>> Read(string sql, params (string Name, object? Value)[] parameters) => _ReadAsync(connection, transaction, sql, n, parameters);

			bool on = (_Long((await Read("PRAGMA foreign_keys").ConfigureAwait(false)).FirstOrDefault()?[0]) != 0);
			bool fk = (alter._Rebuild && on);
			Dictionary<string, string?> views = (alter._Rebuild ? await _CheckViewsAsync(connection, transaction, target._Prefix, n).ConfigureAwait(false) : []);

			if(fk) { await Execute("PRAGMA foreign_keys = OFF").ConfigureAwait(false); }
			try
			{
				transaction = await connection.BeginTransactionAsync(n).ConfigureAwait(false);
				try
				{
					List<string> renames = alter._GetRenames();
					for(int i = 0; i < renames.Count; i++)
					{
						try { await Execute(renames[i]).ConfigureAwait(false); }
						catch(DbException ex) when (_GetRenameError(ex) is not null)
						{
							bool table = ((i == 0) && (!string.Equals(original.Name, target.Name, StringComparison.Ordinal)));
							if((!table) || SqliteTableItem._IsReferenced(original.Name, (on && (!fk)), await Read(SqliteTableItem._GetReferencesQuery(original._Prefix), ("@t", original.Name)).ConfigureAwait(false)))
							{
								throw _GetRenameError(ex)!;
							}

							await Execute("PRAGMA legacy_alter_table = ON").ConfigureAwait(false);
							await Execute(renames[i]).ConfigureAwait(false);
							await Execute("PRAGMA legacy_alter_table = OFF").ConfigureAwait(false);
						}
					}

					List<string> dependents = (await Read("SELECT sql FROM " + target._Prefix + "sqlite_master WHERE type IN ('index', 'trigger') AND tbl_name = @t AND sql IS NOT NULL " +
														  "ORDER BY type, name", ("@t", target.Name)).ConfigureAwait(false)).Select(m => _String(m[0])!).ToList();
					string? invalid = alter._GetError(dependents);
					if(invalid is not null) { throw new InvalidOperationException(invalid); }

					foreach(string i in alter._GetChanges(dependents)) { await Execute(i).ConfigureAwait(false); }

					if(alter._Rebuild) { _ThrowBrokenView(views, await _CheckViewsAsync(connection, transaction, target._Prefix, n).ConfigureAwait(false)); }
					if(fk)
					{
						object?[]? violation = (await Read("PRAGMA " + target._Prefix + "foreign_key_check").ConfigureAwait(false)).FirstOrDefault();
						if(violation is not null)
						{
							throw new InvalidOperationException("sqlite:table.error.foreignkeycheck".LookUp("The rows violate a foreign key: a row of $TABLE refers to a missing row of $PARENT.",
																											("TABLE", _String(violation[0])), ("PARENT", _String(violation[2]))));
						}
					}

					await transaction.CommitAsync(n).ConfigureAwait(false);
				}
				catch
				{
					await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
					throw;
				}
			}
			finally
			{
				if(transaction is not null) { await transaction.DisposeAsync().ConfigureAwait(false); }
				transaction = null;

				await Execute("PRAGMA legacy_alter_table = OFF").ConfigureAwait(false);
				if(fk) { await Execute("PRAGMA foreign_keys = ON").ConfigureAwait(false); }
			}
		}, cancellationToken).ConfigureAwait(false);
	}



	/// <summary>Creates a view or changes an existing view.</summary>
	/// <param name="original">Definition of the existing view, NULL to create the view.</param>
	/// <param name="target">New definition.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the definition is invalid, the new view does not work or another view
	///                                              does not work after the change.</exception>
	/// <remarks>The steps are those of <see cref="SqliteViewDefinition.GetStatements"/>, executed in one transaction: the original
	///          view is dropped, the new one is created, and the triggers of the view, read before the drop, are created again.
	///          Before the commit the new view and the views that worked before are checked.</remarks>
	public async Task ApplyViewAsync(SqliteViewDefinition? original, SqliteViewDefinition target, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(target);
		if(target.Error is string error) { throw new InvalidOperationException(error); }
		if((original is not null) && (!target.IsChanged(original))) { return; }

		await UseConnectionAsync(async (connection, n) =>
		{
			Dictionary<string, string?> views = await _CheckViewsAsync(connection, null, target._Prefix, n).ConfigureAwait(false);
			await using DbTransaction transaction = await connection.BeginTransactionAsync(n).ConfigureAwait(false);
			try
			{
				List<string> triggers = [];
				if(original is not null)
				{
					triggers = (await _ReadAsync(connection, transaction, "SELECT sql FROM " + original._Prefix + "sqlite_master WHERE type = 'trigger' AND tbl_name = @v AND sql IS NOT NULL " +
												 "ORDER BY name", n, ("@v", original.Name)).ConfigureAwait(false)).Select(m => _String(m[0])!).ToList();
					views.Remove(original.Name);
				}

				foreach(string i in target.GetStatements(original, triggers))
				{
					await _ExecuteAsync(connection, transaction, i, n).ConfigureAwait(false);
				}

				Dictionary<string, string?> after = await _CheckViewsAsync(connection, transaction, target._Prefix, n).ConfigureAwait(false);
				if(after.TryGetValue(target.Name.Trim(), out string? broken) && (broken is not null))
				{
					throw new InvalidOperationException("sqlite:view.error.broken".LookUp("The view does not work: $MESSAGE", ("MESSAGE", broken)));
				}
				_ThrowBrokenView(views, after);

				await transaction.CommitAsync(n).ConfigureAwait(false);
			}
			catch
			{
				await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
				throw;
			}
		}, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Executes the query of a view definition and reads the first rows, without creating the view.</summary>
	/// <param name="definition">Definition.</param>
	/// <param name="rows">Maximum number of rows.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the column names of the view and the rows; database NULL values are NULL.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the definition has other column names than the query has columns.</exception>
	/// <exception cref="SqliteException">Thrown when the query has an error.</exception>
	public Task<(string[] Columns, List<object?[]> Rows)> PreviewViewAsync(SqliteViewDefinition definition, int rows, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(definition);

		string sql = ("SELECT * FROM (\n" + definition.Query.Trim().TrimEnd(';') + "\n) LIMIT " + Math.Max(rows, 0).ToString(CultureInfo.InvariantCulture));
		return UseConnectionAsync<(string[] Columns, List<object?[]> Rows)>(async (connection, n) =>
		{
			await using DbCommand cmd = connection.CreateCommand();
			cmd.CommandText = sql;

			await using DbDataReader re = await cmd.ExecuteReaderAsync(n).ConfigureAwait(false);
			string[] columns = Enumerable.Range(0, re.FieldCount).Select(re.GetName).ToArray();
			if(definition.Columns.Count > 0)
			{
				if(definition.Columns.Count != columns.Length)
				{
					throw new InvalidOperationException("sqlite:view.error.columncount".LookUp("The view has $COUNT column names, but the query returns $RESULT columns.",
																					   ("COUNT", definition.Columns.Count.ToString(CultureInfo.CurrentCulture)),
																					   ("RESULT", columns.Length.ToString(CultureInfo.CurrentCulture))));
				}
				columns = definition.Columns.Select(m => m.Trim()).ToArray();
			}

			List<object?[]> rval = [];
			while(await re.ReadAsync(n).ConfigureAwait(false))
			{
				object?[] row = new object?[re.FieldCount];
				for(int i = 0; i < row.Length; i++) { row[i] = (re.IsDBNull(i) ? null : re.GetValue(i)); }
				rval.Add(row);
			}
			return (columns, rval);
		}, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogBase                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>SQLite compares identifiers case-insensitively.</remarks>
	protected override StringComparer _NameComparer
	{
		get { return StringComparer.OrdinalIgnoreCase; }
	}


	/// <inheritdoc/>
	/// <remarks>The databases are the main database and the attached databases of the connection
	///          (<see cref="SqliteProvider.Attachments"/>), as guest those of the connection of the host. Databases that have been
	///          created before with the same alias and file are kept.</remarks>
	protected override IReadOnlyList<ICatalogItem> _CreateItems()
	{
		SqliteProvider p = (SqliteProvider) Provider;
		List<SqliteDatabaseItem> rval = new();

		foreach((string alias, string file) in (p._HostDatabases ?? SqliteProvider._SplitAttachments(p.Attachments).Prepend(("main", p.File))))
		{
			rval.Add(_Databases.FirstOrDefault(m => string.Equals(m.Name, alias, StringComparison.OrdinalIgnoreCase) && (m.File == file)) ??
					 new SqliteDatabaseItem(this, alias, file));
		}
		_Databases = rval;
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>The databases are created again from the attached databases of the connection, so databases attached or detached with
	///          <see cref="SqliteProvider.AttachAsync"/> and <see cref="SqliteProvider.DetachAsync"/> appear and disappear.</remarks>
	public override void Invalidate()
	{
		_ResetItems();
		base.Invalidate();
	}
}
