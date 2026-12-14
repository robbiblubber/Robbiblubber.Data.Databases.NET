namespace Robbiblubber.Data.Databases.Oracle;

using System.Globalization;



/// <summary>This class describes the SQL language of Oracle, including PL/SQL blocks and the SQL*Plus commands rqoon
///          understands.</summary>
/// <remarks><para>In addition to ANSI SQL, the language reads alternative quotes (<c>q'[…]'</c>, <c>nq'{…}'</c>), national
///          strings (<c>N'…'</c>), names with <c>$</c> and <c>#</c> and bind variables with <c>:</c>. <c>@</c> is no parameter
///          prefix: it names database links (<c>table@link</c>).</para>
///          <para><b>Splitting</b> follows SQL*Plus: SQL statements end with <c>;</c> (which is not sent) or with a line that
///          only holds <c>/</c>. PL/SQL units (<c>DECLARE</c>, <c>BEGIN</c>, labels, <c>CREATE [OR REPLACE] PROCEDURE</c>,
///          <c>FUNCTION</c>, <c>PACKAGE [BODY]</c>, <c>TRIGGER</c>, <c>TYPE [BODY]</c>, <c>LIBRARY</c>, <c>JAVA</c> and
///          <c>WITH FUNCTION</c>) contain <c>;</c> and end only with a <c>/</c> line or at the end of the script; their final
///          <c>;</c> is sent.</para>
///          <para><b>SQL*Plus commands</b> at the start of a statement end at the end of the line (a trailing <c>-</c> continues
///          them). They are returned with the verb <see cref="SQLPLUS_VERB"/> and the kind
///          <see cref="SqlStatementKind.OTHER"/>; the interpreter executes <c>EXEC</c>, <c>DESC</c>, <c>SET SERVEROUTPUT</c>,
///          <c>SHOW ERRORS</c> and <c>PROMPT</c> and skips the others with a warning.</para>
///          <para>Oracle folds unquoted names to upper case, so names with lower case letters are quoted
///          (<see cref="SqlLanguageBase.QuoteIdentifier"/>), as are reserved words.</para>
///          <para>DDL commits the open transaction. Savepoints cannot be released.</para></remarks>
public sealed class OracleLanguage: SqlLanguageBase, ISqlLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Verb of SQL*Plus commands (<see cref="SqlStatement.Verb"/>).</summary>
	public const string SQLPLUS_VERB = "SQLPLUS";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reserved words of Oracle, which cannot be used as names without quotes.</summary>
	private static readonly HashSet<string> _Reserved = new(
	[
		"ACCESS", "ADD", "ALL", "ALTER", "AND", "ANY", "AS", "ASC", "AUDIT", "BETWEEN", "BY", "CHAR", "CHECK", "CLUSTER", "COLUMN",
		"COMMENT", "COMPRESS", "CONNECT", "CREATE", "CURRENT", "DATE", "DECIMAL", "DEFAULT", "DELETE", "DESC", "DISTINCT", "DROP",
		"ELSE", "EXCLUSIVE", "EXISTS", "FILE", "FLOAT", "FOR", "FROM", "GRANT", "GROUP", "HAVING", "IDENTIFIED", "IMMEDIATE", "IN",
		"INCREMENT", "INDEX", "INITIAL", "INSERT", "INTEGER", "INTERSECT", "INTO", "IS", "LEVEL", "LIKE", "LOCK", "LONG",
		"MAXEXTENTS", "MINUS", "MLSLABEL", "MODE", "MODIFY", "NOAUDIT", "NOCOMPRESS", "NOT", "NOWAIT", "NULL", "NUMBER", "OF",
		"OFFLINE", "ON", "ONLINE", "OPTION", "OR", "ORDER", "PCTFREE", "PRIOR", "PUBLIC", "RAW", "RENAME", "RESOURCE", "REVOKE",
		"ROW", "ROWID", "ROWNUM", "ROWS", "SELECT", "SESSION", "SET", "SHARE", "SIZE", "SMALLINT", "START", "SUCCESSFUL", "SYNONYM",
		"SYSDATE", "TABLE", "THEN", "TO", "TRIGGER", "UID", "UNION", "UNIQUE", "UPDATE", "USER", "VALIDATE", "VALUES", "VARCHAR",
		"VARCHAR2", "VIEW", "WHENEVER", "WHERE", "WITH"
	], StringComparer.OrdinalIgnoreCase);

	/// <summary>Further keywords of SQL and PL/SQL, highlighted as keywords.</summary>
	private static readonly string[] _Keywords =
	[
		"ADMIN", "AFTER", "AGGREGATE", "ANALYZE", "AUTHID", "AUTONOMOUS_TRANSACTION", "BEFORE", "BEGIN", "BODY", "BULK", "CACHE",
		"CALL", "CASCADE", "CASE", "COLLECT", "COMMIT", "COMPOUND", "CONSTANT", "CONSTRAINT", "CONTINUE", "CROSS", "CURSOR", "CYCLE",
		"DECLARE", "DEFINER", "DETERMINISTIC", "DISABLE", "EACH", "EDITIONABLE", "ELSIF", "ENABLE", "END", "EXCEPTION", "EXCEPTIONS",
		"EXECUTE", "EXIT", "EXPLAIN", "EXTERNAL", "FETCH", "FIRST", "FLASHBACK", "FOLLOWS", "FORALL", "FOREIGN", "FULL", "FUNCTION",
		"GENERATED", "GLOBAL", "GOTO", "IDENTITY", "IF", "INNER", "INSTEAD", "INVISIBLE", "JAVA", "JOIN", "KEY", "LAST", "LEFT",
		"LIBRARY", "LIMIT", "LOOP", "MATCHED", "MATERIALIZED", "MAXVALUE", "MERGE", "MINVALUE", "NATURAL", "NEXT", "NOCACHE",
		"NOCOPY", "NOCYCLE", "NOLOGGING", "NONEDITIONABLE", "NULLS", "OBJECT", "OFFSET", "ONLY", "OPEN", "OTHERS", "OUT", "OUTER",
		"OVER", "OVERRIDING", "PACKAGE", "PARALLEL", "PARTITION", "PIPE", "PIPELINED", "PLAN", "PRAGMA", "PRECEDES", "PRIMARY",
		"PRIVILEGES", "PROCEDURE", "PURGE", "RAISE", "RANGE", "RECORD", "REF", "REFERENCES", "REFERENCING", "REPLACE", "RESULT_CACHE",
		"RETURN", "RETURNING", "REVERSE", "RIGHT", "ROLE", "ROLLBACK", "SAVEPOINT", "SCHEMA", "SEQUENCE", "STATEMENT", "SUBTYPE",
		"TEMPORARY", "TRANSACTION", "TRUNCATE", "TYPE", "UNDER", "USING", "VIRTUAL", "VISIBLE", "WHEN", "WHILE", "WORK"
	];

	/// <summary>Oracle data types, including the common ANSI aliases.</summary>
	private static readonly string[] _DataTypes =
	[
		"BFILE", "BINARY_DOUBLE", "BINARY_FLOAT", "BINARY_INTEGER", "BLOB", "BOOLEAN", "CHAR", "CHARACTER", "CLOB", "DATE", "DAY",
		"DECIMAL", "DOUBLE", "FLOAT", "INT", "INTEGER", "INTERVAL", "JSON", "LOCAL", "LONG", "MONTH", "NCHAR", "NCLOB", "NUMBER",
		"NUMERIC", "NVARCHAR2", "PLS_INTEGER", "PRECISION", "RAW", "REAL", "ROWID", "SECOND", "SIMPLE_INTEGER", "SMALLINT", "TIME",
		"TIMESTAMP", "UROWID", "VARCHAR", "VARCHAR2", "VARYING", "VECTOR", "XMLTYPE", "YEAR", "ZONE"
	];

	/// <summary>Names of the built-in functions without signatures in <c>oracle.functions</c>.</summary>
	private static readonly string[] _Functions =
	[
		"cast", "coalesce", "decode", "extract", "nullif", "nvl", "nvl2", "treat", "trim"
	];

	/// <summary>Keywords that start a statement.</summary>
	private static readonly IReadOnlyList<string> _StatementKeywords =
	[
		"SELECT", "INSERT INTO", "INSERT ALL", "UPDATE", "DELETE FROM", "MERGE INTO", "WITH", "CREATE", "CREATE OR REPLACE", "ALTER",
		"DROP", "TRUNCATE TABLE", "COMMENT ON", "RENAME", "GRANT", "REVOKE", "COMMIT", "ROLLBACK", "SAVEPOINT", "SET TRANSACTION", "START TRANSACTION",
		"LOCK TABLE", "BEGIN", "DECLARE", "CALL", "EXPLAIN PLAN FOR", "ANALYZE", "AUDIT", "NOAUDIT", "FLASHBACK TABLE", "PURGE",
		"EXEC", "DESC", "SET SERVEROUTPUT ON", "SET SERVEROUTPUT OFF", "SHOW ERRORS", "PROMPT"
	];

	/// <summary>Keywords that start a statement inside PL/SQL blocks.</summary>
	private static readonly IReadOnlyList<string> _CompoundStatementKeywords =
	[
		"IF", "ELSIF", "ELSE", "LOOP", "WHILE", "FOR", "FORALL", "CASE", "RETURN", "RAISE", "EXIT", "EXIT WHEN", "CONTINUE", "GOTO",
		"NULL", "OPEN", "FETCH", "CLOSE", "EXECUTE IMMEDIATE", "PIPE ROW", "EXCEPTION", "WHEN OTHERS THEN", "PRAGMA"
	];

	/// <summary>Words that start a SQL*Plus command; <c>SET</c> is a SQL*Plus command unless it is followed by
	///          <see cref="_SqlSetWords"/>.</summary>
	private static readonly HashSet<string> _SqlPlusWords = new(
	[
		"ACC", "ACCEPT", "APPEND", "ARCHIVE", "ATTRIBUTE", "BRE", "BREAK", "BTI", "BTITLE", "CLEAR", "COL", "COLUMN", "COMP",
		"COMPUTE", "CONN", "CONNECT", "COPY", "DEF", "DEFINE", "DEL", "DESC", "DESCRIBE", "DISC", "DISCONNECT", "EDIT", "EXEC",
		"EXECUTE", "EXIT", "GET", "HELP", "HO", "HOST", "INPUT", "LIST", "PASSW", "PASSWORD", "PAU", "PAUSE", "PRI", "PRINT", "PRO",
		"PROMPT", "QUIT", "RECOVER", "REM", "REMARK", "REPF", "REPFOOTER", "REPH", "REPHEADER", "RUN", "SAV", "SAVE", "SET", "SHO",
		"SHOW", "SHUTDOWN", "SPO", "SPOOL", "STA", "START", "STARTUP", "STORE", "TIMI", "TIMING", "TTI", "TTITLE", "UNDEF",
		"UNDEFINE", "VAR", "VARIABLE", "WHENEVER", "XQUERY"
	], StringComparer.OrdinalIgnoreCase);

	/// <summary>Words after <c>SET</c> that make it a SQL statement.</summary>
	private static readonly HashSet<string> _SqlSetWords = new(["TRANSACTION", "ROLE", "CONSTRAINT", "CONSTRAINTS"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Kinds of named PL/SQL units after <c>CREATE [OR REPLACE] [EDITIONABLE|NONEDITIONABLE]</c>.</summary>
	private static readonly HashSet<string> _PlSqlUnits = new(["PROCEDURE", "FUNCTION", "PACKAGE", "TRIGGER", "TYPE", "LIBRARY", "JAVA"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Words between <c>CREATE</c> and the kind of a PL/SQL unit.</summary>
	private static readonly HashSet<string> _CreateModifiers = new(["OR", "REPLACE", "EDITIONABLE", "NONEDITIONABLE", "EDITIONING", "AND", "COMPILE",
																	 "RESOLVE", "NOFORCE", "FORCE", "SOURCE", "CLASS", "RESOURCE"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Verbs of DDL statements besides those of ANSI SQL; they commit the open transaction.</summary>
	private static readonly HashSet<string> _DdlVerbs = new(["ANALYZE", "AUDIT", "NOAUDIT", "FLASHBACK", "PURGE", "ASSOCIATE", "DISASSOCIATE"], StringComparer.Ordinal);

	/// <summary>Data types whose values cannot be compared with <c>=</c>.</summary>
	private static readonly string[] _IncomparableTypes = ["BLOB", "CLOB", "NCLOB", "BFILE", "LONG", "XMLTYPE", "JSON", "VECTOR", "BINARY_FLOAT", "BINARY_DOUBLE"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared instance.</summary>
	public static readonly OracleLanguage Instance = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	private OracleLanguage(): base("oracle", [.. _Reserved, .. _Keywords], _DataTypes,
								   [.. _Functions, .. _ReadSignatures(typeof(OracleLanguage).Assembly, "oracle.functions").Select(m => m.Name)])
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a character can be part of an unquoted name.</summary>
	/// <param name="c">Character.</param>
	/// <returns>Returns TRUE for letters, digits, <c>_</c>, <c>$</c> and <c>#</c>.</returns>
	private static bool _IsNamePart(char c)
	{
		return (char.IsLetterOrDigit(c) || (c == '_') || (c == '$') || (c == '#'));
	}


	/// <summary>Gets the closing character of an alternative quote.</summary>
	/// <param name="open">Opening character.</param>
	/// <returns>Returns the matching bracket for <c>[</c>, <c>{</c>, <c>(</c> and <c>&lt;</c>, otherwise the character itself.</returns>
	private static char _GetClosingQuote(char open)
	{
		return open switch { '[' => ']', '{' => '}', '(' => ')', '<' => '>', _ => open };
	}


	/// <summary>Gets the end of the line a position is on.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the position of the line break, or the length of the text.</returns>
	private static int _GetLineEnd(string text, int position)
	{
		int rval = text.IndexOfAny(['\r', '\n'], Math.Min(position, text.Length));
		return ((rval < 0) ? text.Length : rval);
	}


	/// <summary>Gets if only white space stands between the start of the line and a position.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns TRUE if the position is the first non-blank character of its line.</returns>
	private static bool _IsLineStart(string text, int position)
	{
		for(int i = position - 1; i >= 0; i--)
		{
			if((text[i] == '\n') || (text[i] == '\r')) { return true; }
			if(!char.IsWhiteSpace(text[i])) { return false; }
		}
		return true;
	}


	/// <summary>Gets if a <c>/</c> at a position is alone on its line, so it ends the statement or block before it.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position of the <c>/</c>.</param>
	/// <returns>Returns TRUE if only white space stands before and after the <c>/</c> on its line.</returns>
	private static bool _IsSlashLine(string text, int position)
	{
		if((position >= text.Length) || (text[position] != '/') || (!_IsLineStart(text, position))) { return false; }

		for(int i = position + 1; i < text.Length; i++)
		{
			if((text[i] == '\n') || (text[i] == '\r')) { return true; }
			if(!char.IsWhiteSpace(text[i])) { return false; }
		}
		return true;
	}


	/// <summary>Gets if a token is a keyword or name with a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="token">Token.</param>
	/// <param name="word">Word in upper case.</param>
	/// <returns>Returns TRUE if the token is the word, otherwise returns FALSE.</returns>
	private static bool _Is(string text, SqlToken token, string word)
	{
		return (((token.Kind == SqlTokenKind.KEYWORD) || (token.Kind == SqlTokenKind.IDENTIFIER)) && (token.Length == word.Length) &&
				(string.Compare(text, token.Start, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the significant tokens of a script from a position, without white space and comments.</summary>
	/// <param name="script">Script.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the tokens.</returns>
	private IEnumerable<SqlToken> _Significant(string script, int position)
	{
		return Tokenize(script, position).Where(m => (m.Kind != SqlTokenKind.WHITESPACE) && (m.Kind != SqlTokenKind.COMMENT));
	}


	/// <summary>Gets if a statement that starts with a token is a PL/SQL unit, which ends only with a <c>/</c> line.</summary>
	/// <param name="script">Script.</param>
	/// <param name="first">First token of the statement.</param>
	/// <returns>Returns TRUE for blocks, labels, named PL/SQL units and <c>WITH FUNCTION</c>/<c>WITH PROCEDURE</c>.</returns>
	private bool _IsPlSqlUnit(string script, SqlToken first)
	{
		if(_Is(script, first, "DECLARE") || _Is(script, first, "BEGIN")) { return true; }
		if((first.Kind == SqlTokenKind.OPERATOR) && (string.CompareOrdinal(script, first.Start, "<<", 0, 2) == 0)) { return true; }

		if(_Is(script, first, "WITH"))
		{
			SqlToken next = _Significant(script, first.End).FirstOrDefault();
			return ((next.Length > 0) && (_Is(script, next, "FUNCTION") || _Is(script, next, "PROCEDURE")));
		}

		if(!_Is(script, first, "CREATE")) { return false; }
		foreach(SqlToken i in _Significant(script, first.End).Take(8))
		{
			if(_PlSqlUnits.Contains(i.GetText(script))) { return true; }
			if(!_CreateModifiers.Contains(i.GetText(script))) { return false; }
		}
		return false;
	}


	/// <summary>Gets if a statement that starts with a token is a SQL*Plus command.</summary>
	/// <param name="script">Script.</param>
	/// <param name="first">First token of the statement.</param>
	/// <returns>Returns TRUE if the token starts its line and is a SQL*Plus command; <c>@</c> and <c>@@</c> (run a script)
	///          count too.</returns>
	private bool _IsSqlPlusCommand(string script, SqlToken first)
	{
		if(!_IsLineStart(script, first.Start)) { return false; }
		if(script[first.Start] == '@') { return true; }
		if((first.Kind != SqlTokenKind.KEYWORD) && (first.Kind != SqlTokenKind.IDENTIFIER)) { return false; }

		string word = first.GetText(script);
		if(!_SqlPlusWords.Contains(word)) { return false; }

		SqlToken next = _Significant(script, first.End).FirstOrDefault();
		bool sameLine = ((next.Length > 0) && (_GetLineEnd(script, first.End) > next.Start));

		if(word.Equals("SET", StringComparison.OrdinalIgnoreCase)) { return (!sameLine) || (!_SqlSetWords.Contains(next.GetText(script))); }
		if(word.Equals("START", StringComparison.OrdinalIgnoreCase)) { return (!sameLine) || (!(_Is(script, next, "WITH") || _Is(script, next, "TRANSACTION"))); }
		if(word.Equals("EXECUTE", StringComparison.OrdinalIgnoreCase)) { return (!sameLine) || (!_Is(script, next, "IMMEDIATE")); }
		if(word.Equals("CONNECT", StringComparison.OrdinalIgnoreCase)) { return (!sameLine) || (!_Is(script, next, "BY")); }
		return true;
	}


	/// <summary>Gets the end of a SQL*Plus command.</summary>
	/// <param name="script">Script.</param>
	/// <param name="start">Start of the command.</param>
	/// <returns>Returns the end of its last line; a line that ends with <c>-</c> continues on the next one.</returns>
	private static int _GetCommandEnd(string script, int start)
	{
		int rval = _GetLineEnd(script, start);
		while((rval < script.Length) && script[start..rval].TrimEnd().EndsWith(" -", StringComparison.Ordinal))
		{
			int next = rval;
			if((next < script.Length) && (script[next] == '\r')) { next++; }
			if((next < script.Length) && (script[next] == '\n')) { next++; }
			rval = _GetLineEnd(script, next);
		}
		return rval;
	}


	/// <summary>Creates a statement from its significant tokens.</summary>
	/// <param name="script">Script.</param>
	/// <param name="tokens">Significant tokens.</param>
	/// <returns>Returns the statement.</returns>
	private SqlStatement _CreateStatement(string script, List<SqlToken> tokens)
	{
		int start = tokens[0].Start;
		int end = tokens[^1].End;
		string text = script[start..end];
		string verb = string.Empty;

		foreach(SqlToken i in tokens)
		{
			if((i.Kind == SqlTokenKind.KEYWORD) || (i.Kind == SqlTokenKind.IDENTIFIER))
			{
				verb = i.GetText(script).ToUpperInvariant();
				break;
			}
		}

		List<SqlToken> shifted = tokens.Select(m => new SqlToken(m.Kind, m.Start - start, m.Length)).ToList();
		return new(text, start, end - start, _Classify(text, shifted, verb), verb);
	}


	/// <summary>Gets if a statement is a named PL/SQL unit (<c>CREATE … PROCEDURE</c> and so on).</summary>
	/// <param name="text">Statement text.</param>
	/// <returns>Returns TRUE for named PL/SQL units; bind variables there are no bind variables of the client
	///          (<c>:NEW</c>, <c>:OLD</c>).</returns>
	private bool _IsNamedUnit(string text)
	{
		SqlToken first = _Significant(text, 0).FirstOrDefault();
		return ((first.Length > 0) && _Is(text, first, "CREATE") && _IsPlSqlUnit(text, first));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name and arguments of a SQL*Plus command.</summary>
	/// <param name="text">Text of the command.</param>
	/// <returns>Returns the command word in upper case (<c>@</c> for scripts) and the rest of the text; continued lines are joined
	///          and a trailing <c>;</c> is removed.</returns>
	internal static (string Command, string Arguments) _ParseSqlPlusCommand(string text)
	{
		string t = string.Join(' ', text.Replace("\r", string.Empty).Split('\n').Select(m => m.Trim()).Select(m => (m.EndsWith(" -", StringComparison.Ordinal) ? m[..^2] : m)));
		t = t.Trim().TrimEnd(';').Trim();

		if(t.StartsWith('@')) { return ("@", t.TrimStart('@').Trim()); }

		int n = 0;
		while((n < t.Length) && (!char.IsWhiteSpace(t[n]))) { n++; }
		return (t[..n].ToUpperInvariant(), t[n..].Trim());
	}


	/// <summary>Gets a name as the data dictionary stores it.</summary>
	/// <param name="name">Name, quoted or not.</param>
	/// <returns>Returns the name without quotes; unquoted names in upper case.</returns>
	internal static string _GetStoredName(string name)
	{
		name = name.Trim();
		if((name.Length >= 2) && name.StartsWith('"') && name.EndsWith('"')) { return name[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal); }
		return name.ToUpperInvariant();
	}


	/// <summary>Splits a name that may be qualified with a schema, for example <c>hr."Emp"</c>.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the schema (NULL if the name is not qualified) and the name, as the data dictionary stores them; NULL if
	///          the text is no name.</returns>
	internal (string? Owner, string Name)? _SplitName(string name)
	{
		List<string> parts = [];
		bool dot = true;
		foreach(SqlToken i in _Significant(name, 0))
		{
			string text = i.GetText(name);
			if(dot && ((i.Kind == SqlTokenKind.IDENTIFIER) || (i.Kind == SqlTokenKind.KEYWORD) || (i.Kind == SqlTokenKind.QUOTED_IDENTIFIER)))
			{
				parts.Add(_GetStoredName(text));
				dot = false;
			}
			else if((!dot) && (text == ".")) { dot = true; }
			else { return null; }
		}
		if(dot || (parts.Count is 0 or > 2)) { return null; }
		return ((parts.Count == 2) ? (parts[0], parts[1]) : (null, parts[0]));
	}


	/// <summary>Gets the object that a statement creates or compiles, whose compilation errors the interpreter reads.</summary>
	/// <param name="text">Statement text.</param>
	/// <returns>Returns the object for <c>CREATE [OR REPLACE] … PROCEDURE</c>, <c>FUNCTION</c>, <c>PACKAGE [BODY]</c>,
	///          <c>TRIGGER</c>, <c>TYPE [BODY]</c> and <c>VIEW</c> and for <c>ALTER … COMPILE</c> of these; NULL for other
	///          statements. The lines of triggers are counted from their PL/SQL block (<c>DECLARE</c>, <c>BEGIN</c> or
	///          <c>COMPOUND TRIGGER</c>), those of the other units from the unit keyword.</returns>
	internal _CompiledObject? _GetCompiledObject(string text)
	{
		List<SqlToken> tokens = _Significant(text, 0).Take(24).ToList();
		if(tokens.Count < 3) { return null; }

		bool create = _Is(text, tokens[0], "CREATE");
		if((!create) && (!_Is(text, tokens[0], "ALTER"))) { return null; }

		int n = 1;
		while(create && (n < tokens.Count) && _CreateModifiers.Contains(tokens[n].GetText(text)) && (!_Is(text, tokens[n], "SOURCE"))) { n++; }
		if(n >= tokens.Count) { return null; }

		SqlToken unit = tokens[n];
		string type = unit.GetText(text).ToUpperInvariant();
		if(type is not ("PROCEDURE" or "FUNCTION" or "PACKAGE" or "TRIGGER" or "TYPE" or "VIEW")) { return null; }
		n++;
		if((type is "PACKAGE" or "TYPE") && (n < tokens.Count) && _Is(text, tokens[n], "BODY"))
		{
			type += " BODY";
			n++;
		}
		if(create && ((n + 2) < tokens.Count) && _Is(text, tokens[n], "IF") && _Is(text, tokens[n + 1], "NOT") && _Is(text, tokens[n + 2], "EXISTS")) { n += 3; }
		if(n >= tokens.Count) { return null; }

		string name = tokens[n].GetText(text);
		string? owner = null;
		if(((n + 2) < tokens.Count) && (tokens[n + 1].GetText(text) == "."))
		{
			owner = _GetStoredName(name);
			name = tokens[n + 2].GetText(text);
			n += 2;
		}
		if(tokens[n].Kind is not (SqlTokenKind.IDENTIFIER or SqlTokenKind.KEYWORD or SqlTokenKind.QUOTED_IDENTIFIER)) { return null; }

		if(create)
		{
			int? offset = ((type == "VIEW") ? null : unit.Start);
			if(type == "TRIGGER")
			{
				SqlToken body = _Significant(text, tokens[n].End).FirstOrDefault(m => _Is(text, m, "DECLARE") || _Is(text, m, "BEGIN") || _Is(text, m, "COMPOUND"));
				offset = ((body.Length > 0) ? body.Start : null);
			}
			return new _CompiledObject([type], owner, _GetStoredName(name), offset);
		}

		int compile = tokens.FindIndex(n + 1, m => _Is(text, m, "COMPILE"));
		if(compile < 0) { return null; }

		string[] types = [type];
		if(type is "PACKAGE" or "TYPE")
		{
			SqlToken next = (((compile + 1) < tokens.Count) ? tokens[compile + 1] : default);
			if((next.Length > 0) && _Is(text, next, "BODY")) { types = [type + " BODY"]; }
			else if((next.Length == 0) || (!_Is(text, next, "SPECIFICATION"))) { types = [type, type + " BODY"]; }
		}
		return new _CompiledObject(types, owner, _GetStoredName(name), null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlLanguageBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns <c>:</c>.</remarks>
	protected override string _ParameterPrefixes
	{
		get { return ":"; }
	}


	/// <inheritdoc/>
	protected override IEnumerable<SqlFunctionSignature> _GetSignatures()
	{
		return _ReadSignatures(typeof(OracleLanguage).Assembly, "oracle.functions");
	}


	/// <inheritdoc/>
	/// <remarks>Reads alternative quotes (<c>q'[…]'</c>, also with <c>N</c>), national strings (<c>N'…'</c>), names with
	///          <c>#</c>, the <c>/</c> that ends a block (as delimiter) and <c>:=</c>, <c>=&gt;</c> and <c>..</c> as operators.</remarks>
	protected override bool _TryReadToken(string text, int position, out SqlToken token)
	{
		char c = text[position];
		int i = position;

		if((c == 'n') || (c == 'N'))
		{
			if((i + 1 < text.Length) && (text[i + 1] == '\''))
			{
				i++;
			}
			else if((i + 2 < text.Length) && ((text[i + 1] == 'q') || (text[i + 1] == 'Q')) && (text[i + 2] == '\''))
			{
				i++;
			}
		}

		if(((text[i] == 'q') || (text[i] == 'Q')) && (i + 2 < text.Length) && (text[i + 1] == '\'') && (!char.IsWhiteSpace(text[i + 2])))
		{
			char close = _GetClosingQuote(text[i + 2]);
			for(int j = i + 3; j + 1 < text.Length; j++)
			{
				if((text[j] == close) && (text[j + 1] == '\''))
				{
					token = new(SqlTokenKind.STRING, position, j + 2 - position);
					return true;
				}
			}
			token = new(SqlTokenKind.UNKNOWN, position, text.Length - position);
			return true;
		}

		if((i > position) && (text[i] == '\''))
		{
			for(int j = i + 1; j < text.Length; j++)
			{
				if(text[j] != '\'') { continue; }
				if((j + 1 < text.Length) && (text[j + 1] == '\'')) { j++; continue; }
				token = new(SqlTokenKind.STRING, position, j + 1 - position);
				return true;
			}
			token = new(SqlTokenKind.UNKNOWN, position, text.Length - position);
			return true;
		}

		if(char.IsLetter(c))
		{
			while((i < text.Length) && _IsNamePart(text[i])) { i++; }
			if(text.IndexOf('#', position, i - position) >= 0)
			{
				token = new(SqlTokenKind.IDENTIFIER, position, i - position);
				return true;
			}
		}

		if((c == '/') && _IsSlashLine(text, position))
		{
			token = new(SqlTokenKind.DELIMITER, position, 1);
			return true;
		}

		if((position + 1 < text.Length) && (((c == ':') && (text[position + 1] == '=')) || ((c == '=') && (text[position + 1] == '>')) ||
											((c == '.') && (text[position + 1] == '.'))))
		{
			token = new(SqlTokenKind.OPERATOR, position, 2);
			return true;
		}

		token = default;
		return false;
	}


	/// <inheritdoc/>
	/// <remarks><c>BEGIN</c> and <c>DECLARE</c> start PL/SQL blocks (<see cref="SqlStatementKind.OTHER"/>), not transactions.
	///          <c>SET TRANSACTION</c> and <c>START TRANSACTION</c> (which rqoon accepts like MySQL) are transaction statements;
	///          <c>ANALYZE</c>, <c>AUDIT</c>, <c>FLASHBACK</c>, <c>PURGE</c> and the like are DDL; <c>CALL</c> and
	///          <c>LOCK TABLE</c> are other statements.</remarks>
	protected override SqlStatementKind _Classify(string text, IReadOnlyList<SqlToken> tokens, string verb)
	{
		switch(verb)
		{
			case SQLPLUS_VERB:
			case "BEGIN":
			case "DECLARE":
			case "CALL":
			case "LOCK":
			case "EXPLAIN":
				return SqlStatementKind.OTHER;
			case "SET":
			case "START":
				return (((tokens.Count > 1) && _Is(text, tokens[1], "TRANSACTION")) ? SqlStatementKind.TRANSACTION : SqlStatementKind.OTHER);
			case "END":
			case "RELEASE":
				return SqlStatementKind.OTHER;
		}
		if(_DdlVerbs.Contains(verb)) { return SqlStatementKind.DDL; }
		if((verb == "WITH") && (tokens.Count > 1) && (_Is(text, tokens[1], "FUNCTION") || _Is(text, tokens[1], "PROCEDURE")))
		{
			foreach(SqlToken i in tokens)
			{
				if(_Is(text, i, "INSERT") || _Is(text, i, "UPDATE") || _Is(text, i, "DELETE") || _Is(text, i, "MERGE")) { return SqlStatementKind.DML; }
			}
			return SqlStatementKind.QUERY;
		}
		return base._Classify(text, tokens, verb);
	}


	/// <inheritdoc/>
	/// <remarks>Unquoted names are upper case letters, digits, <c>_</c>, <c>$</c> and <c>#</c>, starting with a letter, and are
	///          no reserved word; everything else is quoted.</remarks>
	protected override bool _NeedsQuotes(string name)
	{
		if((name.Length == 0) || (!char.IsAsciiLetterUpper(name[0]))) { return true; }

		foreach(char i in name)
		{
			if(!(char.IsAsciiLetterUpper(i) || char.IsAsciiDigit(i) || (i == '_') || (i == '$') || (i == '#'))) { return true; }
		}
		return _Reserved.Contains(name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] ISqlLanguage                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override IReadOnlyList<string> StatementKeywords
	{
		get { return _StatementKeywords; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> CompoundStatementKeywords
	{
		get { return _CompoundStatementKeywords; }
	}


	/// <inheritdoc/>
	/// <remarks>The dialect of Oracle knows hierarchical queries (<c>CONNECT BY</c>), <c>FETCH FIRST</c>, <c>MINUS</c>, PL/SQL
	///          blocks, the pseudo columns of sequences (<c>NEXTVAL</c>, <c>CURRVAL</c>) and the DDL statements of Oracle.</remarks>
	public override SqlCompletionDialect CompletionDialect
	{
		get { return _OracleCompletionDialect.Instance; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns TRUE: DDL statements commit the open transaction.</remarks>
	public override bool DdlCommitsTransaction
	{
		get { return true; }
	}


	/// <inheritdoc/>
	/// <remarks>See the remarks of the class.</remarks>
	public override IReadOnlyList<SqlStatement> Split(string script)
	{
		ArgumentNullException.ThrowIfNull(script);

		List<SqlStatement> rval = [];
		string prefix = ClientCommandPrefix;
		int pos = 0;

		while(pos < script.Length)
		{
			SqlToken first = _Significant(script, pos).FirstOrDefault();
			if(first.Length == 0) { break; }
			if(first.Kind == SqlTokenKind.DELIMITER)
			{
				pos = first.End;
				continue;
			}

			if((prefix.Length > 0) && (string.CompareOrdinal(script, first.Start, prefix, 0, prefix.Length) == 0) &&
			   (first.Start + prefix.Length < script.Length) && char.IsLetter(script[first.Start + prefix.Length]))
			{
				int eol = _GetLineEnd(script, first.Start);
				foreach(SqlStatement i in base.Split(script[first.Start..eol]))
				{
					rval.Add(new SqlStatement(i.Text, i.Start + first.Start, i.Length, i.Kind, i.Verb) { SqlOffset = i.SqlOffset });
				}
				pos = eol;
				continue;
			}

			if(_IsSqlPlusCommand(script, first))
			{
				int end = _GetCommandEnd(script, first.Start);
				string line = script[first.Start..end].TrimEnd();
				rval.Add(new SqlStatement(line, first.Start, line.Length, SqlStatementKind.OTHER, SQLPLUS_VERB));
				pos = end;
				continue;
			}

			bool block = _IsPlSqlUnit(script, first);
			List<SqlToken> tokens = [];
			pos = script.Length;
			foreach(SqlToken i in Tokenize(script, first.Start))
			{
				if((i.Kind == SqlTokenKind.WHITESPACE) || (i.Kind == SqlTokenKind.COMMENT)) { continue; }
				if(i.Kind == SqlTokenKind.DELIMITER)
				{
					bool slash = (script[i.Start] == '/');
					if(slash || (!block))
					{
						pos = i.End;
						break;
					}
				}
				tokens.Add(i);
			}
			if(tokens.Count > 0) { rval.Add(_CreateStatement(script, tokens)); }
		}
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Named PL/SQL units (<c>CREATE … TRIGGER</c> and so on) have no bind variables: <c>:NEW</c> and <c>:OLD</c> are
	///          references of the trigger.</remarks>
	public override IReadOnlyList<SqlBindReference> GetBindReferences(string text, string prefixes)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(prefixes);

		if(_IsNamedUnit(text)) { return []; }
		return base.GetBindReferences(text, prefixes);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>SELECT expression FROM DUAL</c>.</remarks>
	public override string GetExpressionQuery(string expression)
	{
		ArgumentNullException.ThrowIfNull(expression);
		return ("SELECT " + expression + " FROM DUAL");
	}


	/// <inheritdoc/>
	/// <remarks>Oracle cannot release savepoints; returns NULL.</remarks>
	public override string? GetReleaseSavepointStatement(string name)
	{
		ArgumentException.ThrowIfNullOrEmpty(name);
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>Date and time values are written as <c>DATE '…'</c> and <c>TIMESTAMP '…'</c> literals (with the offset for
	///          <see cref="DateTimeOffset"/>), binary values as <c>HEXTORAW('…')</c>, time spans as
	///          <c>INTERVAL '…' DAY(9) TO SECOND(9)</c>; strings with characters outside Latin-1 as <c>N'…'</c>. Booleans are
	///          written as <c>1</c> and <c>0</c>, which every version reads.</remarks>
	public override string FormatLiteral(object? value)
	{
		switch(value)
		{
			case string s when s.Any(m => m > 'ÿ'):
				return "N'" + s.Replace("'", "''") + "'";
			case byte[] bytes:
				return "HEXTORAW('" + Convert.ToHexString(bytes) + "')";
			case DateTime dt:
				return ((dt.TimeOfDay == TimeSpan.Zero) ? ("DATE '" + dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "'")
														: ("TIMESTAMP '" + dt.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + "'"));
			case DateTimeOffset dto:
				return "TIMESTAMP '" + dto.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + " " +
					   dto.ToString("zzz", CultureInfo.InvariantCulture) + "'";
			case DateOnly da:
				return "DATE '" + da.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "'";
			case TimeSpan ts:
				return "INTERVAL '" + ((ts < TimeSpan.Zero) ? "-" : "+") + Math.Abs(ts.Days).ToString(CultureInfo.InvariantCulture) + " " +
					   ts.Duration().ToString(@"hh\:mm\:ss\.fffffff", CultureInfo.InvariantCulture) + "' DAY(9) TO SECOND(9)";
		}
		return base.FormatLiteral(value);
	}


	/// <inheritdoc/>
	/// <remarks>LOBs, <c>LONG</c>, <c>XMLTYPE</c>, <c>JSON</c> and <c>VECTOR</c> cannot be compared with <c>=</c>, floating point
	///          values not reliably.</remarks>
	public override bool IsComparable(SqlColumn column)
	{
		ArgumentNullException.ThrowIfNull(column);

		string type = column.DataTypeName.Trim();
		if(_IncomparableTypes.Any(m => type.StartsWith(m, StringComparison.OrdinalIgnoreCase))) { return false; }
		return base.IsComparable(column);
	}
}
