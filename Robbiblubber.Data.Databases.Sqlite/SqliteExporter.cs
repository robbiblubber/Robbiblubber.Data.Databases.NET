namespace Robbiblubber.Data.Databases.Sqlite;

using System.Data.Common;
using System.Globalization;
using System.Text;

using Microsoft.Data.Sqlite;

using Robbiblubber.Localization;



/// <summary>This class exports tables and views of an SQLite database to an SQL script or to a new SQLite database file.</summary>
/// <remarks><para>The order of the objects is the order of <see cref="_SqliteCopy"/>: tables by their foreign keys, views by the
///          views they use, indexes after the data, triggers last.</para>
///          <para>Generated columns are not exported as data; SQLite computes them.</para>
///          <para>The export runs on the catalog connection, so the catalog cannot be used while it runs.</para></remarks>
public sealed class SqliteExporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Alias of the attached database file of <see cref="ExportDatabaseAsync"/>.</summary>
	private const string _ALIAS = "_rqoon_export";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly SqliteDatabaseItem _Database;

	/// <summary>Options.</summary>
	private readonly SqliteExportOptions _Options;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="options">Options.</param>
	public SqliteExporter(SqliteDatabaseItem database, SqliteExportOptions options)
	{
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(options);

		_Database = database;
		_Options = options;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the SQL literal of a value.</summary>
	/// <param name="value">Value as read from SQLite.</param>
	/// <returns>Returns the literal: NULL, a number, a string in single quotes or a blob as <c>X'…'</c>.</returns>
	/// <remarks>Line breaks in strings are written as <c>char(13)</c> and <c>char(10)</c>, so a change of the line endings of the
	///          script does not change the data. Real numbers always have a decimal point or an exponent, so they stay real numbers; infinite values are written as
	///          <c>9e999</c> and <c>-9e999</c>.</remarks>
	internal static string _Literal(object? value)
	{
		switch(value)
		{
			case null:
			case DBNull: return "NULL";
			case byte[] blob: return ("X'" + Convert.ToHexString(blob) + "'");
			case string text: return ("'" + text.Replace("'", "''").Replace("\r", "' || char(13) || '").Replace("\n", "' || char(10) || '") + "'");
			case double real:
				if(double.IsNaN(real)) { return "NULL"; }
				if(double.IsPositiveInfinity(real)) { return "9e999"; }
				if(double.IsNegativeInfinity(real)) { return "-9e999"; }

				string rval = real.ToString("R", CultureInfo.InvariantCulture);
				return ((rval.Contains('.') || rval.Contains('E')) ? rval : (rval + ".0"));
			case float single: return _Literal((double) single);
			case decimal number: return number.ToString(CultureInfo.InvariantCulture);
			case IFormattable number: return number.ToString(null, CultureInfo.InvariantCulture);
			default: return ("'" + Convert.ToString(value, CultureInfo.InvariantCulture)?.Replace("'", "''") + "'");
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reports the progress for an object.</summary>
	/// <param name="progress">Progress, NULL for none.</param>
	/// <param name="item">Object.</param>
	private static void _Report(IProgress<string>? progress, _SqliteObject item)
	{
		progress?.Report("sqlite:export.progress".LookUp("Exporting $NAME…", ("NAME", item.Name)));
	}


	/// <summary>Writes text; its line breaks become the line breaks of the writer.</summary>
	/// <param name="writer">Writer.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns a task.</returns>
	private static Task _WriteAsync(TextWriter writer, string text)
	{
		return writer.WriteAsync(text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", writer.NewLine));
	}


	/// <summary>Gets the text of a statement with a semicolon.</summary>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the statement, ending with a semicolon.</returns>
	private static string _Statement(string sql)
	{
		sql = sql.TrimEnd();
		return (sql.EndsWith(';') ? sql : (sql + ";"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the objects to export.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects in the order of the export.</returns>
	private Task<_SqliteCopyPlan> _ReadPlanAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		return _SqliteCopy._ReadPlanAsync(connection, null, _Database._Schema, _Options.Tables, _Options.Views, _Options.Indexes, _Options.Triggers, cancellationToken);
	}


	/// <summary>Writes the INSERT statements of a table.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="table">Table.</param>
	/// <param name="writer">Writer.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of rows.</returns>
	private async Task<long> _WriteRowsAsync(DbConnection connection, _SqliteObject table, TextWriter writer, CancellationToken cancellationToken)
	{
		if(table.Columns.Length == 0) { return 0; }

		string columns = string.Join(", ", table.Columns.Select(_SqliteCopy._Quote));
		string insert = ("INSERT INTO " + _SqliteCopy._Quote(table.Name) + " (" + columns + ") VALUES");
		int perInsert = Math.Max(1, _Options.RowsPerInsert);
		long rval = 0;

		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = ("SELECT " + columns + " FROM " + _Database._QuotedSchema + "." + _SqliteCopy._Quote(table.Name));

		await using DbDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		StringBuilder line = new();
		while(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			line.Clear();
			line.Append(((rval % perInsert) == 0) ? (insert + "\n\t(") : ",\n\t(");
			for(int i = 0; i < re.FieldCount; i++)
			{
				if(i > 0) { line.Append(", "); }
				line.Append(_Literal(re.IsDBNull(i) ? null : re.GetValue(i)));
			}
			line.Append(')');
			rval++;
			if((rval % perInsert) == 0) { line.Append(";\n"); }

			await _WriteAsync(writer, line.ToString()).ConfigureAwait(false);
		}
		if((rval % perInsert) != 0) { await _WriteAsync(writer, ";\n").ConfigureAwait(false); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public SqliteDatabaseItem Database
	{
		get { return _Database; }
	}


	/// <summary>Gets the options.</summary>
	public SqliteExportOptions Options
	{
		get { return _Options; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes the export as an SQL script.</summary>
	/// <param name="writer">Writer; lines end with its <see cref="TextWriter.NewLine"/>.</param>
	/// <param name="progress">Progress that gets a text for each object, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	public Task WriteScriptAsync(TextWriter writer, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(writer);

		return _Database.Catalog.UseConnectionAsync(async (connection, n) =>
		{
			_SqliteCopyPlan plan = await _ReadPlanAsync(connection, n).ConfigureAwait(false);
			bool structure = _Options.Structure;

			async Task _CreateAsync(_SqliteObject item, string keyword)
			{
				if(_Options.Drop == SqliteExportDrop.DROP_IF_EXISTS) { await _WriteAsync(writer, "DROP " + keyword + " IF EXISTS " + _SqliteCopy._Quote(item.Name) + ";\n").ConfigureAwait(false); }
				string sql = ((_Options.Drop == SqliteExportDrop.IF_NOT_EXISTS) ? _SqliteDdl._IfNotExists(item.Sql, keyword) : item.Sql);
				await _WriteAsync(writer, _Statement(sql) + "\n").ConfigureAwait(false);
			}

			await _WriteAsync(writer, "-- " + "sqlite:export.header".LookUp("SQLite export of database $NAME", ("NAME", _Database.DisplayName)) + "\n").ConfigureAwait(false);
			await _WriteAsync(writer, "-- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\n\n").ConfigureAwait(false);
			if(_Options.ForeignKeysOff) { await _WriteAsync(writer, "PRAGMA foreign_keys = OFF;\n").ConfigureAwait(false); }
			if(_Options.Transaction) { await _WriteAsync(writer, "BEGIN;\n").ConfigureAwait(false); }
			if(_Options.ForeignKeysOff || _Options.Transaction) { await _WriteAsync(writer, "\n").ConfigureAwait(false); }

			foreach(_SqliteObject i in plan.Tables)
			{
				n.ThrowIfCancellationRequested();
				_Report(progress, i);

				if(structure) { await _CreateAsync(i, "TABLE").ConfigureAwait(false); }
				if(_Options.Data)
				{
					await _WriteRowsAsync(connection, i, writer, n).ConfigureAwait(false);
					if(i.Sequence is long seq)
					{
						string name = _Literal(i.Name);
						await _WriteAsync(writer, "DELETE FROM sqlite_sequence WHERE name = " + name + ";\n" +
												"INSERT INTO sqlite_sequence (name, seq) VALUES (" + name + ", " + seq.ToString(CultureInfo.InvariantCulture) + ");\n").ConfigureAwait(false);
					}
				}
				await _WriteAsync(writer, "\n").ConfigureAwait(false);
			}

			if(structure)
			{
				foreach(_SqliteObject i in plan.Indexes) { await _CreateAsync(i, "INDEX").ConfigureAwait(false); }
				if(plan.Indexes.Count > 0) { await _WriteAsync(writer, "\n").ConfigureAwait(false); }

				foreach(_SqliteObject i in plan.Views)
				{
					n.ThrowIfCancellationRequested();
					_Report(progress, i);
					await _CreateAsync(i, "VIEW").ConfigureAwait(false);
				}
				if(plan.Views.Count > 0) { await _WriteAsync(writer, "\n").ConfigureAwait(false); }

				foreach(_SqliteObject i in plan.Triggers) { await _CreateAsync(i, "TRIGGER").ConfigureAwait(false); }
				if(plan.Triggers.Count > 0) { await _WriteAsync(writer, "\n").ConfigureAwait(false); }
			}

			if(_Options.Transaction) { await _WriteAsync(writer, "COMMIT;\n").ConfigureAwait(false); }
			if(_Options.ForeignKeysOff) { await _WriteAsync(writer, "PRAGMA foreign_keys = ON;\n").ConfigureAwait(false); }
			await writer.FlushAsync(n).ConfigureAwait(false);
		}, cancellationToken);
	}


	/// <summary>Gets the export as an SQL script.</summary>
	/// <param name="progress">Progress that gets a text for each object, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the script; lines end with <c>\n</c>.</returns>
	public async Task<string> GetScriptAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		using StringWriter rval = new(CultureInfo.InvariantCulture) { NewLine = "\n" };
		await WriteScriptAsync(rval, progress, cancellationToken).ConfigureAwait(false);

		return rval.ToString();
	}


	/// <summary>Exports the objects to a new SQLite database file.</summary>
	/// <param name="file">File; an existing file is replaced.</param>
	/// <param name="progress">Progress that gets a text for each object, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <remarks><para>The file is attached to the catalog connection and filled in one transaction. It gets the page size, auto vacuum,
	///          user version and application ID of the database; the encoding is the encoding of the main database.</para>
	///          <para>The structure is always exported. <see cref="SqliteExportOptions.Drop"/>, <see cref="SqliteExportOptions.RowsPerInsert"/>,
	///          <see cref="SqliteExportOptions.Transaction"/> and <see cref="SqliteExportOptions.ForeignKeysOff"/> do not apply. Foreign keys
	///          are switched off while the file is filled. A file that could not be filled completely is deleted.</para>
	///          <para>The file is created empty before it is attached (SQLite treats an empty file as an empty database), because
	///          ATTACH opens it with the flags of the connection, which cannot create files unless the connection may.</para></remarks>
	public async Task ExportDatabaseAsync(string file, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(file);
		file = Path.GetFullPath(file);

		SqliteDatabaseSettings settings = await _Database.GetSettingsAsync(cancellationToken).ConfigureAwait(false);
		File.WriteAllBytes(file, []);

		bool done = false;
		try
		{
			await _Database.Catalog.UseConnectionAsync(async (connection, n) =>
			{
				string target = (_SqliteCopy._Quote(_ALIAS) + ".");

				await SqliteCatalog._ReadAsync(connection, "ATTACH DATABASE @f AS " + _SqliteCopy._Quote(_ALIAS), n, ("@f", file)).ConfigureAwait(false);
				bool foreignKeys = false;
				try
				{
					foreignKeys = await _SqliteCopy._ForeignKeysOffAsync(connection, n).ConfigureAwait(false);

					await SqliteCatalog._ExecuteAsync(connection, null, "PRAGMA " + target + "page_size = " + settings.PageSize.ToString(CultureInfo.InvariantCulture), n).ConfigureAwait(false);
					await SqliteCatalog._ExecuteAsync(connection, null, "PRAGMA " + target + "auto_vacuum = " + settings.AutoVacuum, n).ConfigureAwait(false);
					await SqliteCatalog._ExecuteAsync(connection, null, "PRAGMA " + target + "user_version = " + settings.UserVersion.ToString(CultureInfo.InvariantCulture), n).ConfigureAwait(false);
					await SqliteCatalog._ExecuteAsync(connection, null, "PRAGMA " + target + "application_id = " + settings.ApplicationId.ToString(CultureInfo.InvariantCulture), n).ConfigureAwait(false);

					_SqliteCopyPlan plan = await _ReadPlanAsync(connection, n).ConfigureAwait(false);

					await using DbTransaction transaction = await connection.BeginTransactionAsync(n).ConfigureAwait(false);
					await _SqliteCopy._CopyAsync(connection, transaction, plan, _Database._Schema, _ALIAS, SqliteImportExisting.ERROR, _Options.Data, m => _Report(progress, m), n).ConfigureAwait(false);
					await transaction.CommitAsync(n).ConfigureAwait(false);
				}
				finally
				{
					if(foreignKeys) { await SqliteCatalog._ExecuteAsync(connection, null, "PRAGMA foreign_keys = ON", CancellationToken.None).ConfigureAwait(false); }
					await SqliteCatalog._ExecuteAsync(connection, null, "DETACH DATABASE " + _SqliteCopy._Quote(_ALIAS), CancellationToken.None).ConfigureAwait(false);
				}
			}, cancellationToken).ConfigureAwait(false);
			done = true;
		}
		finally
		{
			if(!done)
			{
				SqliteConnection.ClearAllPools();
				try { File.Delete(file); } catch(IOException) {}
			}
		}
	}
}
