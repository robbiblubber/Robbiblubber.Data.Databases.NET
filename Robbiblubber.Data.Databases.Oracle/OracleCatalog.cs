namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using global::Oracle.ManagedDataAccess.Client;

using Robbiblubber.Localization;



/// <summary>This class implements the catalog of an Oracle database.</summary>
/// <remarks><para>The root item is the database (<see cref="OracleServerItem"/>); its children are the schemas that own objects
///          (<see cref="OracleSchemaItem"/>), the current schema first, and the public synonyms. Qualified names have the form
///          <c>schema.object</c>; names are quoted where necessary, so unquoted names are upper case and names are compared
///          ordinally.</para>
///          <para>Schemas other than the current schema have the flag <see cref="CatalogItemFlag.ON_DEMAND"/>: the auto completion
///          only reads their objects once they have been opened in the explorer or a name qualified with the schema has been
///          typed. Schemas that Oracle maintains (<c>ORACLE_MAINTAINED</c>) have the flag <see cref="CatalogItemFlag.SYSTEM"/>.
///          The public synonyms are read with the current schema, so the auto completion offers the views of the data dictionary
///          (<c>ALL_TABLES</c>, <c>USER_OBJECTS</c>) and packages such as <c>DBMS_OUTPUT</c> without a schema.</para>
///          <para>The catalog reads the <c>ALL_</c> views of the data dictionary, so it shows what the user may see. Definitions come
///          from <c>DBMS_METADATA</c>; for objects of other schemas this needs the role <c>SELECT_CATALOG_ROLE</c>, without it the
///          source of PL/SQL units and views is read from the data dictionary.</para>
///          <para>The catalog only uses the classes of <c>System.Data.Common</c>, so it works with any driver; parameters are named
///          with a colon.</para></remarks>
public sealed class OracleCatalog: CatalogBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Statement that sets the transformation parameters of <c>DBMS_METADATA</c> for the session.</summary>
	private const string _METADATA_TRANSFORMS = "BEGIN " +
												"DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'SQLTERMINATOR', TRUE); " +
												"DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'PRETTY', TRUE); " +
												"DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'SEGMENT_ATTRIBUTES', FALSE); " +
												"DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'CONSTRAINTS_AS_ALTER', FALSE); " +
												"END;";

	/// <summary>Statement that resets the transformation parameters of <c>DBMS_METADATA</c> for the session.</summary>
	private const string _METADATA_DEFAULTS = "BEGIN DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'DEFAULT'); END;";

	/// <summary>Maximum number of characters of a literal in a statement that is put together in a CLOB.</summary>
	/// <remarks>PL/SQL literals have at most 32767 bytes, a character at most four.</remarks>
	private const int _LITERAL_CHUNK = 8000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Kinds of the objects that are found in the folder for their kind of a schema.</summary>
	private static readonly CatalogKind[] _SchemaKinds = [CatalogKind.Table, CatalogKind.View, CatalogKind.MaterializedView, CatalogKind.Sequence, CatalogKind.Synonym,
														  CatalogKind.Function, CatalogKind.Procedure, CatalogKind.Package, CatalogKind.UserDefinedType,
														  CatalogKind.Trigger, OracleKinds.DatabaseLink, OracleKinds.Object];

	/// <summary>Object types of <c>ALL_OBJECTS</c> by the object types of <c>DBMS_METADATA</c>, where they differ.</summary>
	private static readonly Dictionary<string, string> _MetadataTypes = new(StringComparer.Ordinal)
	{
		["DATABASE LINK"] = "DB_LINK", ["MATERIALIZED VIEW"] = "MATERIALIZED_VIEW", ["JAVA SOURCE"] = "JAVA_SOURCE", ["JAVA CLASS"] = "JAVA_CLASS",
		["JAVA RESOURCE"] = "JAVA_RESOURCE", ["JOB"] = "PROCOBJ", ["PROGRAM"] = "PROCOBJ", ["SCHEDULE"] = "PROCOBJ", ["CHAIN"] = "PROCOBJ",
		["CREDENTIAL"] = "PROCOBJ", ["DESTINATION"] = "PROCOBJ", ["QUEUE"] = "AQ_QUEUE", ["XML SCHEMA"] = "XMLSCHEMA", ["RULE SET"] = "PROCOBJ",
		["EVALUATION CONTEXT"] = "PROCOBJ", ["RULE"] = "PROCOBJ", ["PACKAGE BODY"] = "PACKAGE_BODY", ["TYPE BODY"] = "TYPE_BODY",
		["SQL TRANSLATION PROFILE"] = "SQL_TRANSLATION_PROFILE"
	};

	/// <summary>Object types whose source is in <c>ALL_SOURCE</c>.</summary>
	private static readonly HashSet<string> _SourceTypes = new(["PACKAGE", "PACKAGE BODY", "PROCEDURE", "FUNCTION", "TYPE", "TYPE BODY", "TRIGGER", "LIBRARY"], StringComparer.Ordinal);

	/// <summary>Pattern of the start of the source of a PL/SQL unit: the keyword and the name, which may be qualified.</summary>
	private static readonly Regex _SourceStart = new("^\\s*(PACKAGE\\s+BODY|TYPE\\s+BODY|PACKAGE|TYPE|PROCEDURE|FUNCTION|TRIGGER|LIBRARY)\\s+" +
													 "(\"[^\"]+\"|[A-Z][A-Z0-9_$#]*)(\\s*\\.\\s*(\"[^\"]+\"|[A-Z][A-Z0-9_$#]*))?",
													 RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the session information.</summary>
	private readonly object _Lock = new();

	/// <summary>Load of the current schema and the session user, NULL if it has not been requested.</summary>
	private Task<(string Schema, string User)>? _Session = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	internal OracleCatalog(OracleProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a query and reads all rows.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">Query or PL/SQL block.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters; names without prefix, for example <c>o</c> for <c>:o</c>.</param>
	/// <returns>Returns the rows; NULL values are NULL.</returns>
	/// <remarks>ODP.NET commands read <c>LONG</c> and LOB columns, such as <c>DATA_DEFAULT</c> or the result of
	///          <c>DBMS_METADATA.GET_DDL</c>, completely.</remarks>
	internal static async Task<List<object?[]>> _ReadAsync(DbConnection connection, string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = sql;
		if(cmd is OracleCommand ocmd)
		{
			ocmd.InitialLONGFetchSize = -1;
			ocmd.InitialLOBFetchSize = -1;
		}
		foreach((string Name, object? Value) i in parameters)
		{
			DbParameter p = cmd.CreateParameter();
			p.ParameterName = (":" + i.Name);
			p.Value = (i.Value ?? DBNull.Value);
			cmd.Parameters.Add(p);
		}

		List<object?[]> rval = [];
		await using DbDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			object?[] row = new object?[re.FieldCount];
			for(int i = 0; i < row.Length; i++) { row[i] = (re.IsDBNull(i) ? null : re.GetValue(i)); }
			rval.Add(row);
		}
		return rval;
	}


	/// <summary>Executes a statement without result.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statement has been executed.</returns>
	/// <remarks>With drivers other than ODP.NET, the statement is sent as <see cref="_GetGuestText(string)"/> returns it.</remarks>
	internal static async Task _ExecuteAsync(DbConnection connection, string sql, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = ((connection is OracleConnection) ? sql : _GetGuestText(sql));
		await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the text with which a statement is sent through a driver other than ODP.NET.</summary>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the text to send.</returns>
	/// <remarks>The Oracle ODBC driver rewrites statements outside of literals: it replaces runs of white space with one blank and
	///          removes block comments. <c>CREATE</c> and <c>ALTER</c> of stored PL/SQL objects and views are therefore sent as
	///          literal to <c>EXECUTE IMMEDIATE</c>, so their source is stored as written; a long statement is put together in a
	///          CLOB. Other statements are returned unchanged.</remarks>
	internal static string _GetGuestText(string sql)
	{
		if(OracleLanguage.Instance._GetCompiledObject(sql) is null) { return sql; }
		if(sql.Length <= _LITERAL_CHUNK) { return ("BEGIN EXECUTE IMMEDIATE " + _Literal(sql) + "; END;"); }

		StringBuilder rval = new("DECLARE s CLOB; BEGIN s := ");
		for(int i = 0; i < sql.Length; )
		{
			int n = Math.Min(_LITERAL_CHUNK, sql.Length - i);
			if(((i + n) < sql.Length) && char.IsHighSurrogate(sql[i + n - 1])) { n--; }

			if(i > 0) { rval.Append(" s := s || "); }
			rval.Append(_Literal(sql.Substring(i, n))).Append(';');
			i += n;
		}
		return rval.Append(" EXECUTE IMMEDIATE s; END;").ToString();
	}


	/// <summary>Determines if an exception is an Oracle error.</summary>
	/// <param name="exception">Exception.</param>
	/// <param name="number">Error number, for example 1466 for <c>ORA-01466</c>.</param>
	/// <returns>Returns TRUE if the exception or one of its inner exceptions is the error.</returns>
	/// <remarks>ODP.NET reports the number (<see cref="OracleException.Number"/>); other drivers report the error only in the
	///          message.</remarks>
	internal static bool _IsError(Exception exception, int number)
	{
		string code = ("ORA-" + number.ToString("D5", CultureInfo.InvariantCulture));
		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			if(((i is OracleException o) && (o.Number == number)) || i.Message.Contains(code, StringComparison.Ordinal)) { return true; }
		}
		return false;
	}


	/// <summary>Gets a value as text.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text, NULL for NULL.</returns>
	internal static string? _String(object? value)
	{
		if(value is null) { return null; }
		return Convert.ToString(value, CultureInfo.InvariantCulture);
	}


	/// <summary>Gets a value as number.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the number, NULL for NULL or a number that does not fit.</returns>
	internal static long? _Long(object? value)
	{
		if(value is null) { return null; }
		try
		{
			return Convert.ToInt64(value, CultureInfo.InvariantCulture);
		}
		catch(Exception ex) when (ex is OverflowException or FormatException or InvalidCastException) { return null; }
	}


	/// <summary>Gets a value as Boolean.</summary>
	/// <param name="value">Value: a number or a text such as <c>YES</c> or <c>Y</c>.</param>
	/// <returns>Returns TRUE for numbers other than 0 and the texts <c>YES</c>, <c>Y</c>, <c>TRUE</c>, <c>ENABLED</c> and
	///          <c>1</c>; FALSE otherwise.</returns>
	internal static bool _Bool(object? value)
	{
		if(value is null) { return false; }
		if(value is string s)
		{
			s = s.Trim();
			return (s.Equals("YES", StringComparison.OrdinalIgnoreCase) || s.Equals("Y", StringComparison.OrdinalIgnoreCase) ||
					s.Equals("TRUE", StringComparison.OrdinalIgnoreCase) || s.Equals("ENABLED", StringComparison.OrdinalIgnoreCase) || (s == "1"));
		}
		return ((_Long(value) ?? 0) != 0);
	}


	/// <summary>Gets NULL for an empty text.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the trimmed text, NULL if it is NULL or empty.</returns>
	internal static string? _NullIfEmpty(string? text)
	{
		text = text?.Trim();
		return (string.IsNullOrEmpty(text) ? null : text);
	}


	/// <summary>Gets a text as SQL string literal.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the literal; quotes are doubled.</returns>
	internal static string _Literal(string text)
	{
		return ("'" + text.Replace("'", "''", StringComparison.Ordinal) + "'");
	}


	/// <summary>Tidies statements from <c>DBMS_METADATA</c>.</summary>
	/// <param name="ddl">Statements.</param>
	/// <returns>Returns the statements without the indentation of their first lines, without trailing white space, without
	///          repeated empty lines and with a line break at the end; a terminator on a line of its own is appended to the line
	///          before. Returns NULL for NULL or an empty text.</returns>
	internal static string? _TrimDdl(string? ddl)
	{
		if(string.IsNullOrWhiteSpace(ddl)) { return null; }

		List<string> rval = [];
		bool start = true;
		foreach(string i in ddl.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
		{
			string line = i.TrimEnd();
			if(line.Length == 0)
			{
				if((rval.Count > 0) && (rval[^1].Length > 0)) { rval.Add(string.Empty); }
				start = true;
				continue;
			}
			if((line.Trim() == ";") && (rval.Count > 0) && (rval[^1].Length > 0))
			{
				rval[^1] += ";";
				start = true;
				continue;
			}
			if(start) { line = line.TrimStart(); }
			rval.Add(line);
			start = (line.EndsWith(';') || (line == "/"));
		}
		while((rval.Count > 0) && (rval[^1].Length == 0)) { rval.RemoveAt(rval.Count - 1); }
		return (string.Join("\n", rval) + "\n");
	}


	/// <summary>Gets the type of <c>DBMS_METADATA</c> of an object type.</summary>
	/// <param name="objectType">Object type of <c>ALL_OBJECTS</c>, for example <c>PACKAGE BODY</c>.</param>
	/// <returns>Returns the type, for example <c>PACKAGE_BODY</c>.</returns>
	internal static string _GetMetadataType(string objectType)
	{
		return (_MetadataTypes.TryGetValue(objectType, out string? rval) ? rval : objectType.Replace(' ', '_'));
	}


	/// <summary>Gets the definition of an object with <c>DBMS_METADATA.GET_DDL</c>.</summary>
	/// <param name="connection">Connection on which the transformation parameters have been set.</param>
	/// <param name="objectType">Object type of <c>ALL_OBJECTS</c>.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements, NULL if the object does not exist or the user may not read its definition.</returns>
	internal static async Task<string?> _GetDdlAsync(DbConnection connection, string objectType, string? owner, string name, CancellationToken cancellationToken)
	{
		try
		{
			List<object?[]> rows = await _ReadAsync(connection, "SELECT DBMS_METADATA.GET_DDL(:t, :n, :o) FROM DUAL", cancellationToken,
													("t", _GetMetadataType(objectType)), ("n", name), ("o", owner)).ConfigureAwait(false);
			return _TrimDdl(_String(rows.FirstOrDefault()?[0]));
		}
		catch(DbException) { return null; }
	}


	/// <summary>Gets the definitions of the objects of a kind that depend on an object with
	///          <c>DBMS_METADATA.GET_DEPENDENT_DDL</c>, for example the comments of a table.</summary>
	/// <param name="connection">Connection on which the transformation parameters have been set.</param>
	/// <param name="dependentType">Type of the dependent objects, for example <c>COMMENT</c> or <c>TRIGGER</c>.</param>
	/// <param name="owner">Owner of the object.</param>
	/// <param name="name">Name of the object.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements, NULL if there are none or the user may not read them.</returns>
	internal static async Task<string?> _GetDependentDdlAsync(DbConnection connection, string dependentType, string owner, string name, CancellationToken cancellationToken)
	{
		try
		{
			List<object?[]> rows = await _ReadAsync(connection, "SELECT DBMS_METADATA.GET_DEPENDENT_DDL(:t, :n, :o) FROM DUAL", cancellationToken,
													("t", dependentType), ("n", name), ("o", owner)).ConfigureAwait(false);
			return _TrimDdl(_String(rows.FirstOrDefault()?[0]));
		}
		catch(DbException) { return null; }
	}


	/// <summary>Gets the definitions of the objects of a kind that have been granted to a user or role with
	///          <c>DBMS_METADATA.GET_GRANTED_DDL</c>, for example its system privileges.</summary>
	/// <param name="connection">Connection on which the transformation parameters have been set.</param>
	/// <param name="grantedType">Type of the granted objects: <c>ROLE_GRANT</c>, <c>SYSTEM_GRANT</c>, <c>OBJECT_GRANT</c>,
	///                           <c>DEFAULT_ROLE</c> or <c>TABLESPACE_QUOTA</c>.</param>
	/// <param name="grantee">User or role.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements, NULL if there are none or the user may not read them.</returns>
	internal static async Task<string?> _GetGrantedDdlAsync(DbConnection connection, string grantedType, string grantee, CancellationToken cancellationToken)
	{
		try
		{
			List<object?[]> rows = await _ReadAsync(connection, "SELECT DBMS_METADATA.GET_GRANTED_DDL(:t, :n) FROM DUAL", cancellationToken,
													("t", grantedType), ("n", grantee)).ConfigureAwait(false);
			return _TrimDdl(_String(rows.FirstOrDefault()?[0]));
		}
		catch(DbException) { return null; }
	}


	/// <summary>Gets the source of a PL/SQL unit from <c>ALL_SOURCE</c> as statement.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="objectType">Object type, for example <c>PACKAGE</c>.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns <c>CREATE OR REPLACE</c> with the source, the name qualified with the owner, and a line with <c>/</c>; NULL
	///          if there is no source.</returns>
	internal static async Task<string?> _GetSourceAsync(DbConnection connection, string objectType, string owner, string name, CancellationToken cancellationToken)
	{
		if(!_SourceTypes.Contains(objectType)) { return null; }

		List<object?[]> rows = await _ReadAsync(connection, "SELECT text FROM all_source WHERE owner = :o AND name = :n AND type = :t ORDER BY line",
												cancellationToken, ("o", owner), ("n", name), ("t", objectType)).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		string text = string.Concat(rows.Select(m => _String(m[0]))).TrimEnd();
		string qualified = (OracleLanguage.Instance.QuoteIdentifier(owner) + "." + OracleLanguage.Instance.QuoteIdentifier(name));
		return ("CREATE OR REPLACE " + _SourceStart.Replace(text, m => (m.Groups[1].Value.ToUpperInvariant() + " " + qualified), 1) + "\n/\n");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the current schema and the session user.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the current schema and the session user.</returns>
	private async Task<(string Schema, string User)> _LoadSessionAsync(CancellationToken cancellationToken)
	{
		object?[] row = (await _QueryAsync("SELECT SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA'), SYS_CONTEXT('USERENV', 'SESSION_USER') FROM DUAL", cancellationToken).ConfigureAwait(false))[0];
		return ((_String(row[0]) ?? string.Empty), (_String(row[1]) ?? string.Empty));
	}


	/// <summary>Splits a qualified name into its parts.</summary>
	/// <param name="qualifiedName">Qualified name, for example <c>hr."Emp"</c>.</param>
	/// <returns>Returns the parts as the data dictionary stores them: unquoted parts in upper case.</returns>
	private static List<string> _Split(string qualifiedName)
	{
		List<string> rval = [];
		StringBuilder part = new();
		bool quoted = false;

		void add()
		{
			rval.Add(OracleLanguage._GetStoredName(part.ToString()));
			part.Clear();
		}

		for(int i = 0; i < qualifiedName.Length; i++)
		{
			char c = qualifiedName[i];
			if(c == '"')
			{
				if(quoted && ((i + 1) < qualifiedName.Length) && (qualifiedName[i + 1] == '"')) { part.Append("\"\""); i++; continue; }
				quoted = !quoted;
				part.Append(c);
			}
			else if((c == '.') && (!quoted)) { add(); }
			else { part.Append(c); }
		}
		add();
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the compilation errors of the object that a statement has created or compiled.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="statement">Statement that has been executed.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <exception cref="OracleCompilationException">Thrown when the object has compilation errors; warnings are ignored.</exception>
	internal async Task _CheckCompilationAsync(DbConnection connection, string statement, CancellationToken cancellationToken)
	{
		if(OracleLanguage.Instance._GetCompiledObject(statement) is _CompiledObject obj)
		{
			List<object?[]> rows = await _ReadAsync(connection, "SELECT type, line, position, attribute, text FROM all_errors " +
															   "WHERE owner = NVL(:o, SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA')) AND name = :n AND type IN (" +
															   string.Join(", ", obj.Types.Select(_Literal)) + ") ORDER BY sequence",
													cancellationToken, ("o", obj.Owner), ("n", obj.Name)).ConfigureAwait(false);
			List<OracleCompilationError> errors = rows.Select(m => new OracleCompilationError((_String(m[0]) ?? string.Empty), (int) (_Long(m[1]) ?? 0), (int) (_Long(m[2]) ?? 0),
																							  (_String(m[4]) ?? string.Empty).Trim(), (_String(m[3]) == "WARNING")))
													  .Where(m => !m.IsWarning).ToList();
			if(errors.Count == 0) { return; }

			string target = (obj.Types[0] + " " + ((obj.Owner is null) ? _Quote(obj.Name) : _Qualify(obj.Owner, obj.Name)));
			string message = (statement.TrimStart().StartsWith("ALTER", StringComparison.OrdinalIgnoreCase) ? "oracle:compile.errors.altered".LookUp("$object has been compiled with errors:", ("object", target))
																									         : "oracle:compile.errors.created".LookUp("$object has been created with compilation errors:", ("object", target)));
			throw new OracleCompilationException(message + "\n" + string.Join("\n", errors.Select(m => m.ToString())), obj.Owner, obj.Name, errors);
		}
	}


	/// <summary>Quotes a name where necessary.</summary>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <returns>Returns the name as it is written in SQL.</returns>
	internal string _Quote(string name)
	{
		return Provider.Language.QuoteIdentifier(name);
	}


	/// <summary>Gets a qualified name.</summary>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the qualified name as it is written in SQL.</returns>
	internal string _Qualify(string owner, string name)
	{
		return (_Quote(owner) + "." + _Quote(name));
	}


	/// <summary>Executes a query on the catalog connection.</summary>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the rows.</returns>
	internal Task<List<object?[]>> _QueryAsync(string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		return UseConnectionAsync((m, n) => _ReadAsync(m, sql, n, parameters), cancellationToken);
	}


	/// <summary>Reads definitions with <c>DBMS_METADATA</c>.</summary>
	/// <param name="function">Function that reads the definitions on the catalog connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result of the function.</returns>
	/// <remarks>The transformation parameters of the session are set before (statements end with a terminator, storage and
	///          tablespace clauses are left out) and reset afterwards.</remarks>
	internal Task<string?> _UseMetadataAsync(Func<DbConnection, CancellationToken, Task<string?>> function, CancellationToken cancellationToken)
	{
		return UseConnectionAsync<string?>(async (m, n) =>
		{
			bool transforms = true;
			try
			{
				await _ExecuteAsync(m, _METADATA_TRANSFORMS, n).ConfigureAwait(false);
			}
			catch(DbException) { transforms = false; }

			try
			{
				return await function(m, n).ConfigureAwait(false);
			}
			finally
			{
				if(transforms)
				{
					try
					{
						await _ExecuteAsync(m, _METADATA_DEFAULTS, CancellationToken.None).ConfigureAwait(false);
					}
					catch(DbException) {}
				}
			}
		}, cancellationToken);
	}


	/// <summary>Gets the definition of an object: <c>DBMS_METADATA.GET_DDL</c>, otherwise its source.</summary>
	/// <param name="objectType">Object type of <c>ALL_OBJECTS</c>.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements, NULL if the definition cannot be read.</returns>
	internal Task<string?> _GetDefinitionAsync(string objectType, string owner, string name, CancellationToken cancellationToken)
	{
		return _UseMetadataAsync(async (m, n) => (await _GetDdlAsync(m, objectType, owner, name, n).ConfigureAwait(false) ??
												  await _GetSourceAsync(m, objectType, owner, name, n).ConfigureAwait(false)), cancellationToken);
	}


	/// <summary>Changes the current schema of the catalog connection.</summary>
	/// <param name="statement">Statement that sets the schema (<c>ALTER SESSION SET CURRENT_SCHEMA</c>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the catalog connection works with the schema.</returns>
	/// <remarks>The current schema is read again when it is needed next.</remarks>
	internal async Task _ChangeSchemaAsync(string statement, CancellationToken cancellationToken)
	{
		await UseConnectionAsync((m, n) => _ExecuteAsync(m, statement, n), cancellationToken).ConfigureAwait(false);
		lock(_Lock)
		{
			_Session = null;
		}
	}


	/// <summary>Gets the current schema and the session user of the catalog connection.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the current schema and the session user.</returns>
	internal Task<(string Schema, string User)> _GetSessionAsync(CancellationToken cancellationToken)
	{
		Task<(string Schema, string User)> rval;
		lock(_Lock)
		{
			if((_Session is null) || _Session.IsFaulted || _Session.IsCanceled) { _Session = _LoadSessionAsync(CancellationToken.None); }
			rval = _Session;
		}
		return rval.WaitAsync(cancellationToken);
	}


	/// <summary>Gets a schema item.</summary>
	/// <param name="name">Name of the schema as the data dictionary stores it; <c>PUBLIC</c> for the public synonyms.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if there is no such schema.</returns>
	internal async ValueTask<OracleSchemaItem?> _GetSchemaAsync(string name, CancellationToken cancellationToken)
	{
		foreach(OracleServerItem i in Items.OfType<OracleServerItem>())
		{
			foreach(ICatalogItem j in await i.GetChildrenAsync(cancellationToken).ConfigureAwait(false))
			{
				if((j is OracleSchemaItem rval) && string.Equals(rval.Name, name, StringComparison.Ordinal)) { return rval; }
			}
		}
		return null;
	}


	/// <summary>Finds an object of a schema in the folder for its kind.</summary>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if it has not been found.</returns>
	internal async ValueTask<ICatalogItem?> _FindInSchemaAsync(string owner, string name, CancellationToken cancellationToken, params CatalogKind[] kind)
	{
		if(await _GetSchemaAsync(owner, cancellationToken).ConfigureAwait(false) is not OracleSchemaItem schema) { return null; }
		foreach(CatalogKind i in kind)
		{
			if(await schema._FindAsync(name, i, cancellationToken).ConfigureAwait(false) is ICatalogItem rval) { return rval; }
		}
		return null;
	}


	/// <summary>Resolves a name like Oracle: an object of the schema, otherwise a public synonym; synonyms are followed to the
	///          object they name.</summary>
	/// <param name="owner">Owner, NULL for an unqualified name.</param>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <param name="defaultSchema">Schema of unqualified names, NULL for the current schema of the catalog connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the table, view or materialized view, NULL if the name does not name one.</returns>
	internal async ValueTask<OracleTableItem?> _ResolveRelationAsync(string? owner, string name, string? defaultSchema, CancellationToken cancellationToken)
	{
		string schema = (owner ?? defaultSchema ?? (await _GetSessionAsync(cancellationToken).ConfigureAwait(false)).Schema);
		ICatalogItem? item = await _FindInSchemaAsync(schema, name, cancellationToken, CatalogKind.Table, CatalogKind.View, CatalogKind.MaterializedView, CatalogKind.Synonym)
								   .ConfigureAwait(false);
		if((item is null) && (owner is null)) { item = await _FindInSchemaAsync(OracleSchemaItem.PUBLIC, name, cancellationToken, CatalogKind.Synonym).ConfigureAwait(false); }

		for(int i = 0; (i < 8) && (item is OracleSynonymItem synonym); i++)
		{
			item = await synonym._GetTargetAsync(cancellationToken).ConfigureAwait(false);
		}
		return (item as OracleTableItem);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider.</summary>
	public new OracleProvider Provider
	{
		get { return (OracleProvider) base.Provider; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the current schema of the catalog connection.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the schema, usually the user the connection has signed in as.</returns>
	public async Task<string> GetCurrentSchemaAsync(CancellationToken cancellationToken = default)
	{
		return (await _GetSessionAsync(cancellationToken).ConfigureAwait(false)).Schema;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogBase                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override StringComparer _NameComparer
	{
		get { return StringComparer.Ordinal; }
	}


	/// <inheritdoc/>
	/// <remarks><para>Oracle commits before and after every DDL statement, so the statements are executed one by one without a
	///          transaction: the statements before an error stay executed.</para>
	///          <para>Oracle creates PL/SQL units, triggers and views with compilation errors and reports them only in
	///          <c>ALL_ERRORS</c>; after such a statement the errors are read, and an <see cref="OracleCompilationException"/> is
	///          thrown if there are any. Warnings are ignored.</para></remarks>
	/// <exception cref="OracleCompilationException">Thrown when an object has been created with compilation errors.</exception>
	protected override async Task _ExecuteScriptAsync(DbConnection connection, IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		foreach(string i in statements)
		{
			await _ExecuteAsync(connection, i, cancellationToken).ConfigureAwait(false);
			await _CheckCompilationAsync(connection, i, cancellationToken).ConfigureAwait(false);
		}
	}


	/// <inheritdoc/>
	/// <remarks>The server item (<see cref="OracleServerItem"/>) with the schemas is followed by the folders of the server: users,
	///          roles, profiles, tablespaces, directories and contexts.</remarks>
	protected override IReadOnlyList<ICatalogItem> _CreateItems()
	{
		return [new OracleServerItem(this), .. _OracleServerFolders._Create(this)];
	}


	/// <inheritdoc/>
	/// <remarks><para>Names are written as in SQL: unquoted parts are upper case, quoted parts are taken as they are.</para>
	///          <para>Objects of schemas (tables, views, materialized views, sequences, synonyms, functions, procedures, packages,
	///          types, triggers, database links and other objects) are looked up directly in the folder for their kind of their
	///          schema. Names without schema are looked up in the current schema; synonyms also in the public synonyms (schema
	///          <c>PUBLIC</c>).</para>
	///          <para>Other items are searched breadth-first.</para></remarks>
	public override async ValueTask<ICatalogItem?> FindAsync(string qualifiedName, CatalogKind kind, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(qualifiedName);

		List<string> parts = _Split(qualifiedName);
		if(parts.Any(m => m.Length == 0)) { return null; }
		if(kind == CatalogKind.Schema) { return ((parts.Count == 1) ? await _GetSchemaAsync(parts[0], cancellationToken).ConfigureAwait(false) : null); }

		if(_SchemaKinds.Contains(kind))
		{
			if(parts.Count == 2) { return await _FindInSchemaAsync(parts[0], parts[1], cancellationToken, kind).ConfigureAwait(false); }
			if(parts.Count != 1) { return null; }

			ICatalogItem? rval = await _FindInSchemaAsync(await GetCurrentSchemaAsync(cancellationToken).ConfigureAwait(false), parts[0], cancellationToken, kind).ConfigureAwait(false);
			if((rval is null) && (kind == CatalogKind.Synonym)) { rval = await _FindInSchemaAsync(OracleSchemaItem.PUBLIC, parts[0], cancellationToken, kind).ConfigureAwait(false); }
			return rval;
		}

		if((parts.Count > 1) && (await _GetSchemaAsync(parts[0], cancellationToken).ConfigureAwait(false) is null))
		{
			parts.Insert(0, await GetCurrentSchemaAsync(cancellationToken).ConfigureAwait(false));
		}
		return await base.FindAsync(string.Join(".", parts.Select(_Quote)), kind, cancellationToken).ConfigureAwait(false);
	}


	/// <inheritdoc/>
	/// <remarks>The server item is created again, so all schemas and objects are loaded again.</remarks>
	public override void Invalidate()
	{
		lock(_Lock)
		{
			_Session = null;
		}
		_ResetItems();
		base.Invalidate();
	}
}
