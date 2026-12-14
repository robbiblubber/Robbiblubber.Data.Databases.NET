namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;
using System.Runtime.CompilerServices;



/// <summary>This class describes Transact-SQL, the SQL language of SQL Server, with the batch separator <c>GO</c> and the sqlcmd
///          commands rqoon understands.</summary>
/// <remarks><para>In addition to ANSI SQL, the language reads names in brackets (<c>[name]</c>, with <c>]]</c> for a bracket),
///          national strings (<c>N'…'</c>), nested block comments, local variables (<c>@name</c>), global variables
///          (<c>@@ROWCOUNT</c>), temporary tables (<c>#t</c>, <c>##t</c>), sqlcmd variables (<c>$(name)</c>) and the compound
///          assignment operators (<c>+=</c> and so on). Bind variables of the client start with <c>:</c>; <c>@</c> stays T-SQL.</para>
///          <para><b>Splitting.</b> A line that only holds <c>GO</c> (optionally with a count and a <c>--</c> comment) ends a batch.
///          A batch is split at <c>;</c> into statements, unless it needs its context: local variables, control of flow
///          (<c>IF</c>, <c>WHILE</c>, <c>BEGIN … END</c>, <c>TRY … CATCH</c>, <c>GOTO</c>, <c>RETURN</c>), <c>DECLARE</c>, or
///          <c>CREATE</c>/<c>ALTER</c> of procedures, functions, triggers and views. Such a batch is one statement and is sent as it
///          is, like SSMS does. Statements without <c>;</c> between them stay together and return their results one after the
///          other.</para>
///          <para><c>GO n</c> with a count greater than one is returned as a statement with the verb <see cref="GO_VERB"/>; the
///          interpreter executes the batch before it again until it has run n times.</para>
///          <para><b>sqlcmd commands</b> at the start of a line (<c>:setvar</c>, <c>:on error</c>, <c>:r</c> and the others) end at
///          the end of the line; they are returned with the verb <see cref="SQLCMD_VERB"/> and end the current batch.</para>
///          <para>Typed transaction control (<c>BEGIN TRAN[SACTION]</c>, <c>COMMIT</c>, <c>ROLLBACK</c>) are transaction
///          statements of the client; <c>SAVE TRAN[SACTION] name</c> is a savepoint (verb <c>SAVEPOINT</c>), and
///          <c>ROLLBACK TRAN[SACTION] name</c> rolls back to it. DDL does not commit the transaction; savepoints cannot be
///          released.</para></remarks>
public sealed class SqlServerLanguage: SqlLanguageBase, ISqlLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Verb of sqlcmd commands (<see cref="SqlStatement.Verb"/>).</summary>
	public const string SQLCMD_VERB = "SQLCMD";

	/// <summary>Verb of a <c>GO</c> line with a count greater than one, which repeats the batch before it.</summary>
	public const string GO_VERB = "GO";

	/// <summary>Verb of <c>SAVE TRAN[SACTION]</c>.</summary>
	public const string SAVEPOINT_VERB = "SAVEPOINT";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reserved keywords of Transact-SQL, which cannot be used as names without brackets.</summary>
	private static readonly HashSet<string> _Reserved = new(
	[
		"ADD", "ALL", "ALTER", "AND", "ANY", "AS", "ASC", "AUTHORIZATION", "BACKUP", "BEGIN", "BETWEEN", "BREAK", "BROWSE", "BULK", "BY",
		"CASCADE", "CASE", "CHECK", "CHECKPOINT", "CLOSE", "CLUSTERED", "COALESCE", "COLLATE", "COLUMN", "COMMIT", "COMPUTE",
		"CONSTRAINT", "CONTAINS", "CONTAINSTABLE", "CONTINUE", "CONVERT", "CREATE", "CROSS", "CURRENT", "CURRENT_DATE",
		"CURRENT_TIME", "CURRENT_TIMESTAMP", "CURRENT_USER", "CURSOR", "DATABASE", "DBCC", "DEALLOCATE", "DECLARE", "DEFAULT",
		"DELETE", "DENY", "DESC", "DISK", "DISTINCT", "DISTRIBUTED", "DOUBLE", "DROP", "DUMP", "ELSE", "END", "ERRLVL", "ESCAPE",
		"EXCEPT", "EXEC", "EXECUTE", "EXISTS", "EXIT", "EXTERNAL", "FETCH", "FILE", "FILLFACTOR", "FOR", "FOREIGN", "FREETEXT",
		"FREETEXTTABLE", "FROM", "FULL", "FUNCTION", "GOTO", "GRANT", "GROUP", "HAVING", "HOLDLOCK", "IDENTITY", "IDENTITY_INSERT",
		"IDENTITYCOL", "IF", "IN", "INDEX", "INNER", "INSERT", "INTERSECT", "INTO", "IS", "JOIN", "KEY", "KILL", "LEFT", "LIKE",
		"LINENO", "LOAD", "MERGE", "NATIONAL", "NOCHECK", "NONCLUSTERED", "NOT", "NULL", "NULLIF", "OF", "OFF", "OFFSETS", "ON",
		"OPEN", "OPENDATASOURCE", "OPENQUERY", "OPENROWSET", "OPENXML", "OPTION", "OR", "ORDER", "OUTER", "OVER", "PERCENT", "PIVOT",
		"PLAN", "PRECISION", "PRIMARY", "PRINT", "PROC", "PROCEDURE", "PUBLIC", "RAISERROR", "READ", "READTEXT", "RECONFIGURE",
		"REFERENCES", "REPLICATION", "RESTORE", "RESTRICT", "RETURN", "REVERT", "REVOKE", "RIGHT", "ROLLBACK", "ROWCOUNT",
		"ROWGUIDCOL", "RULE", "SAVE", "SCHEMA", "SECURITYAUDIT", "SELECT", "SEMANTICKEYPHRASETABLE", "SEMANTICSIMILARITYDETAILSTABLE",
		"SEMANTICSIMILARITYTABLE", "SESSION_USER", "SET", "SETUSER", "SHUTDOWN", "SOME", "STATISTICS", "SYSTEM_USER", "TABLE",
		"TABLESAMPLE", "TEXTSIZE", "THEN", "TO", "TOP", "TRAN", "TRANSACTION", "TRIGGER", "TRUNCATE", "TRY_CONVERT", "TSEQUAL", "UNION",
		"UNIQUE", "UNPIVOT", "UPDATE", "UPDATETEXT", "USE", "USER", "VALUES", "VARYING", "VIEW", "WAITFOR", "WHEN", "WHERE", "WHILE",
		"WITH", "WITHIN", "WRITETEXT"
	], StringComparer.OrdinalIgnoreCase);

	/// <summary>Further keywords of Transact-SQL, highlighted as keywords; also the batch separator <c>GO</c> of sqlcmd.</summary>
	private static readonly string[] _Keywords =
	[
		"ABSENT", "AFTER", "ALWAYS", "APPLY", "AUTO", "CALLED", "CALLER", "CATCH", "CONCAT_NULL_YIELDS_NULL", "CYCLE", "DATEFIRST",
		"DATEFORMAT", "DEADLOCK_PRIORITY", "DELAY", "DELETED", "DISABLE", "ENABLE", "ENCRYPTION", "FAST_FORWARD", "FIRST", "FORWARD_ONLY",
		"GENERATED", "GLOBAL", "GO", "HIDDEN", "IMPLICIT_TRANSACTIONS", "INCLUDE", "INCREMENT", "INPUT", "INSERTED", "INSTEAD", "ISOLATION",
		"LANGUAGE", "LAST", "LEVEL", "LOCAL", "LOCK_TIMEOUT", "LOGIN", "MASKED", "MATCHED", "MAXVALUE", "MINVALUE", "NEXT", "NOCOUNT",
		"NOEXEC", "NOLOCK", "NOWAIT", "OFFSET", "ONLY", "OUT", "OUTPUT", "OWNER", "PAGLOCK", "PARTITION", "PATH", "PERIOD",
		"PERSISTED", "QUOTED_IDENTIFIER", "RANGE", "READONLY", "READPAST", "READ_ONLY", "RECOMPILE", "REPEATABLE", "RETURNS", "ROLE",
		"ROWLOCK", "ROWS", "SCHEMABINDING", "SCROLL", "SELF", "SEQUENCE", "SERIALIZABLE", "SNAPSHOT", "SOURCE", "SPARSE",
		"STATIC", "SYNONYM", "SYSTEM_TIME", "SYSTEM_VERSIONING", "TABLOCK", "TABLOCKX", "TARGET", "THROW", "TIES", "TRY", "TYPE",
		"UNCOMMITTED", "UNBOUNDED", "UPDLOCK", "VALUE", "XACT_ABORT", "XLOCK", "ZONE"
	];

	/// <summary>Data types of SQL Server.</summary>
	private static readonly string[] _DataTypes =
	[
		"BIGINT", "BINARY", "BIT", "CHAR", "CHARACTER", "CURSOR", "DATE", "DATETIME", "DATETIME2", "DATETIMEOFFSET", "DEC", "DECIMAL",
		"FLOAT", "GEOGRAPHY", "GEOMETRY", "HIERARCHYID", "IMAGE", "INT", "INTEGER", "JSON", "MAX", "MONEY", "NCHAR", "NTEXT",
		"NUMERIC", "NVARCHAR", "REAL", "ROWVERSION", "SMALLDATETIME", "SMALLINT", "SMALLMONEY", "SQL_VARIANT", "SYSNAME", "TABLE",
		"TEXT", "TIME", "TIMESTAMP", "TINYINT", "UNIQUEIDENTIFIER", "VARBINARY", "VARCHAR", "VECTOR", "XML"
	];

	/// <summary>Names of built-in functions without signatures in <c>sqlserver.functions</c>.</summary>
	private static readonly string[] _Functions =
	[
		"cast", "coalesce", "convert", "iif", "nullif", "try_cast", "try_convert"
	];

	/// <summary>Keywords that start a statement.</summary>
	private static readonly IReadOnlyList<string> _StatementKeywords =
	[
		"SELECT", "INSERT INTO", "UPDATE", "DELETE FROM", "MERGE INTO", "WITH", "CREATE", "CREATE OR ALTER", "ALTER", "DROP",
		"TRUNCATE TABLE", "GRANT", "REVOKE", "DENY", "BEGIN TRANSACTION", "COMMIT", "ROLLBACK", "SAVE TRANSACTION", "USE", "EXEC",
		"EXECUTE", "DECLARE", "SET", "IF", "WHILE", "BEGIN", "BEGIN TRY", "PRINT", "RAISERROR", "THROW", "WAITFOR", "DBCC",
		"BACKUP", "RESTORE", "KILL", "UPDATE STATISTICS", "GO"
	];

	/// <summary>Keywords that start a statement inside blocks.</summary>
	private static readonly IReadOnlyList<string> _CompoundStatementKeywords =
	[
		"IF", "ELSE", "WHILE", "BEGIN", "END", "BEGIN TRY", "END TRY", "BEGIN CATCH", "END CATCH", "RETURN", "BREAK", "CONTINUE", "GOTO",
		"DECLARE", "SET", "PRINT", "RAISERROR", "THROW", "WAITFOR", "OPEN", "FETCH NEXT FROM", "CLOSE", "DEALLOCATE"
	];

	/// <summary>Words that need the context of their batch: control of flow and declarations.</summary>
	private static readonly HashSet<string> _ContextWords = new(["DECLARE", "WHILE", "GOTO", "RETURN", "BREAK", "CONTINUE", "TRY", "CATCH"],
															  StringComparer.OrdinalIgnoreCase);

	/// <summary>Words after <c>BEGIN</c> that make it no block.</summary>
	private static readonly HashSet<string> _BeginNoBlock = new(["TRAN", "TRANSACTION", "DISTRIBUTED", "DIALOG", "CONVERSATION"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Kinds of objects after <c>CREATE</c> and <c>ALTER</c> whose statement takes the whole batch.</summary>
	private static readonly HashSet<string> _ModuleKinds = new(["PROC", "PROCEDURE", "FUNCTION", "TRIGGER", "VIEW"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Kinds of objects before <c>IF EXISTS</c> in <c>DROP</c> statements.</summary>
	private static readonly HashSet<string> _DropKinds = new(["TABLE", "VIEW", "PROC", "PROCEDURE", "FUNCTION", "TRIGGER", "INDEX", "SCHEMA", "DATABASE",
															  "SEQUENCE", "SYNONYM", "TYPE", "USER", "ROLE", "DEFAULT", "RULE", "ASSEMBLY", "STATISTICS",
															  "AGGREGATE", "COLUMN", "CONSTRAINT", "EXTERNAL", "SECURITY", "XML"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Commands of sqlcmd (after <c>:</c> at the start of a line).</summary>
	private static readonly HashSet<string> _SqlCmdCommands = new(["SETVAR", "ON", "R", "CONNECT", "OUT", "ERROR", "EXIT", "QUIT", "RESET", "ED", "LIST",
																   "LISTVAR", "SERVERLIST", "XML", "HELP", "PERFTRACE"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Verbs of other statements: session settings, control of flow, calls and administration.</summary>
	private static readonly HashSet<string> _OtherVerbs = new(["USE", "EXEC", "EXECUTE", "DECLARE", "SET", "PRINT", "RAISERROR", "THROW", "IF", "WHILE", "DBCC",
															   "BACKUP", "RESTORE", "KILL", "CHECKPOINT", "WAITFOR", "OPEN", "FETCH", "CLOSE", "DEALLOCATE",
															   "RECONFIGURE", "SHUTDOWN", "BULK", "READTEXT", "WRITETEXT", "UPDATETEXT", "GOTO", "RETURN",
															   "END", "RELEASE", "START", "SAVE", "REVERT", "SETUSER", "SEND", "RECEIVE", "GET", "MOVE"],
															  StringComparer.Ordinal);

	/// <summary>Data types whose values cannot be compared with <c>=</c>.</summary>
	private static readonly string[] _IncomparableTypes = ["text", "ntext", "image", "xml", "geography", "geometry", "json", "vector"];

	/// <summary>Batches that a <c>GO</c> line with a count repeats, by the statement of the line.</summary>
	private static readonly ConditionalWeakTable<SqlStatement, IReadOnlyList<SqlStatement>> _Repeats = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared instance.</summary>
	public static readonly SqlServerLanguage Instance = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	private SqlServerLanguage(): base("sqlserver", [.. _Reserved, .. _Keywords], _DataTypes,
									  [.. _Functions, .. _ReadSignatures(typeof(SqlServerLanguage).Assembly, "sqlserver.functions").Select(m => m.Name)])
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a character can be part of an unquoted name.</summary>
	/// <param name="c">Character.</param>
	/// <returns>Returns TRUE for letters, digits, <c>_</c>, <c>@</c>, <c>#</c> and <c>$</c>.</returns>
	private static bool _IsNamePart(char c)
	{
		return (char.IsLetterOrDigit(c) || (c == '_') || (c == '@') || (c == '#') || (c == '$'));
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


	/// <summary>Gets if a token is a word, a keyword or a name without quotes.</summary>
	/// <param name="token">Token.</param>
	/// <returns>Returns TRUE for keywords and names.</returns>
	private static bool _IsWord(SqlToken token)
	{
		return ((token.Kind == SqlTokenKind.KEYWORD) || (token.Kind == SqlTokenKind.IDENTIFIER));
	}


	/// <summary>Gets the count of a <c>GO</c> line.</summary>
	/// <param name="text">Text of the line from <c>GO</c> on.</param>
	/// <returns>Returns the count (1 without one); NULL if the line is no <c>GO</c> line.</returns>
	private static int? _ParseGoLine(string text)
	{
		string t = text.Trim();
		if((t.Length < 2) || (!t.StartsWith("GO", StringComparison.OrdinalIgnoreCase))) { return null; }

		t = t[2..];
		int comment = t.IndexOf("--", StringComparison.Ordinal);
		if(comment >= 0) { t = t[..comment]; }
		t = t.Trim();

		if(t.Length == 0) { return 1; }
		if((!t.All(char.IsAsciiDigit)) || (!int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out int rval)) || (rval < 1)) { return null; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a statement from its significant tokens.</summary>
	/// <param name="script">Script.</param>
	/// <param name="tokens">Significant tokens.</param>
	/// <returns>Returns the statement.</returns>
	private SqlStatement _CreateStatement(string script, IReadOnlyList<SqlToken> tokens)
	{
		int start = tokens[0].Start;
		int end = tokens[^1].End;
		string text = script[start..end];
		string verb = string.Empty;

		for(int i = 0; i < tokens.Count; i++)
		{
			if(!_IsWord(tokens[i])) { continue; }

			verb = tokens[i].GetText(script).ToUpperInvariant();
			if((verb == "SAVE") && ((i + 1) < tokens.Count) && (_Is(script, tokens[i + 1], "TRAN") || _Is(script, tokens[i + 1], "TRANSACTION"))) { verb = SAVEPOINT_VERB; }
			break;
		}

		List<SqlToken> shifted = tokens.Select(m => new SqlToken(m.Kind, m.Start - start, m.Length)).ToList();
		return new(text, start, end - start, _Classify(text, shifted, verb), verb);
	}


	/// <summary>Gets if a batch needs its context, so it is sent as one statement.</summary>
	/// <param name="script">Script.</param>
	/// <param name="tokens">Significant tokens of the batch.</param>
	/// <returns>Returns TRUE if the batch has local variables, control of flow, declarations or creates a module.</returns>
	private bool _NeedsContext(string script, IReadOnlyList<SqlToken> tokens)
	{
		for(int i = 0; i < tokens.Count; i++)
		{
			SqlToken t = tokens[i];
			if((t.Kind == SqlTokenKind.IDENTIFIER) && (script[t.Start] == '@') && ((t.Length < 2) || (script[t.Start + 1] != '@'))) { return true; }
			if(!_IsWord(t)) { continue; }

			string word = t.GetText(script);
			if(_ContextWords.Contains(word)) { return true; }

			if(word.Equals("IF", StringComparison.OrdinalIgnoreCase))
			{
				bool drop = ((i > 0) && ((i + 1) < tokens.Count) && _Is(script, tokens[i + 1], "EXISTS") && _DropKinds.Contains(tokens[i - 1].GetText(script)));
				if(!drop) { return true; }
				continue;
			}
			if(word.Equals("BEGIN", StringComparison.OrdinalIgnoreCase))
			{
				if(((i + 1) >= tokens.Count) || (!_BeginNoBlock.Contains(tokens[i + 1].GetText(script)))) { return true; }
				continue;
			}
			if(word.Equals("CREATE", StringComparison.OrdinalIgnoreCase) || word.Equals("ALTER", StringComparison.OrdinalIgnoreCase))
			{
				int n = i + 1;
				if(((n + 1) < tokens.Count) && _Is(script, tokens[n], "OR") && (_Is(script, tokens[n + 1], "ALTER") || _Is(script, tokens[n + 1], "REPLACE"))) { n += 2; }
				if((n < tokens.Count) && _ModuleKinds.Contains(tokens[n].GetText(script))) { return true; }
			}
		}
		return false;
	}


	/// <summary>Adds the statements of a batch.</summary>
	/// <param name="script">Script.</param>
	/// <param name="tokens">Significant tokens of the batch, with the delimiters.</param>
	/// <param name="target">List the statements are added to.</param>
	/// <returns>Returns the statements of the batch.</returns>
	private List<SqlStatement> _AddBatch(string script, List<SqlToken> tokens, List<SqlStatement> target)
	{
		List<SqlStatement> rval = [];
		int first = tokens.FindIndex(m => m.Kind != SqlTokenKind.DELIMITER);
		if(first < 0) { return rval; }

		if(_NeedsContext(script, tokens))
		{
			rval.Add(_CreateStatement(script, tokens.GetRange(first, tokens.Count - first)));
		}
		else
		{
			List<SqlToken> statement = [];
			foreach(SqlToken i in tokens)
			{
				if(i.Kind != SqlTokenKind.DELIMITER)
				{
					statement.Add(i);
					continue;
				}
				if(statement.Count > 0) { rval.Add(_CreateStatement(script, statement)); }
				statement = [];
			}
			if(statement.Count > 0) { rval.Add(_CreateStatement(script, statement)); }
		}

		target.AddRange(rval);
		return rval;
	}


	/// <summary>Gets if a token starts a sqlcmd command.</summary>
	/// <param name="script">Script.</param>
	/// <param name="token">Token.</param>
	/// <returns>Returns TRUE if the token starts its line and is <c>:</c> followed by a sqlcmd command, or <c>!!</c>.</returns>
	private static bool _IsSqlCmd(string script, SqlToken token)
	{
		if(!_IsLineStart(script, token.Start)) { return false; }
		if((token.Start + 1 < script.Length) && (script[token.Start] == '!') && (script[token.Start + 1] == '!')) { return true; }
		if((token.Kind != SqlTokenKind.PARAMETER) || (script[token.Start] != ':')) { return false; }

		return _SqlCmdCommands.Contains(script.Substring(token.Start + 1, token.Length - 1));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name and arguments of a sqlcmd command.</summary>
	/// <param name="text">Text of the command.</param>
	/// <returns>Returns the command word in upper case without <c>:</c> (<c>!!</c> for shell commands) and the rest of the
	///          text.</returns>
	internal static (string Command, string Arguments) _ParseSqlCmd(string text)
	{
		string t = text.Trim();
		if(t.StartsWith("!!", StringComparison.Ordinal)) { return ("!!", t[2..].Trim()); }

		t = t.TrimStart(':');
		int n = 0;
		while((n < t.Length) && (!char.IsWhiteSpace(t[n]))) { n++; }
		return (t[..n].ToUpperInvariant(), t[n..].Trim());
	}


	/// <summary>Gets the count of a statement with the verb <see cref="GO_VERB"/>.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the count; 1 if the statement is no <c>GO</c> line.</returns>
	internal static int _GetRepeatCount(SqlStatement statement)
	{
		return ((statement.Verb == GO_VERB) ? (_ParseGoLine(statement.Text) ?? 1) : 1);
	}


	/// <summary>Gets the batch that a statement with the verb <see cref="GO_VERB"/> repeats.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the statements of the batch; an empty list if the statement repeats nothing.</returns>
	internal static IReadOnlyList<SqlStatement> _GetRepeatedBatch(SqlStatement statement)
	{
		return (_Repeats.TryGetValue(statement, out IReadOnlyList<SqlStatement>? rval) ? rval : []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a statement may change the transaction on the server without the client knowing it.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns TRUE for statements that are no transaction statements of the client but contain transaction control
	///          (<c>TRAN</c>, <c>TRANSACTION</c>, <c>COMMIT</c>, <c>ROLLBACK</c>, <c>XACT_ABORT</c>) or call procedures.</returns>
	internal bool _MayChangeTransaction(SqlStatement statement)
	{
		if(statement.Kind is SqlStatementKind.TRANSACTION or SqlStatementKind.CLIENT_COMMAND) { return false; }

		string text = statement.Text;
		return Tokenize(text).Any(m => _IsWord(m) && (_Is(text, m, "TRAN") || _Is(text, m, "TRANSACTION") || _Is(text, m, "COMMIT") || _Is(text, m, "ROLLBACK") ||
													   _Is(text, m, "XACT_ABORT") || _Is(text, m, "EXEC") || _Is(text, m, "EXECUTE")));
	}


	/// <summary>Gets the name of the module that a statement creates or alters.</summary>
	/// <param name="text">Statement text.</param>
	/// <returns>Returns the name of the procedure, function, trigger or view without schema and brackets; NULL for other
	///          statements.</returns>
	internal string? _GetModuleName(string text)
	{
		List<SqlToken> tokens = Tokenize(text).Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).Take(12).ToList();
		if((tokens.Count < 3) || (!(_Is(text, tokens[0], "CREATE") || _Is(text, tokens[0], "ALTER")))) { return null; }

		int n = 1;
		if(((n + 1) < tokens.Count) && _Is(text, tokens[n], "OR") && (_Is(text, tokens[n + 1], "ALTER") || _Is(text, tokens[n + 1], "REPLACE"))) { n += 2; }
		if((n >= tokens.Count) || (!_ModuleKinds.Contains(tokens[n].GetText(text)))) { return null; }
		n++;

		string? rval = null;
		for(; n < tokens.Count; n += 2)
		{
			if(!(tokens[n].Kind is SqlTokenKind.IDENTIFIER or SqlTokenKind.KEYWORD or SqlTokenKind.QUOTED_IDENTIFIER)) { break; }

			rval = SqlCompletionAnalyzer.Unquote(tokens[n].GetText(text));
			if(((n + 1) >= tokens.Count) || (tokens[n + 1].GetText(text) != ".")) { break; }
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlLanguageBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns brackets and double quotes; names are quoted with brackets.</remarks>
	protected override IReadOnlyList<(char Open, char Close)> _IdentifierQuotes
	{
		get { return [('[', ']'), ('"', '"')]; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>:</c>; <c>@</c> starts the variables of T-SQL.</remarks>
	protected override string _ParameterPrefixes
	{
		get { return ":"; }
	}


	/// <inheritdoc/>
	protected override IEnumerable<SqlFunctionSignature> _GetSignatures()
	{
		return _ReadSignatures(typeof(SqlServerLanguage).Assembly, "sqlserver.functions");
	}


	/// <inheritdoc/>
	/// <remarks>Reads national strings (<c>N'…'</c>), nested block comments, variables (<c>@x</c>, <c>@@x</c>), temporary tables
	///          (<c>#t</c>), names with <c>@</c>, <c>#</c> and <c>$</c>, sqlcmd variables (<c>$(x)</c>) and the operators
	///          <c>+=</c>, <c>-=</c>, <c>*=</c>, <c>/=</c>, <c>%=</c>, <c>&amp;=</c>, <c>^=</c>, <c>|=</c>, <c>!&lt;</c> and
	///          <c>!&gt;</c>.</remarks>
	protected override bool _TryReadToken(string text, int position, out SqlToken token)
	{
		char c = text[position];
		char next = (((position + 1) < text.Length) ? text[position + 1] : '\0');

		if(((c == 'N') || (c == 'n')) && (next == '\''))
		{
			for(int j = position + 2; j < text.Length; j++)
			{
				if(text[j] != '\'') { continue; }
				if(((j + 1) < text.Length) && (text[j + 1] == '\'')) { j++; continue; }
				token = new(SqlTokenKind.STRING, position, j + 1 - position);
				return true;
			}
			token = new(SqlTokenKind.UNKNOWN, position, text.Length - position);
			return true;
		}

		if((c == '/') && (next == '*'))
		{
			int depth = 0;
			for(int j = position; j < text.Length - 1; j++)
			{
				if((text[j] == '/') && (text[j + 1] == '*'))
				{
					depth++;
					j++;
				}
				else if((text[j] == '*') && (text[j + 1] == '/'))
				{
					j++;
					if(--depth == 0)
					{
						token = new(SqlTokenKind.COMMENT, position, j + 1 - position);
						return true;
					}
				}
			}
			token = new(SqlTokenKind.COMMENT, position, text.Length - position);
			return true;
		}

		if((c == '@') || (c == '#'))
		{
			int i = position + 1;
			if((i < text.Length) && (text[i] == c)) { i++; }
			if((i < text.Length) && _IsNamePart(text[i]))
			{
				while((i < text.Length) && _IsNamePart(text[i])) { i++; }
				token = new(SqlTokenKind.IDENTIFIER, position, i - position);
				return true;
			}
		}

		if((c == '$') && (next == '('))
		{
			int end = text.IndexOf(')', position + 2);
			int eol = _GetLineEnd(text, position);
			if((end > position + 2) && (end < eol))
			{
				token = new(SqlTokenKind.IDENTIFIER, position, end + 1 - position);
				return true;
			}
		}

		if(char.IsLetter(c) || (c == '_'))
		{
			int i = position;
			while((i < text.Length) && _IsNamePart(text[i])) { i++; }
			if((text.IndexOf('#', position, i - position) >= 0) || (text.IndexOf('@', position, i - position) >= 0))
			{
				token = new(SqlTokenKind.IDENTIFIER, position, i - position);
				return true;
			}
		}

		if((next == '=') && ("+-*/%&^|".IndexOf(c) >= 0))
		{
			token = new(SqlTokenKind.OPERATOR, position, 2);
			return true;
		}
		if((c == '!') && ((next == '<') || (next == '>')))
		{
			token = new(SqlTokenKind.OPERATOR, position, 2);
			return true;
		}

		token = default;
		return false;
	}


	/// <inheritdoc/>
	/// <remarks><c>BEGIN TRAN[SACTION]</c>, <c>COMMIT</c>, <c>ROLLBACK</c> and <c>SAVE TRAN[SACTION]</c> are transaction
	///          statements; other <c>BEGIN</c> start blocks. <c>UPDATE STATISTICS</c>, <c>USE</c>, <c>EXEC</c>, declarations, session
	///          settings, control of flow, <c>DBCC</c>, <c>BACKUP</c> and the like are other statements; <c>ENABLE</c> and
	///          <c>DISABLE TRIGGER</c> are DDL.</remarks>
	protected override SqlStatementKind _Classify(string text, IReadOnlyList<SqlToken> tokens, string verb)
	{
		bool second(string word) => ((tokens.Count > 1) && _Is(text, tokens[1], word));

		switch(verb)
		{
			case SQLCMD_VERB:
			case GO_VERB:
				return SqlStatementKind.OTHER;
			case "BEGIN":
				return ((second("TRAN") || second("TRANSACTION")) ? SqlStatementKind.TRANSACTION : SqlStatementKind.OTHER);
			case "COMMIT":
			case "ROLLBACK":
			case SAVEPOINT_VERB:
				return SqlStatementKind.TRANSACTION;
			case "UPDATE":
				return (second("STATISTICS") ? SqlStatementKind.OTHER : SqlStatementKind.DML);
			case "ENABLE":
			case "DISABLE":
				return SqlStatementKind.DDL;
		}
		if(_OtherVerbs.Contains(verb)) { return SqlStatementKind.OTHER; }
		return base._Classify(text, tokens, verb);
	}


	/// <inheritdoc/>
	/// <remarks>Names of letters, digits, <c>_</c>, <c>@</c>, <c>#</c> and <c>$</c> that start with a letter, <c>_</c> or
	///          <c>#</c> and are no reserved word need no brackets; everything else is quoted.</remarks>
	protected override bool _NeedsQuotes(string name)
	{
		if((name.Length == 0) || (!(char.IsAsciiLetter(name[0]) || (name[0] == '_') || (name[0] == '#')))) { return true; }

		foreach(char i in name)
		{
			if(!(char.IsAsciiLetterOrDigit(i) || (i == '_') || (i == '@') || (i == '#') || (i == '$'))) { return true; }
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
	/// <remarks>Returns the dialect of Transact-SQL: <c>APPLY</c>, <c>OFFSET … FETCH NEXT</c>, <c>CREATE OR ALTER</c>, <c>EXEC</c>
	///          and the DDL statements of SQL Server.</remarks>
	public override SqlCompletionDialect CompletionDialect
	{
		get { return _SqlServerCompletionDialect.Instance; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> CompoundStatementKeywords
	{
		get { return _CompoundStatementKeywords; }
	}


	/// <inheritdoc/>
	/// <remarks>See the remarks of the class.</remarks>
	public override IReadOnlyList<SqlStatement> Split(string script)
	{
		ArgumentNullException.ThrowIfNull(script);

		List<SqlStatement> rval = [];
		List<SqlToken> batch = [];
		string prefix = ClientCommandPrefix;
		bool statementStart = true;
		int skip = 0;

		foreach(SqlToken i in Tokenize(script))
		{
			if(i.Start < skip) { continue; }
			if((i.Kind == SqlTokenKind.WHITESPACE) || (i.Kind == SqlTokenKind.COMMENT)) { continue; }

			if(_IsWord(i) && _IsLineStart(script, i.Start) && _Is(script, i, "GO"))
			{
				int eol = _GetLineEnd(script, i.Start);
				if(_ParseGoLine(script[i.Start..eol]) is int count)
				{
					List<SqlStatement> statements = _AddBatch(script, batch, rval);
					if((count > 1) && (statements.Count > 0))
					{
						string line = script[i.Start..eol].TrimEnd();
						SqlStatement go = new(line, i.Start, line.Length, SqlStatementKind.OTHER, GO_VERB);
						_Repeats.AddOrUpdate(go, statements);
						rval.Add(go);
					}
					batch = [];
					statementStart = true;
					skip = eol;
					continue;
				}
			}

			if(_IsSqlCmd(script, i))
			{
				_AddBatch(script, batch, rval);
				batch = [];

				int eol = _GetLineEnd(script, i.Start);
				string line = script[i.Start..eol].TrimEnd();
				rval.Add(new SqlStatement(line, i.Start, line.Length, SqlStatementKind.OTHER, SQLCMD_VERB));
				statementStart = true;
				skip = eol;
				continue;
			}

			if(statementStart && (prefix.Length > 0) && (string.CompareOrdinal(script, i.Start, prefix, 0, prefix.Length) == 0) &&
			   ((i.Start + prefix.Length) < script.Length) && char.IsLetter(script[i.Start + prefix.Length]))
			{
				_AddBatch(script, batch, rval);
				batch = [];

				int eol = _GetLineEnd(script, i.Start);
				foreach(SqlStatement j in base.Split(script[i.Start..eol]))
				{
					rval.Add(new SqlStatement(j.Text, j.Start + i.Start, j.Length, j.Kind, j.Verb) { SqlOffset = j.SqlOffset });
				}
				skip = eol;
				continue;
			}

			batch.Add(i);
			statementStart = (i.Kind == SqlTokenKind.DELIMITER);
		}

		_AddBatch(script, batch, rval);
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>sqlcmd commands are no bind variables: references on lines that start with a sqlcmd command
	///          (<c>:setvar</c> and so on) are not returned.</remarks>
	public override IReadOnlyList<SqlBindReference> GetBindReferences(string text, string prefixes)
	{
		IReadOnlyList<SqlBindReference> rval = base.GetBindReferences(text, prefixes);
		if(rval.Count == 0) { return rval; }

		List<SqlToken> commands = Tokenize(text).Where(m => _IsSqlCmd(text, m)).ToList();
		if(commands.Count == 0) { return rval; }

		return rval.Where(m => !commands.Any(c => (m.Start >= c.Start) && (m.Start < _GetLineEnd(text, c.Start)))).ToList();
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>SAVE TRANSACTION name</c>.</remarks>
	public override string? GetSavepointStatement(string name)
	{
		ArgumentException.ThrowIfNullOrEmpty(name);
		return ("SAVE TRANSACTION " + name);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>ROLLBACK TRANSACTION name</c>.</remarks>
	public override string? GetRollbackToSavepointStatement(string name)
	{
		ArgumentException.ThrowIfNullOrEmpty(name);
		return ("ROLLBACK TRANSACTION " + name);
	}


	/// <inheritdoc/>
	/// <remarks>SQL Server cannot release savepoints; returns NULL.</remarks>
	public override string? GetReleaseSavepointStatement(string name)
	{
		ArgumentException.ThrowIfNullOrEmpty(name);
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>Strings with characters outside ASCII are written as <c>N'…'</c>, binary values as <c>0x…</c>. Dates are written
	///          as <c>'yyyyMMdd'</c>, which every date type reads regardless of the language of the session; times with more
	///          precision than <c>datetime</c> keeps as <c>CAST('…' AS datetime2(7))</c>, values with offset as
	///          <c>CAST('…' AS datetimeoffset(7))</c>; times of day and time spans as <c>'hh:mm:ss.fffffff'</c>.</remarks>
	public override string FormatLiteral(object? value)
	{
		switch(value)
		{
			case string s when s.Any(m => m > '~'):
				return "N'" + s.Replace("'", "''") + "'";
			case char ch when (ch > '~'):
				return "N'" + ((ch == '\'') ? "''" : ch.ToString()) + "'";
			case byte[] bytes:
				return "0x" + Convert.ToHexString(bytes);
			case DateTime dt:
				if(dt.TimeOfDay == TimeSpan.Zero) { return "'" + dt.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "'"; }
				if((dt.Ticks % TimeSpan.TicksPerMillisecond) == 0) { return "'" + dt.ToString("yyyy-MM-ddTHH:mm:ss.fff", CultureInfo.InvariantCulture) + "'"; }
				return "CAST('" + dt.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture) + "' AS datetime2(7))";
			case DateTimeOffset dto:
				return "CAST('" + dto.ToString("yyyy-MM-ddTHH:mm:ss.fffffffzzz", CultureInfo.InvariantCulture) + "' AS datetimeoffset(7))";
			case DateOnly da:
				return "'" + da.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "'";
			case TimeOnly ti:
				return "'" + ti.ToString("HH:mm:ss.fffffff", CultureInfo.InvariantCulture) + "'";
			case TimeSpan ts when ((ts >= TimeSpan.Zero) && (ts < TimeSpan.FromDays(1))):
				return "'" + ts.ToString(@"hh\:mm\:ss\.fffffff", CultureInfo.InvariantCulture) + "'";
		}
		return base.FormatLiteral(value);
	}


	/// <inheritdoc/>
	/// <remarks><c>text</c>, <c>ntext</c>, <c>image</c>, <c>xml</c>, the spatial types, <c>json</c> and <c>vector</c> cannot be
	///          compared with <c>=</c>, floating point values not reliably.</remarks>
	public override bool IsComparable(SqlColumn column)
	{
		ArgumentNullException.ThrowIfNull(column);

		string type = column.DataTypeName.Trim();
		if(_IncomparableTypes.Any(m => type.Equals(m, StringComparison.OrdinalIgnoreCase) || type.EndsWith("." + m, StringComparison.OrdinalIgnoreCase))) { return false; }
		return base.IsComparable(column);
	}
}
