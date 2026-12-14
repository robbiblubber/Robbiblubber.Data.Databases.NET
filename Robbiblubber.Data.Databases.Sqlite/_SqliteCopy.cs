namespace Robbiblubber.Data.Databases.Sqlite;

using System.Data.Common;

using Robbiblubber.Localization;



/// <summary>This class reads and copies tables, views, indexes and triggers between the databases of one connection; the export
///          to a database file and the import from one use it.</summary>
/// <remarks><para>Tables are ordered by their foreign keys (referenced tables first), views by the views they use. A cycle keeps the
///          order of the database. Indexes follow the data, triggers come last, so they do not fire while the rows are copied.</para>
///          <para>Generated columns are not copied as data; SQLite computes them.</para></remarks>
internal static class _SqliteCopy
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Quotes an identifier.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the quoted identifier.</returns>
	internal static string _Quote(string name)
	{
		return SqliteLanguage.Instance.QuoteIdentifier(name);
	}


	/// <summary>Reads the objects of a database.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="transaction">Active transaction, NULL for none.</param>
	/// <param name="schema">Schema name of the database, unquoted.</param>
	/// <param name="tables">Names of the tables.</param>
	/// <param name="views">Names of the views.</param>
	/// <param name="indexes">Determines if the indexes of the tables are read.</param>
	/// <param name="triggers">Determines if the triggers of the tables and views are read.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tables, indexes, views and triggers in the order of a copy.</returns>
	/// <remarks>System tables (<c>sqlite_%</c>) and shadow tables of virtual tables are left out.</remarks>
	internal static async Task<_SqliteCopyPlan> _ReadPlanAsync(DbConnection connection, DbTransaction? transaction, string schema, IEnumerable<string> tables,
																IEnumerable<string> views, bool indexes, bool triggers, CancellationToken cancellationToken)
	{
		string prefix = (_Quote(schema) + ".");
		HashSet<string> tableNames = new(tables, StringComparer.OrdinalIgnoreCase);
		HashSet<string> viewNames = new(views, StringComparer.OrdinalIgnoreCase);

		HashSet<string> shadow = new(StringComparer.OrdinalIgnoreCase);
		foreach(object?[] i in await SqliteCatalog._ReadAsync(connection, transaction, "SELECT name FROM pragma_table_list WHERE schema = @s AND type = 'shadow'", cancellationToken,
															  ("@s", schema)).ConfigureAwait(false))
		{
			shadow.Add(SqliteCatalog._String(i[0]) ?? string.Empty);
		}

		List<_SqliteObject> tableList = new(), indexList = new(), viewList = new(), triggerList = new();
		foreach(object?[] i in await SqliteCatalog._ReadAsync(connection, transaction, "SELECT type, name, tbl_name, sql FROM " + prefix + "sqlite_master WHERE sql IS NOT NULL ORDER BY rowid",
															  cancellationToken).ConfigureAwait(false))
		{
			_SqliteObject item = new((SqliteCatalog._String(i[0]) ?? string.Empty), (SqliteCatalog._String(i[1]) ?? string.Empty),
									 (SqliteCatalog._String(i[2]) ?? string.Empty), (SqliteCatalog._String(i[3]) ?? string.Empty));
			if(item.Name.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase) || shadow.Contains(item.Name)) { continue; }

			switch(item.Type)
			{
				case "table": if(tableNames.Contains(item.Name)) { tableList.Add(item); } break;
				case "view": if(viewNames.Contains(item.Name)) { viewList.Add(item); } break;
				case "index": if(indexes && tableNames.Contains(item.Table)) { indexList.Add(item); } break;
				case "trigger": if(triggers && (tableNames.Contains(item.Table) || viewNames.Contains(item.Table))) { triggerList.Add(item); } break;
			}
		}

		bool sequence = await _HasSequenceAsync(connection, transaction, prefix, cancellationToken).ConfigureAwait(false);
		foreach(_SqliteObject i in tableList)
		{
			i.Columns = (await SqliteCatalog._ReadAsync(connection, transaction, "SELECT name FROM pragma_table_xinfo(@t, @s) WHERE hidden = 0 ORDER BY cid", cancellationToken,
														("@t", i.Name), ("@s", schema)).ConfigureAwait(false))
						.Select(m => (SqliteCatalog._String(m[0]) ?? string.Empty)).ToArray();
			i.References = (await SqliteCatalog._ReadAsync(connection, transaction, "SELECT DISTINCT \"table\" FROM pragma_foreign_key_list(@t, @s)", cancellationToken,
														   ("@t", i.Name), ("@s", schema)).ConfigureAwait(false))
						   .Select(m => (SqliteCatalog._String(m[0]) ?? string.Empty)).Where(m => !string.Equals(m, i.Name, StringComparison.OrdinalIgnoreCase)).ToArray();
			if(sequence)
			{
				object? seq = (await SqliteCatalog._ReadAsync(connection, transaction, "SELECT seq FROM " + prefix + "sqlite_sequence WHERE name = @t", cancellationToken, ("@t", i.Name))
												  .ConfigureAwait(false)).FirstOrDefault()?[0];
				if(seq is not null) { i.Sequence = SqliteCatalog._Long(seq); }
			}
		}
		foreach(_SqliteObject i in viewList)
		{
			i.References = viewList.Where(m => (m != i) && _SqliteDdl._Uses(i.Sql, m.Name)).Select(m => m.Name).ToArray();
		}

		return new(_Sort(tableList), indexList, _Sort(viewList), triggerList);
	}


	/// <summary>Reads the names of the objects of a database.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="transaction">Active transaction, NULL for none.</param>
	/// <param name="schema">Schema name of the database, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names, compared without case.</returns>
	internal static async Task<HashSet<string>> _ReadNamesAsync(DbConnection connection, DbTransaction? transaction, string schema, CancellationToken cancellationToken)
	{
		HashSet<string> rval = new(StringComparer.OrdinalIgnoreCase);
		foreach(object?[] i in await SqliteCatalog._ReadAsync(connection, transaction, "SELECT name FROM " + _Quote(schema) + ".sqlite_master", cancellationToken).ConfigureAwait(false))
		{
			rval.Add(SqliteCatalog._String(i[0]) ?? string.Empty);
		}
		return rval;
	}


	/// <summary>Copies objects from one database of a connection to another.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="transaction">Active transaction.</param>
	/// <param name="plan">Objects of the source database.</param>
	/// <param name="source">Schema name of the source database, unquoted.</param>
	/// <param name="target">Schema name of the target database, unquoted.</param>
	/// <param name="existing">Handling of objects that exist in the target database.</param>
	/// <param name="data">Determines if the rows of the tables are copied.</param>
	/// <param name="report">Called for each table and view before it is copied, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <exception cref="InvalidOperationException">Thrown with <see cref="SqliteImportExisting.ERROR"/> when objects exist in the target
	///                                              database; nothing has been copied then.</exception>
	/// <remarks>Foreign keys should be off, so the order of the rows does not matter. The AUTOINCREMENT sequence of a table becomes at
	///          least the sequence of the source.</remarks>
	internal static async Task _CopyAsync(DbConnection connection, DbTransaction transaction, _SqliteCopyPlan plan, string source, string target, SqliteImportExisting existing,
										  bool data, Action<_SqliteObject>? report, CancellationToken cancellationToken)
	{
		string sourcePrefix = (_Quote(source) + ".");
		string targetPrefix = (_Quote(target) + ".");
		HashSet<string> names = await _ReadNamesAsync(connection, transaction, target, cancellationToken).ConfigureAwait(false);

		if(existing == SqliteImportExisting.ERROR)
		{
			string[] conflicts = plan.Tables.Concat(plan.Indexes).Concat(plan.Views).Concat(plan.Triggers).Select(m => m.Name).Where(names.Contains).ToArray();
			if(conflicts.Length > 0)
			{
				throw new InvalidOperationException("sqlite:import.error.exists".LookUp("These objects exist already: $NAMES.", ("NAMES", string.Join(", ", conflicts))));
			}
		}

		Task _ExecuteAsync(string sql)
		{
			return SqliteCatalog._ExecuteAsync(connection, transaction, sql, cancellationToken);
		}

		HashSet<string> skipped = new(StringComparer.OrdinalIgnoreCase);
		async Task<bool> _CreateAsync(_SqliteObject item)
		{
			if(skipped.Contains(item.Table) && (item.Table != item.Name)) { return false; }
			if(names.Contains(item.Name))
			{
				if((existing == SqliteImportExisting.SKIP) || (existing == SqliteImportExisting.APPEND))
				{
					if(item.Type != "table") { skipped.Add(item.Name); }
					return false;
				}
				if(existing == SqliteImportExisting.REPLACE) { await _ExecuteAsync("DROP " + item.Keyword + " IF EXISTS " + targetPrefix + _Quote(item.Name)).ConfigureAwait(false); }
			}

			await _ExecuteAsync(_SqliteDdl._QualifyName(item.Sql, item.Keyword, targetPrefix)).ConfigureAwait(false);
			return true;
		}

		foreach(_SqliteObject i in plan.Tables)
		{
			cancellationToken.ThrowIfCancellationRequested();
			report?.Invoke(i);

			bool created = await _CreateAsync(i).ConfigureAwait(false);
			if((!created) && (existing == SqliteImportExisting.SKIP))
			{
				skipped.Add(i.Name);
				continue;
			}
			if((!data) || (i.Columns.Length == 0)) { continue; }

			string columns = string.Join(", ", i.Columns.Select(_Quote));
			await _ExecuteAsync("INSERT INTO " + targetPrefix + _Quote(i.Name) + " (" + columns + ") SELECT " + columns + " FROM " + sourcePrefix + _Quote(i.Name)).ConfigureAwait(false);

			if((i.Sequence is long seq) && await _HasSequenceAsync(connection, transaction, targetPrefix, cancellationToken).ConfigureAwait(false))
			{
				// no RETURNING: drivers such as the SQLite ODBC driver cannot read its rows
				List<object?[]> rows = await SqliteCatalog._ReadAsync(connection, transaction, "SELECT seq FROM " + targetPrefix + "sqlite_sequence WHERE name = @t",
																	  cancellationToken, ("@t", i.Name)).ConfigureAwait(false);
				if(rows.Count > 0)
				{
					await SqliteCatalog._ReadAsync(connection, transaction, "UPDATE " + targetPrefix + "sqlite_sequence SET seq = max(seq, @q) WHERE name = @t", cancellationToken,
												   ("@t", i.Name), ("@q", seq)).ConfigureAwait(false);
				}
				else
				{
					await SqliteCatalog._ReadAsync(connection, transaction, "INSERT INTO " + targetPrefix + "sqlite_sequence (name, seq) VALUES (@t, @q)", cancellationToken,
												   ("@t", i.Name), ("@q", seq)).ConfigureAwait(false);
				}
			}
		}

		foreach(_SqliteObject i in plan.Indexes) { await _CreateAsync(i).ConfigureAwait(false); }
		foreach(_SqliteObject i in plan.Views)
		{
			cancellationToken.ThrowIfCancellationRequested();
			report?.Invoke(i);
			await _CreateAsync(i).ConfigureAwait(false);
		}
		foreach(_SqliteObject i in plan.Triggers) { await _CreateAsync(i).ConfigureAwait(false); }
	}


	/// <summary>Reads if foreign keys are on and switches them off.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if they have been on.</returns>
	/// <remarks>The pragma does nothing in a transaction, so it must be called before one starts.</remarks>
	internal static async Task<bool> _ForeignKeysOffAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		bool rval = (SqliteCatalog._Long((await SqliteCatalog._ReadAsync(connection, "PRAGMA foreign_keys", cancellationToken).ConfigureAwait(false)).FirstOrDefault()?[0]) != 0);
		if(rval) { await SqliteCatalog._ExecuteAsync(connection, null, "PRAGMA foreign_keys = OFF", cancellationToken).ConfigureAwait(false); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks if a database has the table <c>sqlite_sequence</c>.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="transaction">Active transaction, NULL for none.</param>
	/// <param name="prefix">Quoted schema with a dot.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the table exists.</returns>
	private static async Task<bool> _HasSequenceAsync(DbConnection connection, DbTransaction? transaction, string prefix, CancellationToken cancellationToken)
	{
		return ((await SqliteCatalog._ReadAsync(connection, transaction, "SELECT 1 FROM " + prefix + "sqlite_master WHERE name = 'sqlite_sequence'", cancellationToken)
									.ConfigureAwait(false)).Count > 0);
	}


	/// <summary>Sorts objects so that each object follows the objects it depends on (<see cref="_SqliteObject.References"/>).</summary>
	/// <param name="objects">Objects in the order of the database.</param>
	/// <returns>Returns the sorted objects; a cycle keeps the order of the database.</returns>
	private static List<_SqliteObject> _Sort(List<_SqliteObject> objects)
	{
		List<_SqliteObject> rval = new();
		Dictionary<string, _SqliteObject> byName = objects.ToDictionary(m => m.Name, StringComparer.OrdinalIgnoreCase);
		HashSet<string> visited = new(StringComparer.OrdinalIgnoreCase);

		void _Visit(_SqliteObject item)
		{
			if(!visited.Add(item.Name)) { return; }
			foreach(string i in item.References)
			{
				if(byName.TryGetValue(i, out _SqliteObject? dependency)) { _Visit(dependency); }
			}
			rval.Add(item);
		}

		foreach(_SqliteObject i in objects) { _Visit(i); }
		return rval;
	}
}
