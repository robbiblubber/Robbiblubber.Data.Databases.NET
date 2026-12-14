namespace Robbiblubber.Data.Databases.Oracle;

using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

using global::Oracle.ManagedDataAccess.Client;

using Robbiblubber.Localization;



/// <summary>This class implements the SQL interpreter for Oracle.</summary>
/// <remarks><para><b>Server output.</b> While <see cref="ServerOutput"/> is on, <c>DBMS_OUTPUT</c> is enabled on the connection
///          and its lines are read after each statement, also after a failed one; they are returned as one
///          <see cref="SqlMessage"/> (<see cref="SqlMessageSeverity.NOTICE"/>) before the error, if there is one.</para>
///          <para><b>Compilation errors.</b> Oracle creates stored PL/SQL objects and views with compilation errors without an
///          error. After <c>CREATE</c> and <c>ALTER … COMPILE</c> of procedures, functions, packages, triggers, types and views the
///          interpreter reads <c>ALL_ERRORS</c>: errors are returned as <see cref="OracleCompilationException"/> at the position of
///          the first error in the statement, warnings as messages.</para>
///          <para><b>Error positions.</b> Errors of PL/SQL blocks are located by the line and column of <c>ORA-06550</c>; errors of
///          queries and DML by parsing the statement again with <c>DBMS_SQL</c>, which does not execute it.</para>
///          <para><b>SQL*Plus commands</b> (<see cref="OracleLanguage.SQLPLUS_VERB"/>): <c>EXEC[UTE]</c> runs its call as a PL/SQL
///          block, <c>DESC[RIBE]</c> returns the columns of tables and views (also through synonyms), the arguments of procedures,
///          functions and packages and the attributes of object types, <c>SET SERVEROUTPUT ON|OFF</c> switches
///          <see cref="ServerOutput"/>, <c>SHOW ERRORS [type name]</c> returns the errors of the object last compiled or named,
///          <c>SHOW USER</c> the user, and <c>PROMPT</c> returns its text as a message. <c>REM[ARK]</c> is ignored; all other
///          commands are skipped with a warning.</para>
///          <para>With ODP.NET, values without a fitting .NET type are read as text, for example numbers with more than 28 digits
///          and <c>INTERVAL YEAR TO MONTH</c>; LOBs are read completely. As guest of a generic provider (ODBC), the driver reads
///          the values.</para>
///          <para><b>Other drivers.</b> The Oracle ODBC driver replaces runs of white space with one blank and removes block
///          comments outside of literals. <c>CREATE</c> and <c>ALTER</c> of stored PL/SQL objects and views are therefore sent
///          as <c>EXECUTE IMMEDIATE</c>, so their source is stored as written, and the positions of <c>ORA-06550</c> are mapped
///          from the rewritten text back to the statement. The driver reports no base tables; they are taken from simple queries
///          on one table.</para></remarks>
public sealed class OracleInterpreter: SqlInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Block that enables <c>DBMS_OUTPUT</c> without a size limit.</summary>
	private const string _ENABLE_OUTPUT = "BEGIN DBMS_OUTPUT.ENABLE(NULL); END;";

	/// <summary>Block that disables <c>DBMS_OUTPUT</c>.</summary>
	private const string _DISABLE_OUTPUT = "BEGIN DBMS_OUTPUT.DISABLE; END;";

	/// <summary>Block that reads lines of <c>DBMS_OUTPUT</c>.</summary>
	/// <remarks>It returns up to 32767 bytes (<c>:o</c>); if a line does not fit any more, it is returned in <c>:p</c> and
	///          <c>:m</c> is 1, and the next call starts with it (<c>:f</c>, <c>:i</c>).</remarks>
	private const string _READ_OUTPUT = "DECLARE l VARCHAR2(32767); s INTEGER; o VARCHAR2(32767); " +
										"BEGIN :m := 0; :p := NULL; IF :f = 1 THEN o := SUBSTRB(:i, 1, 32766) || CHR(10); END IF; " +
										"LOOP DBMS_OUTPUT.GET_LINE(l, s); EXIT WHEN s <> 0; " +
										"IF NVL(LENGTHB(o), 0) + NVL(LENGTHB(l), 0) + 1 > 32767 THEN :p := l; :m := 1; EXIT; END IF; " +
										"o := o || l || CHR(10); END LOOP; :o := o; END;";

	/// <summary>Block that parses a statement without executing it and returns the position of its error.</summary>
	private const string _PARSE = "DECLARE c INTEGER := DBMS_SQL.OPEN_CURSOR; BEGIN :p := -1; " +
								  "BEGIN DBMS_SQL.PARSE(c, :t, DBMS_SQL.NATIVE); EXCEPTION WHEN OTHERS THEN :p := DBMS_SQL.LAST_ERROR_POSITION; END; " +
								  "DBMS_SQL.CLOSE_CURSOR(c); END;";

	/// <summary>Expression of the current schema.</summary>
	private const string _CURRENT_SCHEMA = "SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA')";

	/// <summary>Text before the call of <c>EXEC</c> in its block.</summary>
	private const string _EXEC_PREFIX = "BEGIN ";

	/// <summary>Clause that limits statements to one row, for tables that are edited by the values of their rows.</summary>
	private const string _ROW_LIMIT = "AND ROWNUM = 1";

	/// <summary>Prefix of the statement IDs of explained statements in the plan table.</summary>
	private const string _PLAN_PREFIX = "RQOON_";

	/// <summary>Savepoint of statements that are executed for their actual plan in an open transaction.</summary>
	private const string _EXPLAIN_SAVEPOINT = "RQOON_EXPLAIN";

	/// <summary>Query that reads the statistics level of the session and checks the access to the views of actual plans.</summary>
	private const string _ANALYZE_PROBE = "SELECT (SELECT VALUE FROM V$PARAMETER WHERE NAME = 'statistics_level'), " +
										  "(SELECT COUNT(*) FROM V$SQL_PLAN_STATISTICS_ALL WHERE ROWNUM = 0), (SELECT COUNT(*) FROM V$SESSION WHERE ROWNUM = 0) FROM DUAL";

	/// <summary>Query of the cursor of the statement that the session executed last.</summary>
	private const string _PREVIOUS_CURSOR = "SELECT PREV_SQL_ID, PREV_CHILD_NUMBER FROM V$SESSION WHERE SID = SYS_CONTEXT('USERENV', 'SID')";

	/// <summary>Name of the output parameter of the <c>ROWID</c> of a written row.</summary>
	private const string _ROWID_PARAMETER = ":rq_rowid";

	/// <summary>Errors of statements that cannot return the <c>ROWID</c> of the written row: <c>RETURNING</c> is not supported
	///          (ORA-22816), the view has no key-preserved table (ORA-01445).</summary>
	private static readonly string[] _NoRowIdErrors = ["ORA-22816", "ORA-01445"];

	/// <summary>Statement that sets the statistics level of the session; followed by the level.</summary>
	private const string _SET_STATISTICS_LEVEL = "ALTER SESSION SET STATISTICS_LEVEL = ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of the position of a PL/SQL error (<c>ORA-06550: line 2, column 3:</c>).</summary>
	/// <remarks>The words depend on the language of the session (<c>ORA-06550: Zeile 2, Spalte 3:</c> in German), so the pattern
	///          takes the first two numbers after the error code.</remarks>
	private static readonly Regex _PlSqlPositionPattern = new(@"ORA-06550:[^\d\r\n]*?(?<line>\d+)[^\d\r\n]+?(?<column>\d+)", RegexOptions.CultureInvariant);

	/// <summary>Pattern of the start of a query of a table without key (<c>SELECT ROWID, table.* FROM</c>).</summary>
	private static readonly Regex _RowIdQueryPattern = new(@"^\s*SELECT\s+ROWID\s*,\s*(?:[^\s,]+\.)?\*\s+(?=FROM\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>Types of objects that <c>SHOW ERRORS</c> accepts, longest first.</summary>
	private static readonly string[] _ErrorTypes = ["PACKAGE BODY", "TYPE BODY", "JAVA SOURCE", "JAVA CLASS", "PROCEDURE", "FUNCTION", "PACKAGE", "TRIGGER",
													"TYPE", "VIEW", "LIBRARY", "DIMENSION"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Statement whose command executes another text, with that text and the position in the statement where its
	///          position <see cref="_EXEC_PREFIX"/> length starts; -1 if positions cannot be mapped back.</summary>
	private (SqlStatement Statement, string Text, int Offset)? _Substitute;

	/// <summary>Server output as switched with <c>SET SERVEROUTPUT</c>; NULL for the setting of the provider.</summary>
	private bool? _ServerOutput;

	/// <summary>Connection on which <c>DBMS_OUTPUT</c> has been enabled.</summary>
	private DbConnection? _OutputConnection;

	/// <summary>Object compiled last, for <c>SHOW ERRORS</c>.</summary>
	private _CompiledObject? _LastCompiled;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	public OracleInterpreter(IDbProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if the output of <c>DBMS_OUTPUT</c> is returned.</summary>
	/// <remarks>Defaults to <see cref="OracleProvider.ServerOutput"/>; <c>SET SERVEROUTPUT ON|OFF</c> sets it.</remarks>
	public bool ServerOutput
	{
		get { return (_ServerOutput ?? ((Provider as OracleProvider)?.ServerOutput ?? true)); }
		set { _ServerOutput = value; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the position of a line and column in a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="start">Position where line 1 starts.</param>
	/// <param name="line">Line, starting with 1.</param>
	/// <param name="column">Column, starting with 1; on line 1 counted from <paramref name="start"/>.</param>
	/// <returns>Returns the position, NULL if the text has no such line.</returns>
	internal static int? _GetPosition(string text, int start, int line, int column)
	{
		if((line < 1) || (column < 1) || (start < 0) || (start > text.Length)) { return null; }

		int rval = start;
		for(int i = 1; i < line; i++)
		{
			int n = text.IndexOf('\n', rval);
			if(n < 0) { return null; }
			rval = n + 1;
		}
		return Math.Min(rval + column - 1, Math.Max(text.Length - 1, 0));
	}


	/// <summary>Gets the position of a character from the position of its byte in the UTF-8 encoding of a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="offset">Byte offset.</param>
	/// <returns>Returns the position of the character.</returns>
	internal static int _GetCharPosition(string text, int offset)
	{
		int bytes = 0;
		for(int i = 0; i < text.Length; i++)
		{
			if(bytes >= offset) { return i; }

			if(char.IsHighSurrogate(text[i]) && ((i + 1) < text.Length) && char.IsLowSurrogate(text[i + 1]))
			{
				bytes += 4;
				i++;
			}
			else { bytes += Encoding.UTF8.GetByteCount(text.AsSpan(i, 1)); }
		}
		return Math.Max(text.Length - 1, 0);
	}


	/// <summary>Gets the position of a PL/SQL error (<c>ORA-06550</c>) in the text that has been executed.</summary>
	/// <param name="exception">Exception.</param>
	/// <param name="text">Executed text.</param>
	/// <param name="rewritten">Determines if the driver has rewritten the text before it sent it (see
	///                         <see cref="_GetDriverText(string)"/>); the line and column then refer to the rewritten text.</param>
	/// <returns>Returns the position, NULL if the exception names none.</returns>
	internal static int? _GetPlSqlPosition(Exception exception, string text, bool rewritten = false)
	{
		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			Match m = _PlSqlPositionPattern.Match(i.Message);
			if(m.Success)
			{
				int line = int.Parse(m.Groups["line"].Value, CultureInfo.InvariantCulture), column = int.Parse(m.Groups["column"].Value, CultureInfo.InvariantCulture);
				if(!rewritten) { return _GetPosition(text, 0, line, column); }

				(string sent, int[] map) = _GetDriverText(text);
				return (((_GetPosition(sent, 0, line, column) is int p) && (p < map.Length)) ? map[p] : null);
			}
		}
		return null;
	}


	/// <summary>Gets the text that the Oracle ODBC driver sends for a text.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text as sent and, for each of its characters, the position in <paramref name="text"/>.</returns>
	/// <remarks>Outside of literals and quoted names, the driver replaces each run of blanks, tabs, carriage returns and block
	///          comments with one blank; line breaks and line comments stay. A block comment ends at the first <c>*/</c> after
	///          its third character, so <c>/**/</c> does not end where it seems to.</remarks>
	internal static (string Text, int[] Map) _GetDriverText(string text)
	{
		StringBuilder rval = new(text.Length);
		List<int> map = new(text.Length);
		bool blank = false;

		for(int i = 0; i < text.Length; )
		{
			char c = text[i];
			if(c is '\'' or '"')
			{
				int end = (i + 1);
				while(end < text.Length)
				{
					if(text[end] == c)
					{
						if((c == '\'') && ((end + 1) < text.Length) && (text[end + 1] == '\'')) { end += 2; continue; }
						break;
					}
					end++;
				}
				end = Math.Min(end, text.Length - 1);
				for(int n = i; n <= end; n++)
				{
					rval.Append(text[n]);
					map.Add(n);
				}
				i = (end + 1);
				blank = false;
				continue;
			}

			int next = (i + 1);
			if((c == '/') && (next < text.Length) && (text[next] == '*'))
			{
				int end = text.IndexOf("*/", Math.Min(i + 3, text.Length), StringComparison.Ordinal);
				next = ((end < 0) ? text.Length : (end + 2));
			}
			else if(c is not (' ' or '\t' or '\r'))
			{
				rval.Append(c);
				map.Add(i);
				i = next;
				blank = false;
				continue;
			}

			if(!blank)
			{
				rval.Append(' ');
				map.Add(i);
				blank = true;
			}
			i = next;
		}
		return (rval.ToString(), map.ToArray());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a text as SQL literal.</summary>
	/// <param name="text">Text, NULL for <c>NULL</c>.</param>
	/// <returns>Returns the literal.</returns>
	private static string _Literal(string? text)
	{
		return ((text is null) ? "NULL" : ("'" + text.Replace("'", "''", StringComparison.Ordinal) + "'"));
	}


	/// <summary>Gets the condition on the owner of an object.</summary>
	/// <param name="column">Column.</param>
	/// <param name="owner">Owner, NULL for the current schema.</param>
	/// <returns>Returns the condition.</returns>
	private static string _OwnerCondition(string column, string? owner)
	{
		return (column + " = " + ((owner is null) ? _CURRENT_SCHEMA : _Literal(owner)));
	}


	/// <summary>Gets the query of the errors of an object.</summary>
	/// <param name="obj">Object.</param>
	/// <returns>Returns the query of type, line, position, attribute and text.</returns>
	private static string _GetErrorQuery(_CompiledObject obj)
	{
		return ("SELECT type, line, position, attribute, text FROM all_errors WHERE " + _OwnerCondition("owner", obj.Owner) + " AND name = " + _Literal(obj.Name) +
				" AND type IN (" + string.Join(", ", obj.Types.Select(_Literal)) + ") ORDER BY type, sequence");
	}


	/// <summary>Gets the text of an object for messages.</summary>
	/// <param name="obj">Object.</param>
	/// <returns>Returns the text, for example <c>PACKAGE BODY HR.EMP_PKG</c>.</returns>
	private static string _GetObjectText(_CompiledObject obj)
	{
		return (obj.Types[0] + " " + ((obj.Owner is null) ? obj.Name : (obj.Owner + "." + obj.Name)));
	}


	/// <summary>Creates a message for a skipped SQL*Plus command.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="command">Command.</param>
	/// <returns>Returns the message.</returns>
	private static SqlMessage _Skipped(SqlStatement statement, string command)
	{
		return new SqlMessage(statement, SqlMessageSeverity.WARNING, "oracle:sqlplus.skipped".LookUp("The SQL*Plus command $command is not supported and has been skipped.", ("command", command)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a parameter to a command.</summary>
	/// <param name="command">Command.</param>
	/// <param name="name">Name, with <c>:</c>.</param>
	/// <param name="type">Type.</param>
	/// <param name="direction">Direction.</param>
	/// <param name="value">Value.</param>
	/// <returns>Returns the parameter.</returns>
	private static DbParameter _AddParameter(DbCommand command, string name, DbType type, ParameterDirection direction, object? value = null)
	{
		DbParameter rval = command.CreateParameter();
		rval.ParameterName = name;
		rval.DbType = type;
		rval.Direction = direction;
		if(type == DbType.String) { rval.Size = 32767; }
		rval.Value = (value ?? DBNull.Value);
		command.Parameters.Add(rval);
		return rval;
	}


	/// <summary>Executes a command without results on the thread pool.</summary>
	/// <param name="command">Command.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the command has been executed.</returns>
	private async Task _RunAsync(DbCommand command, CancellationToken cancellationToken)
	{
		using CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { _CancelCommand(command); } catch(Exception) {}
		});
		await Task.Run(() => command.ExecuteNonQueryAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Executes a query without bind variables of the client.</summary>
	/// <param name="sql">Query.</param>
	/// <param name="maxRows">Maximum number of rows.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows; <see cref="DBNull"/> is returned as NULL.</returns>
	private async Task<IReadOnlyList<object?[]>> _ReadAsync(string sql, int maxRows, CancellationToken cancellationToken)
	{
		return (await _QueryAsync(sql, maxRows, cancellationToken).ConfigureAwait(false)).Rows;
	}


	/// <summary>Enables <c>DBMS_OUTPUT</c> on the connection if <see cref="ServerOutput"/> is on and it has not been enabled yet.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the output has been enabled.</returns>
	/// <remarks>If the output cannot be enabled, statements are executed without it.</remarks>
	private async Task _EnableOutputAsync(CancellationToken cancellationToken)
	{
		if((!ServerOutput) || ReferenceEquals(_OutputConnection, Provider.Connection)) { return; }

		try
		{
			await using DbCommand cmd = _CreateCommand(_ENABLE_OUTPUT, []);
			await _RunAsync(cmd, cancellationToken).ConfigureAwait(false);
			_OutputConnection = Provider.Connection;
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { _OutputConnection = null; }
	}


	/// <summary>Disables <c>DBMS_OUTPUT</c> on the connection if it has been enabled.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the output has been disabled.</returns>
	private async Task _DisableOutputAsync(CancellationToken cancellationToken)
	{
		if(!ReferenceEquals(_OutputConnection, Provider.Connection)) { return; }

		_OutputConnection = null;
		await using DbCommand cmd = _CreateCommand(_DISABLE_OUTPUT, []);
		await _RunAsync(cmd, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Reads the lines of <c>DBMS_OUTPUT</c>.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the lines, separated by line breaks; NULL if there are none or the output is off.</returns>
	private async Task<string?> _ReadOutputAsync(CancellationToken cancellationToken)
	{
		if((!ServerOutput) || (!ReferenceEquals(_OutputConnection, Provider.Connection))) { return null; }

		StringBuilder rval = new();
		string? pending = null;
		bool more = false;
		try
		{
			do
			{
				await using DbCommand cmd = _CreateCommand(_READ_OUTPUT, []);
				DbParameter m = _AddParameter(cmd, ":m", DbType.Int32, ParameterDirection.Output);
				DbParameter p = _AddParameter(cmd, ":p", DbType.String, ParameterDirection.Output);
				_AddParameter(cmd, ":f", DbType.Int32, ParameterDirection.Input, (more ? 1 : 0));
				_AddParameter(cmd, ":i", DbType.String, ParameterDirection.Input, pending);
				DbParameter o = _AddParameter(cmd, ":o", DbType.String, ParameterDirection.Output);

				await _RunAsync(cmd, cancellationToken).ConfigureAwait(false);

				rval.Append(Convert.ToString(o.Value, CultureInfo.InvariantCulture));
				more = (Convert.ToInt32((m.Value is DBNull) ? 0 : m.Value, CultureInfo.InvariantCulture) == 1);
				pending = ((p.Value is string s) ? s : string.Empty);
			}
			while(more);
		}
		catch(Exception ex) when (ex is not OperationCanceledException)
		{
			if(rval.Length == 0) { return null; }
		}

		string text = rval.ToString().Replace("\r\n", "\n", StringComparison.Ordinal);
		if(text.EndsWith('\n')) { text = text[..^1]; }
		return ((rval.Length == 0) ? null : text);
	}


	/// <summary>Gets the position of an error in a statement.</summary>
	/// <param name="exception">Exception.</param>
	/// <param name="statement">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the position, NULL if it is unknown.</returns>
	/// <remarks>Queries and DML are parsed again with <c>DBMS_SQL</c>, if the error does not name its position.</remarks>
	private async Task<int?> _GetErrorPositionAsync(Exception exception, SqlStatement statement, CancellationToken cancellationToken)
	{
		int? rval = _GetErrorPosition(exception, statement);
		if((rval is not null) || (statement.Kind is not (SqlStatementKind.QUERY or SqlStatementKind.DML)) || (exception is not DbException) ||
		   ((_Substitute is { } s) && ReferenceEquals(s.Statement, statement)))
		{
			return rval;
		}

		try
		{
			await using DbCommand cmd = _CreateCommand(_PARSE, []);
			DbParameter p = _AddParameter(cmd, ":p", DbType.Int32, ParameterDirection.Output);
			_AddParameter(cmd, ":t", DbType.String, ParameterDirection.Input, statement.Text);
			await _RunAsync(cmd, cancellationToken).ConfigureAwait(false);

			int offset = Convert.ToInt32((p.Value is DBNull) ? -1 : p.Value, CultureInfo.InvariantCulture);
			return ((offset < 0) ? null : _GetCharPosition(statement.Text, offset));
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { return null; }
	}


	/// <summary>Reads the compilation errors of an object.</summary>
	/// <param name="obj">Object.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the errors and warnings.</returns>
	private async Task<IReadOnlyList<OracleCompilationError>> _ReadErrorsAsync(_CompiledObject obj, CancellationToken cancellationToken)
	{
		return (await _ReadAsync(_GetErrorQuery(obj), 1000, cancellationToken).ConfigureAwait(false))
			   .Select(m => new OracleCompilationError((string) m[0]!, Convert.ToInt32(m[1], CultureInfo.InvariantCulture), Convert.ToInt32(m[2], CultureInfo.InvariantCulture),
													   Convert.ToString(m[4], CultureInfo.InvariantCulture)!.TrimEnd(),
													   string.Equals(m[3] as string, "WARNING", StringComparison.OrdinalIgnoreCase))).ToList();
	}


	/// <summary>Executes a statement and returns its server output and its compilation errors.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _ExecuteCoreAsync(SqlStatement statement, SqlExecutionOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		await _EnableOutputAsync(cancellationToken).ConfigureAwait(false);

		Exception? error = null;
		await using(IAsyncEnumerator<SqlResult> e = base._ExecuteStatementAsync(statement, options, cancellationToken).GetAsyncEnumerator(cancellationToken))
		{
			while(true)
			{
				try
				{
					if(!await e.MoveNextAsync().ConfigureAwait(false)) { break; }
				}
				catch(Exception ex) when (!cancellationToken.IsCancellationRequested)
				{
					error = ex;
					break;
				}
				yield return e.Current;
			}
		}

		if(await _ReadOutputAsync(cancellationToken).ConfigureAwait(false) is string output) { yield return new SqlMessage(statement, SqlMessageSeverity.NOTICE, output); }

		if(error is not null)
		{
			yield return new SqlError(statement, error, await _GetErrorPositionAsync(error, statement, cancellationToken).ConfigureAwait(false));
			yield break;
		}

		if((statement.Kind != SqlStatementKind.DDL) || (OracleLanguage.Instance._GetCompiledObject(statement.Text) is not _CompiledObject obj)) { yield break; }

		_LastCompiled = obj;
		IReadOnlyList<OracleCompilationError> errors;
		try { errors = await _ReadErrorsAsync(obj, cancellationToken).ConfigureAwait(false); }
		catch(Exception ex) when (ex is not OperationCanceledException) { yield break; }

		foreach(OracleCompilationError i in errors.Where(m => m.IsWarning))
		{
			yield return new SqlMessage(statement, SqlMessageSeverity.WARNING, i.ToString());
		}

		List<OracleCompilationError> failures = errors.Where(m => !m.IsWarning).ToList();
		if(failures.Count == 0) { yield break; }

		string message = ((!statement.Verb.Equals("CREATE", StringComparison.OrdinalIgnoreCase)) ? "oracle:compile.errors.altered".LookUp("$object has been compiled with errors:", ("object", _GetObjectText(obj)))
											   : "oracle:compile.errors.created".LookUp("$object has been created with compilation errors:", ("object", _GetObjectText(obj))));
		message += "\n" + string.Join("\n", failures.Select(m => m.ToString()));

		OracleCompilationError first = failures[0];
		int? position = ((obj.Offset is int offset) ? _GetPosition(statement.Text, offset, first.Line, first.Column) : null);
		yield return new SqlError(statement, new OracleCompilationException(message, obj.Owner, obj.Name, failures), position);
	}


	/// <summary>Reads a plan from a plan table.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="table">Plan table.</param>
	/// <param name="id">Statement ID, NULL for plans without one.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the latest plan with the ID; a plan without nodes if there is none.</returns>
	private async Task<SqlPlan> _ReadPlanAsync(SqlStatement statement, string table, string? id, CancellationToken cancellationToken)
	{
		string? schema = await _GetCurrentSchemaAsync(cancellationToken).ConfigureAwait(false);
		IReadOnlyList<object?[]> rows = await _ReadAsync(_OraclePlan._GetQuery(table, id), int.MaxValue, cancellationToken).ConfigureAwait(false);
		return new SqlPlan(statement, _OraclePlan._Build(rows, schema));
	}


	/// <summary>Gets the current schema.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the schema, NULL if it cannot be read.</returns>
	private async Task<string?> _GetCurrentSchemaAsync(CancellationToken cancellationToken)
	{
		try
		{
			return OracleCatalog._String((await _QueryAsync("SELECT " + _CURRENT_SCHEMA + " FROM DUAL", 1, cancellationToken).ConfigureAwait(false)).Rows[0][0]);
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { return null; }
	}


	/// <summary>Executes a statement without bind variables of the client, in a transaction.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="transaction">Transaction, NULL for the transaction of the provider.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statement has been executed.</returns>
	private async Task _RunAsync(string sql, DbTransaction? transaction, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = _CreateCommand(sql, []);
		if(transaction is not null) { cmd.Transaction = transaction; }
		await _RunAsync(cmd, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Executes a statement for its actual plan and reads the plan from <c>V$SQL_PLAN_STATISTICS_ALL</c>.</summary>
	/// <param name="statement">Query or DML statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the plan; NULL and a notice if the actual plan cannot be read, for example without access to the views.</returns>
	/// <remarks><para>The statement is executed with <c>STATISTICS_LEVEL = ALL</c>; its rows are read and discarded. In an open
	///          transaction, it is executed in a savepoint, otherwise in a transaction of its own; both are rolled back
	///          afterwards. The statistics level of the session is restored.</para>
	///          <para>The cursor of the statement is the previous cursor of the session (<c>V$SESSION.PREV_SQL_ID</c>), read
	///          right after the statement.</para></remarks>
	/// <exception cref="DbException">Thrown when the statement fails.</exception>
	private async Task<(SqlPlan? Plan, string? Notice)> _AnalyzeStatementAsync(SqlStatement statement, CancellationToken cancellationToken)
	{
		string level;
		try
		{
			IReadOnlyList<object?[]> probe = await _ReadAsync(_ANALYZE_PROBE, 1, cancellationToken).ConfigureAwait(false);
			level = (OracleCatalog._String(probe[0][0]) ?? string.Empty).Trim().ToUpperInvariant();
		}
		catch(Exception ex) when (ex is not OperationCanceledException)
		{
			return (null, "oracle:explain.analyze.noaccess".LookUp("The actual plan needs access to V$SESSION, V$PARAMETER and V$SQL_PLAN_STATISTICS_ALL, for example by SELECT_CATALOG_ROLE. The estimated plan is shown."));
		}
		if(level is not ("BASIC" or "TYPICAL" or "ALL")) { level = "TYPICAL"; }

		bool altered = false, savepoint = (Provider.Transaction is not null);
		DbTransaction? own = null;
		string? sqlId = null;
		long child = 0;
		try
		{
			if(level != "ALL")
			{
				await _RunAsync(_SET_STATISTICS_LEVEL + "ALL", null, cancellationToken).ConfigureAwait(false);
				altered = true;
			}

			if(savepoint) { await _RunAsync("SAVEPOINT " + _EXPLAIN_SAVEPOINT, null, cancellationToken).ConfigureAwait(false); }
			else { own = await Provider.Connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false); }
			try
			{
				await using(DbCommand cmd = _CreateCommand(statement))
				{
					if(own is not null) { cmd.Transaction = own; }
					_BindVariables(cmd);
					using CancellationTokenRegistration reg = cancellationToken.Register(() =>
					{
						try { _CancelCommand(cmd); } catch(Exception) {}
					});

					await using DbDataReader reader = await Task.Run(() => cmd.ExecuteReaderAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
					do
					{
						while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) {}
					}
					while(await reader.NextResultAsync(cancellationToken).ConfigureAwait(false));
				}

				await using(DbCommand cmd = _CreateCommand(_PREVIOUS_CURSOR, []))
				{
					if(own is not null) { cmd.Transaction = own; }
					await using DbDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
					if(await reader.ReadAsync(cancellationToken).ConfigureAwait(false) && (!reader.IsDBNull(0)))
					{
						sqlId = reader.GetValue(0).ToString();
						child = (reader.IsDBNull(1) ? 0 : Convert.ToInt64(reader.GetValue(1), CultureInfo.InvariantCulture));
					}
				}
			}
			finally
			{
				if(savepoint)
				{
					try { await _RunAsync("ROLLBACK TO SAVEPOINT " + _EXPLAIN_SAVEPOINT, null, CancellationToken.None).ConfigureAwait(false); } catch(Exception) {}
				}
				if(own is not null)
				{
					try { await own.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch(Exception) {}
					await own.DisposeAsync().ConfigureAwait(false);
				}
			}
		}
		finally
		{
			if(altered)
			{
				try { await _RunAsync(_SET_STATISTICS_LEVEL + level, null, CancellationToken.None).ConfigureAwait(false); } catch(Exception) {}
			}
		}

		IReadOnlyList<object?[]> rows = [];
		if(sqlId is not null)
		{
			try { rows = await _ReadAsync(_OraclePlan._GetActualQuery(sqlId, child), int.MaxValue, cancellationToken).ConfigureAwait(false); }
			catch(Exception ex) when (ex is not OperationCanceledException) {}
		}
		if(rows.Count == 0)
		{
			return (null, "oracle:explain.analyze.nocursor".LookUp("The actual plan of the statement could not be found. The estimated plan is shown."));
		}

		string? schema = await _GetCurrentSchemaAsync(cancellationToken).ConfigureAwait(false);
		return (new SqlPlan(statement, _OraclePlan._Build(rows, schema, sqlId)), null);
	}


	/// <summary>Executes a SQL*Plus command.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _ExecuteSqlPlusAsync(SqlStatement statement, SqlExecutionOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		(string command, string args) = OracleLanguage._ParseSqlPlusCommand(statement.Text);

		switch(command)
		{
			case "EXEC":
			case "EXECUTE":
				if(args.Length == 0) { throw new InvalidOperationException("oracle:sqlplus.exec.empty".LookUp("EXEC needs a call, for example EXEC my_procedure(1).")); }

				await foreach(SqlResult i in _ExecuteSubstituteAsync(statement, (_EXEC_PREFIX + args + "; END;"), statement.Text.IndexOf(args, StringComparison.Ordinal), options, cancellationToken)
											 .WithCancellation(cancellationToken).ConfigureAwait(false))
				{
					yield return i;
				}
				yield break;
			case "DESC":
			case "DESCRIBE":
				string query = await _GetDescribeQueryAsync(args, cancellationToken).ConfigureAwait(false);
				await foreach(SqlResult i in _ExecuteSubstituteAsync(statement, query, -1, options, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
				{
					yield return i;
				}
				yield break;
			case "SET":
				string[] words = args.Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries);
				if((words.Length == 0) || (!words[0].StartsWith("SERVEROUT", StringComparison.OrdinalIgnoreCase)))
				{
					yield return _Skipped(statement, ("SET " + ((words.Length > 0) ? words[0].ToUpperInvariant() : string.Empty)).Trim());
					yield break;
				}
				if((words.Length < 2) || (!(words[1].Equals("ON", StringComparison.OrdinalIgnoreCase) || words[1].Equals("OFF", StringComparison.OrdinalIgnoreCase))))
				{
					throw new InvalidOperationException("oracle:sqlplus.serveroutput.usage".LookUp("Use SET SERVEROUTPUT ON or SET SERVEROUTPUT OFF."));
				}
				ServerOutput = words[1].Equals("ON", StringComparison.OrdinalIgnoreCase);
				if(ServerOutput) { await _EnableOutputAsync(cancellationToken).ConfigureAwait(false); }
				else { await _DisableOutputAsync(cancellationToken).ConfigureAwait(false); }
				yield break;
			case "SHO":
			case "SHOW":
				await foreach(SqlResult i in _ShowAsync(statement, args, options, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
				{
					yield return i;
				}
				yield break;
			case "PRO":
			case "PROMPT":
				yield return new SqlMessage(statement, SqlMessageSeverity.INFO, args);
				yield break;
			case "REM":
			case "REMARK":
				yield break;
			default:
				yield return _Skipped(statement, command);
				yield break;
		}
	}


	/// <summary>Executes a statement with the text of another command.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="text">Text that is executed.</param>
	/// <param name="offset">Position in the statement that corresponds to the position after <see cref="_EXEC_PREFIX"/> in the
	///                      text; -1 if positions cannot be mapped.</param>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _ExecuteSubstituteAsync(SqlStatement statement, string text, int offset, SqlExecutionOptions options,
																	  [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		_Substitute = (statement, text, offset);
		try
		{
			await foreach(SqlResult i in _ExecuteCoreAsync(statement, options, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
			{
				yield return i;
			}
		}
		finally { _Substitute = null; }
	}


	/// <summary>Executes <c>SHOW</c>.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="args">Arguments.</param>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _ShowAsync(SqlStatement statement, string args, SqlExecutionOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		string[] words = args.Split((char[]?) null, 2, StringSplitOptions.RemoveEmptyEntries);
		string what = ((words.Length > 0) ? words[0].ToUpperInvariant() : string.Empty);

		if(what == "USER")
		{
			IReadOnlyList<object?[]> rows = await _ReadAsync("SELECT USER FROM DUAL", 1, cancellationToken).ConfigureAwait(false);
			yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "USER is \"" + Convert.ToString(rows[0][0], CultureInfo.InvariantCulture) + "\"");
			yield break;
		}
		if(what is not ("ERR" or "ERRORS" or "ERROR"))
		{
			yield return _Skipped(statement, ("SHOW " + what).Trim());
			yield break;
		}

		_CompiledObject? obj = _LastCompiled;
		if(words.Length > 1)
		{
			string rest = words[1].Trim();
			string? type = _ErrorTypes.FirstOrDefault(m => rest.StartsWith(m + " ", StringComparison.OrdinalIgnoreCase));
			if((type is null) || (OracleLanguage.Instance._SplitName(rest[type.Length..]) is not { } name))
			{
				throw new InvalidOperationException("oracle:sqlplus.showerrors.usage".LookUp("Use SHOW ERRORS or SHOW ERRORS type [schema.]name, for example SHOW ERRORS PACKAGE BODY my_package."));
			}
			obj = new _CompiledObject([type], name.Owner, name.Name, null);
		}
		if(obj is null)
		{
			yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "oracle:sqlplus.showerrors.none".LookUp("No errors."));
			yield break;
		}

		string where = (_OwnerCondition("owner", obj.Owner) + " AND name = " + _Literal(obj.Name) + " AND type IN (" + string.Join(", ", obj.Types.Select(_Literal)) + ")");
		if((await _ReadAsync("SELECT 1 FROM all_errors WHERE " + where + " FETCH FIRST 1 ROWS ONLY", 1, cancellationToken).ConfigureAwait(false)).Count == 0)
		{
			yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "oracle:sqlplus.showerrors.noneof".LookUp("No errors for $object.", ("object", _GetObjectText(obj))));
			yield break;
		}

		string query = ("SELECT type AS \"TYPE\", TO_CHAR(line) || '/' || TO_CHAR(position) AS \"LINE/COL\", attribute AS \"ATTRIBUTE\", text AS \"ERROR\" FROM all_errors WHERE " +
						where + " ORDER BY type, sequence");
		await foreach(SqlResult i in _ExecuteSubstituteAsync(statement, query, -1, options, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			yield return i;
		}
	}


	/// <summary>Gets the query that <c>DESC</c> executes.</summary>
	/// <param name="args">Name of the object.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the query of the columns, arguments or attributes of the object.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the object does not exist.</exception>
	private async Task<string> _GetDescribeQueryAsync(string args, CancellationToken cancellationToken)
	{
		if(OracleLanguage.Instance._SplitName(args) is not { } split)
		{
			throw new InvalidOperationException("oracle:sqlplus.desc.usage".LookUp("Use DESC [schema.]name, for example DESC employees."));
		}
		(string? owner, string name) = split;

		string? type = null;
		for(int n = 0; n < 8; n++)
		{
			string sql = ("SELECT owner, object_name, object_type FROM (SELECT o.owner, o.object_name, o.object_type, 1 r FROM all_objects o WHERE " +
						  _OwnerCondition("o.owner", owner) + " AND o.object_name = " + _Literal(name) +
						  " AND o.object_type IN ('TABLE', 'VIEW', 'MATERIALIZED VIEW', 'PROCEDURE', 'FUNCTION', 'PACKAGE', 'TYPE') " +
						  "UNION ALL SELECT s.table_owner, s.table_name, 'SYNONYM', 2 FROM all_synonyms s WHERE (" + _OwnerCondition("s.owner", owner) +
						  ((owner is null) ? " OR s.owner = 'PUBLIC'" : string.Empty) + ") AND s.synonym_name = " + _Literal(name) + " AND s.db_link IS NULL) " +
						  "ORDER BY r FETCH FIRST 1 ROWS ONLY");
			IReadOnlyList<object?[]> rows = await _ReadAsync(sql, 1, cancellationToken).ConfigureAwait(false);
			if(rows.Count == 0) { break; }

			owner = (string) rows[0][0]!;
			name = (string) rows[0][1]!;
			type = (string) rows[0][2]!;
			if(type != "SYNONYM") { break; }
			type = null;
		}

		switch(type)
		{
			case "TABLE":
			case "VIEW":
			case "MATERIALIZED VIEW":
				return ("SELECT c.column_name AS \"Name\", DECODE(c.nullable, 'N', 'NOT NULL') AS \"Null?\", " +
						"CASE WHEN c.data_type_owner IS NOT NULL THEN c.data_type_owner || '.' || c.data_type " +
						"WHEN c.data_type IN ('VARCHAR2', 'NVARCHAR2', 'CHAR', 'NCHAR') THEN c.data_type || '(' || c.char_length || " +
						"CASE WHEN c.char_used = 'C' AND c.data_type IN ('VARCHAR2', 'CHAR') THEN ' CHAR' END || ')' " +
						"WHEN c.data_type = 'NUMBER' AND c.data_precision IS NOT NULL THEN 'NUMBER(' || c.data_precision || CASE WHEN c.data_scale <> 0 THEN ',' || c.data_scale END || ')' " +
						"WHEN c.data_type = 'NUMBER' AND c.data_scale = 0 THEN 'NUMBER(38)' " +
						"WHEN c.data_type IN ('RAW', 'UROWID') THEN c.data_type || '(' || c.data_length || ')' " +
						"WHEN c.data_type = 'FLOAT' THEN 'FLOAT(' || c.data_precision || ')' ELSE c.data_type END AS \"Type\" " +
						"FROM all_tab_columns c WHERE c.owner = " + _Literal(owner) + " AND c.table_name = " + _Literal(name) + " ORDER BY c.column_id");
			case "PROCEDURE":
			case "FUNCTION":
			case "PACKAGE":
				return ("SELECT NVL(p.procedure_name, p.object_name) AS \"Member\", p.overload AS \"Overload\", " +
						"CASE WHEN a.position = 0 THEN '(RETURN)' ELSE a.argument_name END AS \"Argument\", " +
						"COALESCE(CASE WHEN a.type_name IS NOT NULL THEN a.type_owner || '.' || a.type_name || NVL2(a.type_subname, '.' || a.type_subname, NULL) END, " +
						"a.pls_type, a.data_type) AS \"Type\", CASE WHEN a.position > 0 THEN a.in_out END AS \"In/Out\", " +
						"CASE WHEN a.defaulted = 'Y' THEN 'DEFAULT' END AS \"Default?\" FROM all_procedures p " +
						"LEFT JOIN all_arguments a ON a.object_id = p.object_id AND a.subprogram_id = p.subprogram_id AND a.data_level = 0 " +
						"AND (a.argument_name IS NOT NULL OR a.position = 0) WHERE p.owner = " + _Literal(owner) + " AND p.object_name = " + _Literal(name) +
						((type == "PACKAGE") ? " AND p.procedure_name IS NOT NULL" : " AND p.procedure_name IS NULL") +
						" ORDER BY p.subprogram_id, a.sequence");
			case "TYPE":
				return ("SELECT a.attr_name AS \"Name\", CASE WHEN a.attr_type_owner IS NOT NULL THEN a.attr_type_owner || '.' END || a.attr_type_name || " +
						"CASE WHEN a.length IS NOT NULL THEN '(' || a.length || ')' WHEN a.precision IS NOT NULL THEN '(' || a.precision || " +
						"CASE WHEN NVL(a.scale, 0) <> 0 THEN ',' || a.scale END || ')' END AS \"Type\" " +
						"FROM all_type_attrs a WHERE a.owner = " + _Literal(owner) + " AND a.type_name = " + _Literal(name) + " ORDER BY a.attr_no");
		}
		throw new InvalidOperationException("oracle:sqlplus.desc.notfound".LookUp("Object $name does not exist.", ("name", args.Trim())));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlInterpreter                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks><para>With ODP.NET, the command reads values without a fitting .NET type as text (see <see cref="OracleInterpreter"/>).
	///          For <c>EXEC</c>, <c>DESC</c> and <c>SHOW ERRORS</c>, the command executes the block or query of the command.</para>
	///          <para>With other drivers, <c>CREATE</c> and <c>ALTER</c> of stored PL/SQL objects and views are executed with
	///          <c>EXECUTE IMMEDIATE</c>, so the driver does not rewrite their source (see
	///          <see cref="OracleCatalog._GetGuestText(string)"/>).</para></remarks>
	protected override DbCommand _CreateCommand(SqlStatement statement)
	{
		DbCommand rval = base._CreateCommand(statement);
		if((_Substitute is { } s) && ReferenceEquals(s.Statement, statement)) { rval.CommandText = s.Text; }

		if(rval is OracleCommand c) { return new _OracleCommand(c); }
		if((statement.Kind == SqlStatementKind.DDL) && (rval.Parameters.Count == 0)) { rval.CommandText = OracleCatalog._GetGuestText(rval.CommandText); }
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>With ODP.NET, the command reads values like the commands of statements.</remarks>
	protected override DbCommand _CreateCommand(string sql, IReadOnlyList<KeyValuePair<string, object?>> parameters)
	{
		DbCommand rval = base._CreateCommand(sql, parameters);
		return ((rval is OracleCommand c) ? new _OracleCommand(c) : rval);
	}


	/// <inheritdoc/>
	/// <remarks><para>With ODP.NET, <c>INSERT</c> and <c>UPDATE</c> return the <c>ROWID</c> of the written row
	///          (<c>RETURNING ROWID INTO</c>), and the row is read again by it right away, in the same transaction. So the keys
	///          and values that the database generates, for example of identities, defaults, sequences in triggers and virtual
	///          columns, are shown after the apply, also for tables with key and rows inserted without it.</para>
	///          <para>Statements that cannot return the <c>ROWID</c> (ORA-22816, ORA-01445) are executed again without it. With
	///          other drivers, statements are executed as by the base implementation.</para></remarks>
	protected override async Task<(long Count, object?[]? Values, Exception? Error)> _ExecuteEditAsync(SqlEditStatement statement, CancellationToken cancellationToken)
	{
		if((statement.Kind == SqlEditRowState.DELETED) || statement.Returning || (statement.ReturnColumns.Count == 0) || (Provider.Connection is not OracleConnection))
		{
			return await base._ExecuteEditAsync(statement, cancellationToken).ConfigureAwait(false);
		}

		long count;
		string? rowId;
		try
		{
			await using DbCommand cmd = _CreateCommand(statement.Text + " RETURNING ROWID INTO " + _ROWID_PARAMETER, statement.Parameters);
			DbParameter p = _AddParameter(cmd, _ROWID_PARAMETER, DbType.String, ParameterDirection.Output);
			p.Size = 4000;
			using CancellationTokenRegistration reg = cancellationToken.Register(() =>
			{
				try { _CancelCommand(cmd); } catch(Exception) {}
			});

			count = await Task.Run(() => cmd.ExecuteNonQueryAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
			rowId = ((p.Value is null or DBNull) ? null : p.Value.ToString());
		}
		catch(Exception ex) when (!cancellationToken.IsCancellationRequested)
		{
			if(_NoRowIdErrors.Any(m => ex.Message.Contains(m, StringComparison.Ordinal))) { return await base._ExecuteEditAsync(statement, cancellationToken).ConfigureAwait(false); }
			return (0, null, ex);
		}
		if((count != 1) || string.IsNullOrEmpty(rowId)) { return (count, null, null); }

		try
		{
			await using DbCommand cmd = _CreateCommand("SELECT " + string.Join(", ", statement.ReturnColumns) + " FROM " + statement.Table.Name + " WHERE ROWID = " + _ROWID_PARAMETER,
													   [new(_ROWID_PARAMETER, rowId)]);
			await using DbDataReader reader = await Task.Run(() => cmd.ExecuteReaderAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
			if(!await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) { return (count, null, null); }

			object?[] values = new object?[reader.FieldCount];
			reader.GetValues(values!);
			for(int i = 0; i < values.Length; i++)
			{
				if(values[i] is DBNull) { values[i] = null; }
			}
			return (count, values, null);
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { return (count, null, null); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns an <see cref="OracleBulkInsert"/>, which sends the rows with array binding.</remarks>
	protected override SqlBulkInsert _CreateBulkInsert(string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction)
	{
		return new OracleBulkInsert(this, table, columns, options, ownsTransaction);
	}


	/// <inheritdoc/>
	/// <remarks>Executes SQL*Plus commands, returns the server output and reads the compilation errors of stored objects (see
	///          <see cref="OracleInterpreter"/>). <c>SET TRANSACTION</c> outside a transaction begins one, also in auto-commit mode:
	///          Oracle begins transactions implicitly and has no <c>BEGIN</c> for them. After a typed <c>EXPLAIN PLAN … FOR</c>,
	///          the plan is read from its plan table and returned (<see cref="SqlPlan"/>); it stays in the table. After a statement
	///          that may have changed the current schema, the provider reads it again (<see cref="OracleProvider.CurrentSchema"/>).</remarks>
	protected override async IAsyncEnumerable<SqlResult> _ExecuteStatementAsync(SqlStatement statement, SqlExecutionOptions options,
																				[EnumeratorCancellation] CancellationToken cancellationToken)
	{
		if((statement.Kind == SqlStatementKind.TRANSACTION) && (statement.Verb == "SET") && (Provider.Transaction is null))
		{
			await Provider.BeginTransactionAsync(null, cancellationToken).ConfigureAwait(false);
		}

		IAsyncEnumerable<SqlResult> results = (((statement.Kind == SqlStatementKind.OTHER) && (statement.Verb == OracleLanguage.SQLPLUS_VERB))
											   ? _ExecuteSqlPlusAsync(statement, options, cancellationToken) : _ExecuteCoreAsync(statement, options, cancellationToken));

		bool failed = false;
		await foreach(SqlResult i in results.WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			if(i is SqlError) { failed = true; }
			yield return i;
		}
		if(Provider is OracleProvider provider) { await provider._TrackSchemaAsync(Provider.Connection, statement.Text, cancellationToken).ConfigureAwait(false); }

		if(failed || (!statement.Verb.Equals("EXPLAIN", StringComparison.OrdinalIgnoreCase)) || (_OraclePlan._ParseExplain(statement.Text) is not { } explained)) { yield break; }

		SqlPlan? plan = null;
		try { plan = await _ReadPlanAsync(statement, explained.Table, explained.Id, cancellationToken).ConfigureAwait(false); }
		catch(Exception ex) when (ex is not OperationCanceledException) {}
		if(plan is not null) { yield return plan; }
	}


	/// <inheritdoc/>
	/// <remarks><para>Explains the statement with <c>EXPLAIN PLAN</c> into <c>PLAN_TABLE</c> under a statement ID of its own,
	///          reads the plan and deletes it from the table (see <see cref="_OraclePlan"/>). The statement is not executed and
	///          its bind variables need no values.</para>
	///          <para>Queries, DML, <c>CREATE TABLE … AS</c>, <c>CREATE INDEX</c> and <c>ALTER INDEX … REBUILD</c> have a plan;
	///          other statements, for example PL/SQL blocks, return a plan without nodes. A typed <c>EXPLAIN PLAN … FOR</c>
	///          explains its statement.</para>
	///          <para>If <see cref="OracleOptions.ExplainAnalyze"/> is on, queries and DML are executed and return their actual
	///          plan (see <see cref="_OraclePlan"/>): in an open transaction in a savepoint, otherwise in a transaction of their
	///          own, which is rolled back. Without access to the views of actual plans, the estimated plan is returned with a
	///          notice; DDL and typed <c>EXPLAIN PLAN</c> are never executed.</para></remarks>
	protected override async IAsyncEnumerable<SqlResult> _ExplainStatementAsync(SqlStatement statement, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		(string? Id, string Table, string Query)? typed = _OraclePlan._ParseExplain(statement.Text);
		string text = ((typed is { } t) ? t.Query : statement.Text);
		if(!_OraclePlan._HasPlan(text))
		{
			yield return new SqlPlan(statement, []);
			yield break;
		}

		if(((Provider.Descriptor.Options as OracleOptions)?.ExplainAnalyze ?? false) && (typed is null))
		{
			if(statement.Kind is SqlStatementKind.QUERY or SqlStatementKind.DML)
			{
				(SqlPlan? actual, string? notice) = await _AnalyzeStatementAsync(statement, cancellationToken).ConfigureAwait(false);
				if(actual is not null)
				{
					yield return actual;
					yield break;
				}
				yield return new SqlMessage(statement, SqlMessageSeverity.WARNING, notice!);
			}
			else
			{
				yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "oracle:explain.analyze.ddl".LookUp("DDL statements are not executed for their plan. The estimated plan is shown."));
			}
		}

		string id = (_PLAN_PREFIX + Guid.NewGuid().ToString("N")[..20].ToUpperInvariant());
		SqlPlan plan;
		try
		{
			await using(DbCommand cmd = _CreateCommand(_OraclePlan._GetExplain(id, text), []))
			{
				await _RunAsync(cmd, cancellationToken).ConfigureAwait(false);
			}
			plan = await _ReadPlanAsync(statement, _OraclePlan.PLAN_TABLE, id, cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			try
			{
				await using DbCommand cmd = _CreateCommand(_OraclePlan._GetDelete(id), []);
				await _RunAsync(cmd, CancellationToken.None).ConfigureAwait(false);
			}
			catch(Exception) {}
		}
		yield return plan;
	}


	/// <inheritdoc/>
	/// <remarks>Returns TRUE: Oracle explains statements with <c>EXPLAIN PLAN</c>.</remarks>
	public override bool CanExplain
	{
		get { return true; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns the position of PL/SQL errors (<c>ORA-06550: line …, column …</c>); for <c>EXEC</c>, in its call. As
	///          guest, the line and column refer to the text as the driver has rewritten it (see
	///          <see cref="_GetDriverText(string)"/>).</remarks>
	protected override int? _GetErrorPosition(Exception exception, SqlStatement statement)
	{
		bool rewritten = (Provider.Connection is not OracleConnection);
		if((_Substitute is { } s) && ReferenceEquals(s.Statement, statement))
		{
			if((s.Offset < 0) || (_GetPlSqlPosition(exception, s.Text, rewritten) is not int p) || (p < _EXEC_PREFIX.Length)) { return null; }
			return Math.Min(s.Offset + p - _EXEC_PREFIX.Length, Math.Max(statement.Text.Length - 1, 0));
		}
		return _GetPlSqlPosition(exception, statement.Text, rewritten);
	}


	/// <inheritdoc/>
	/// <remarks>ODP.NET reports the base tables. Other drivers, such as the Oracle ODBC driver, report none: the base table of a
	///          simple query on one table is then taken from the statement, with the names as Oracle stores them (unquoted names
	///          in upper case); the query of tables without key (<c>SELECT ROWID, table.* FROM table</c>) counts as such a query,
	///          its first column is the <c>ROWID</c>.</remarks>
	protected override IReadOnlyList<SqlColumn> _GetColumns(DbDataReader reader, string commandText)
	{
		if(Provider.Connection is OracleConnection) { return base._GetColumns(reader, commandText); }

		Match rowid = _RowIdQueryPattern.Match(commandText);
		string text = (rowid.Success ? ("SELECT * " + commandText[rowid.Length..]) : commandText);
		IReadOnlyList<SqlColumn> rval = base._GetColumns(reader, text);
		if((_GetSource(Language, text) is not { } source) || (!rval.Any(m => m.BaseTableName == source.Table[^1]))) { return rval; }

		string fold(string name) => (text.Contains("\"" + name + "\"", StringComparison.Ordinal) ? name : name.ToUpperInvariant());
		return rval.Select(m =>
		{
			if(m.BaseTableName is null) { return m; }

			string? schema = ((m.BaseSchemaName is null) ? null : fold(m.BaseSchemaName)), table = fold(m.BaseTableName);
			string? column = (((m.BaseColumn is null) || (m.BaseColumn == m.Name)) ? m.BaseColumn : fold(m.BaseColumn));
			return new SqlColumn(m.Ordinal, m.Name, m.DataTypeName, m.Type, ((schema is null) ? Language.QuoteIdentifier(table) : Language.QuoteQualifiedName(schema, table)),
								 column, schema, table, m.IsExpression, m.IsKey, m.AllowDbNull);
		}).ToArray();
	}


	/// <inheritdoc/>
	/// <remarks>Oracle reports base tables with the name as written, without schema unless the query qualifies it; the name is
	///          resolved like Oracle does: in the current schema of the session, then as public synonym, following synonyms to
	///          the table.</remarks>
	protected override async ValueTask<ITableItem?> _FindTableAsync(SqlCatalogCache catalog, string? schema, string table, CancellationToken cancellationToken)
	{
		if(catalog.Catalog is not OracleCatalog oracle) { return await base._FindTableAsync(catalog, schema, table, cancellationToken).ConfigureAwait(false); }

		string? current = null;
		if(schema is null)
		{
			try
			{
				current = OracleCatalog._String((await _QueryAsync("SELECT " + _CURRENT_SCHEMA + " FROM DUAL", 1, cancellationToken).ConfigureAwait(false)).Rows[0][0]);
			}
			catch(Exception ex) when (ex is not OperationCanceledException) {}
		}
		return await oracle._ResolveRelationAsync(schema, table, current, cancellationToken).ConfigureAwait(false);
	}


	/// <inheritdoc/>
	/// <remarks><para>Tables without primary or unique key are identified by their <c>ROWID</c>
	///          (<see cref="OracleTableItem.GetKeyColumnsAsync"/>). If the result does not contain it but all columns of the table,
	///          rows are found by the values of the columns that can be compared, limited to one row with <c>ROWNUM = 1</c>.</para>
	///          <para>Virtual columns and identities that are always generated (<c>GENERATED ALWAYS AS IDENTITY</c>) cannot be
	///          edited (<see cref="SqlEditRestriction.GENERATED"/>).</para></remarks>
	public override async Task<SqlEditTarget> GetEditTargetAsync(SqlTable table, SqlCatalogCache catalog, CancellationToken cancellationToken = default)
	{
		SqlEditTarget rval = await base.GetEditTargetAsync(table, catalog, cancellationToken).ConfigureAwait(false);
		SqlEditColumn[] columns = [.. rval.Columns];
		bool changed = false;

		foreach(SqlEditTable i in rval.Tables)
		{
			if(i.Item is not OracleTableItem item) { continue; }

			IReadOnlyList<IColumnItem> items = await item.GetColumnsAsync(cancellationToken).ConfigureAwait(false);
			List<SqlEditColumn> own = columns.Where(m => ReferenceEquals(m.Table, i)).ToList();
			SqlEditTable t = i;
			if((i.KeyOrdinals.Count == 0) && (i.KeyColumns is [OracleTableItem.ROWID]) && item.IsUpdatable && (items.Count > 0) &&
			   items.All(m => own.Any(n => string.Equals(n.BaseColumn, m.Name, StringComparison.OrdinalIgnoreCase))))
			{
				List<SqlEditColumn> keys = items.Select(m => own.First(n => string.Equals(n.BaseColumn, m.Name, StringComparison.OrdinalIgnoreCase)))
												.Where(m => Language.IsComparable(m.Column) && (m.Column.Type != typeof(float)) && (m.Column.Type != typeof(double)) &&
															(m.Column.Type != typeof(byte[])))
												.ToList();
				if(keys.Count > 0)
				{
					t = new SqlEditTable(item, i.Ordinals, keys.Select(m => m.BaseColumn!).ToList(), keys.Select(m => m.Ordinal).ToList(), SqlEditRestriction.NONE, _ROW_LIMIT);
				}
			}

			HashSet<string> generated = items.OfType<OracleColumnItem>().Where(m => m.IsVirtual || (m.Identity == "ALWAYS")).Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
			HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
			foreach(SqlEditColumn j in own)
			{
				SqlEditRestriction r = j.Restriction;
				if(!ReferenceEquals(t, i))
				{
					r = t.Restriction;
					if(r == SqlEditRestriction.NONE)
					{
						if(!seen.Add(j.BaseColumn!)) { r = SqlEditRestriction.DUPLICATE; }
						else if(!items.Any(m => string.Equals(m.Name, j.BaseColumn, StringComparison.OrdinalIgnoreCase))) { r = SqlEditRestriction.SYSTEM_COLUMN; }
					}
				}
				if((r == SqlEditRestriction.NONE) && generated.Contains(j.BaseColumn!)) { r = SqlEditRestriction.GENERATED; }
				if(ReferenceEquals(t, i) && (r == j.Restriction)) { continue; }

				columns[j.Ordinal] = new SqlEditColumn(j.Column, t, r);
				changed = true;
			}
		}
		return (changed ? new SqlEditTarget(table, columns) : rval);
	}


	/// <inheritdoc/>
	/// <remarks>Oracle does not allow <c>*</c> after other columns: the <c>ROWID</c> of tables without key is selected before
	///          the columns of the table (<c>SELECT ROWID, table.*</c>).</remarks>
	public override async Task<string> GetTableQueryAsync(ITableItem table, string? filter = null, string? order = null, CancellationToken cancellationToken = default)
	{
		string rval = await base.GetTableQueryAsync(table, filter, order, cancellationToken).ConfigureAwait(false);
		if((table is not OracleTableItem t) || ((await t.GetKeyColumnsAsync(cancellationToken).ConfigureAwait(false)) is not [OracleTableItem.ROWID])) { return rval; }

		return ("SELECT " + OracleTableItem.ROWID + ", " + t.QualifiedName + ".*" + rval[rval.IndexOf("\nFROM ", StringComparison.Ordinal)..]);
	}
}
