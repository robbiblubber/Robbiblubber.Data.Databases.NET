namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Globalization;
using System.Text.RegularExpressions;



/// <summary>This class provides a base implementation for the SQL languages of the MySQL family (MySQL and MariaDB).</summary>
/// <remarks><para>The base class implements what both products share: identifiers in backticks, strings in <c>'…'</c> and
///          <c>"…"</c> with backslash escapes, comments with <c>#</c>, <c>-- </c> (only with a space or control character after
///          the dashes) and <c>/* */</c>, executable comments (<c>/*! … */</c>, <c>/*M! … */</c>), whose content is SQL,
///          user and system variables (<c>@name</c>, <c>@@name</c>) and bind variables with <c>:</c> and <c>$</c> (<c>@</c> is
///          taken by user variables).</para>
///          <para>Scripts can change the delimiter with <c>DELIMITER</c> at the beginning of a line, as in the command line client;
///          without it, the bodies of <c>CREATE PROCEDURE</c>, <c>FUNCTION</c>, <c>TRIGGER</c> and <c>EVENT</c> are kept together
///          from <c>BEGIN</c> to the matching <c>END</c>, and so is a compound statement <c>BEGIN NOT ATOMIC … END</c>.</para>
///          <para>DDL commits the open transaction (<see cref="DdlCommitsTransaction"/>).</para>
///          <para>The derived languages add the keywords, data types and functions of their product.</para></remarks>
public abstract class MySqlBaseLanguage: SqlLanguageBase, ISqlLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Verb of the statements for <c>DELIMITER</c> lines (<see cref="Split"/>).</summary>
	public const string DELIMITER_VERB = "DELIMITER";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of a <c>DELIMITER</c> command at the beginning of a line.</summary>
	private static readonly Regex _DelimiterPattern = new(@"^[ \t]*DELIMITER[ \t]+\S", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);

	/// <summary>Pattern of a value of the type <c>TIME</c>: <c>[-][D ]H:MM[:SS[.ffffff]]</c>, hours up to 838.</summary>
	private static readonly Regex _TimePattern = new(@"^(?<neg>-)?(?:(?<d>\d+)\s+)?(?<h>\d+):(?<m>\d{1,2})(?::(?<s>\d{1,2})(?:[.,](?<f>\d{1,6}))?)?$", RegexOptions.CultureInvariant);

	/// <summary>Largest value of the type <c>TIME</c>.</summary>
	private static readonly TimeSpan _MaxTime = new(838, 59, 59);

	/// <summary>Kinds of statements whose bodies are blocks.</summary>
	private static readonly HashSet<string> _RoutineKinds = new(["PROCEDURE", "FUNCTION", "TRIGGER", "EVENT", "PACKAGE"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Statements that end with <c>END</c> and their keyword, but do not open a block when they begin.</summary>
	private static readonly HashSet<string> _EndKeywords = new(["IF", "LOOP", "WHILE", "REPEAT", "FOR"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Keywords that start a statement.</summary>
	private static readonly IReadOnlyList<string> _StatementKeywords =
	[
		"SELECT", "INSERT INTO", "UPDATE", "DELETE FROM", "REPLACE INTO", "WITH", "TABLE", "VALUES", "CREATE", "ALTER", "DROP",
		"TRUNCATE TABLE", "RENAME TABLE", "START TRANSACTION", "BEGIN", "COMMIT", "ROLLBACK", "SAVEPOINT", "RELEASE SAVEPOINT",
		"SET", "USE", "CALL", "DO", "SHOW", "DESCRIBE", "EXPLAIN", "ANALYZE TABLE", "OPTIMIZE TABLE", "CHECK TABLE",
		"CHECKSUM TABLE", "REPAIR TABLE", "LOAD DATA", "GRANT", "REVOKE", "LOCK TABLES", "UNLOCK TABLES", "FLUSH", "KILL",
		"PREPARE", "EXECUTE", "DEALLOCATE PREPARE", "SIGNAL", "RESIGNAL", "DELIMITER"
	];

	/// <summary>Keywords that start a statement in a compound statement.</summary>
	private static readonly IReadOnlyList<string> _CompoundStatementKeywords =
	[
		"SET", "IF", "ELSEIF", "ELSE", "CASE", "WHEN", "WHILE", "REPEAT", "UNTIL", "LOOP", "BEGIN", "DECLARE", "CALL", "LEAVE",
		"ITERATE", "SIGNAL SQLSTATE", "RESIGNAL", "END", "END IF", "END CASE", "END WHILE", "END REPEAT", "END LOOP"
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected static members                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reserved words of MySQL and MariaDB; names that are reserved words are quoted.</summary>
	protected static readonly IReadOnlyList<string> _ReservedWords =
	[
		"ACCESSIBLE", "ADD", "ALL", "ALTER", "ANALYZE", "AND", "AS", "ASC", "ASENSITIVE", "BEFORE", "BETWEEN", "BIGINT", "BINARY", "BLOB",
		"BOTH", "BY", "CALL", "CASCADE", "CASE", "CHANGE", "CHAR", "CHARACTER", "CHECK", "COLLATE", "COLUMN", "CONDITION", "CONSTRAINT",
		"CONTINUE", "CONVERT", "CREATE", "CROSS", "CUBE", "CUME_DIST", "CURRENT_DATE", "CURRENT_ROLE", "CURRENT_TIME", "CURRENT_TIMESTAMP",
		"CURRENT_USER", "CURSOR", "DATABASE", "DATABASES", "DAY_HOUR", "DAY_MICROSECOND", "DAY_MINUTE", "DAY_SECOND", "DEC", "DECIMAL",
		"DECLARE", "DEFAULT", "DELAYED", "DELETE", "DELETE_DOMAIN_ID", "DENSE_RANK", "DESC", "DESCRIBE", "DETERMINISTIC", "DISTINCT",
		"DISTINCTROW", "DIV", "DO_DOMAIN_IDS", "DOUBLE", "DROP", "DUAL", "EACH", "ELSE", "ELSEIF", "EMPTY", "ENCLOSED", "ESCAPED",
		"EXCEPT", "EXISTS", "EXIT", "EXPLAIN", "FALSE", "FETCH", "FIRST_VALUE", "FLOAT", "FLOAT4", "FLOAT8", "FOR", "FORCE", "FOREIGN",
		"FROM", "FULLTEXT", "FUNCTION", "GENERAL", "GENERATED", "GET", "GRANT", "GROUP", "GROUPING", "GROUPS", "HAVING", "HIGH_PRIORITY",
		"HOUR_MICROSECOND", "HOUR_MINUTE", "HOUR_SECOND", "IF", "IGNORE", "IGNORE_DOMAIN_IDS", "IGNORE_SERVER_IDS", "IN", "INDEX",
		"INFILE", "INNER", "INOUT", "INSENSITIVE", "INSERT", "INT", "INT1", "INT2", "INT3", "INT4", "INT8", "INTEGER", "INTERSECT",
		"INTERVAL", "INTO", "IO_AFTER_GTIDS", "IO_BEFORE_GTIDS", "IS", "ITERATE", "JOIN", "JSON_TABLE", "KEY", "KEYS", "KILL", "LAG",
		"LAST_VALUE", "LATERAL", "LEAD", "LEADING", "LEAVE", "LEFT", "LIKE", "LIMIT", "LINEAR", "LINES", "LOAD", "LOCALTIME",
		"LOCALTIMESTAMP", "LOCK", "LONG", "LONGBLOB", "LONGTEXT", "LOOP", "LOW_PRIORITY", "MASTER_BIND", "MASTER_HEARTBEAT_PERIOD",
		"MASTER_SSL_VERIFY_SERVER_CERT", "MATCH", "MAXVALUE", "MEDIUMBLOB", "MEDIUMINT", "MEDIUMTEXT", "MIDDLEINT", "MINUTE_MICROSECOND",
		"MINUTE_SECOND", "MOD", "MODIFIES", "NATURAL", "NOT", "NO_WRITE_TO_BINLOG", "NTH_VALUE", "NTILE", "NULL", "NUMERIC", "OF",
		"OFFSET", "ON", "OPTIMIZE", "OPTIMIZER_COSTS", "OPTION", "OPTIONALLY", "OR", "ORDER", "OUT", "OUTER", "OUTFILE", "OVER",
		"PAGE_CHECKSUM", "PARSE_VCOL_EXPR", "PARTITION", "PERCENT_RANK", "POSITION", "PRECISION", "PRIMARY", "PROCEDURE", "PURGE",
		"RANGE", "RANK", "READ", "READS", "READ_WRITE", "REAL", "RECURSIVE", "REF_SYSTEM_ID", "REFERENCES", "REGEXP", "RELEASE",
		"RENAME", "REPEAT", "REPLACE", "REQUIRE", "RESIGNAL", "RESTRICT", "RETURN", "RETURNING", "REVOKE", "RIGHT", "RLIKE", "ROW",
		"ROW_NUMBER", "ROWS", "SCHEMA", "SCHEMAS", "SECOND_MICROSECOND", "SELECT", "SENSITIVE", "SEPARATOR", "SET", "SHOW", "SIGNAL",
		"SLOW", "SMALLINT", "SPATIAL", "SPECIFIC", "SQL", "SQL_BIG_RESULT", "SQL_CALC_FOUND_ROWS", "SQL_SMALL_RESULT", "SQLEXCEPTION",
		"SQLSTATE", "SQLWARNING", "SSL", "STARTING", "STATS_AUTO_RECALC", "STATS_PERSISTENT", "STATS_SAMPLE_PAGES", "STORED",
		"STRAIGHT_JOIN", "SYSTEM", "TABLE", "TERMINATED", "THEN", "TINYBLOB", "TINYINT", "TINYTEXT", "TO", "TRAILING", "TRIGGER",
		"TRUE", "UNDO", "UNION", "UNIQUE", "UNLOCK", "UNSIGNED", "UPDATE", "USAGE", "USE", "USING", "UTC_DATE", "UTC_TIME",
		"UTC_TIMESTAMP", "VALUES", "VARBINARY", "VARCHAR", "VARCHARACTER", "VARYING", "VIRTUAL", "WHEN", "WHERE", "WHILE", "WINDOW",
		"WITH", "WRITE", "XOR", "YEAR_MONTH", "ZEROFILL"
	];


	/// <summary>Keywords of MySQL and MariaDB that are not reserved.</summary>
	protected static readonly IReadOnlyList<string> _CommonKeywords =
	[
		"ACTION", "ADMIN", "AFTER", "AGAINST", "AGGREGATE", "ALGORITHM", "ALWAYS", "ANY", "AT", "AUTO_INCREMENT", "AUTOCOMMIT",
		"AVG_ROW_LENGTH", "BEGIN", "BTREE", "CACHE", "CASCADED", "CHAIN", "CHARSET", "CHECKSUM", "CLOSE", "COLUMNS", "COMMENT",
		"COMMIT", "COMMITTED", "COMPACT", "COMPRESSED", "COMPRESSION", "CONCURRENT", "CONNECTION", "CONSISTENT", "CONTAINS", "COPY",
		"DATA", "DEALLOCATE", "DEFINER", "DELAY_KEY_WRITE", "DELIMITER", "DIRECTORY", "DISABLE", "DISCARD", "DISK", "DO", "DUMPFILE",
		"DUPLICATE", "DYNAMIC", "ENABLE", "ENCRYPTION", "END", "ENDS", "ENGINE", "ENGINES", "ERRORS", "ESCAPE", "EVENT", "EVENTS",
		"EVERY", "EXCHANGE", "EXCLUSIVE", "EXECUTE", "EXPANSION", "EXPIRE", "EXTENDED", "FIELDS", "FILE", "FIRST", "FIXED", "FLUSH",
		"FOLLOWING", "FOLLOWS", "FORMAT", "FOUND", "FULL", "GLOBAL", "GRANTS", "HANDLER", "HASH", "HELP", "HOST", "HOSTS",
		"IDENTIFIED", "IMPORT", "INDEXES", "INPLACE", "INSERT_METHOD", "INSTALL", "INSTANT", "INVISIBLE", "INVOKER", "ISOLATION",
		"KEY_BLOCK_SIZE", "LANGUAGE", "LAST", "LESS", "LEVEL", "LIST", "LOCAL", "LOCKED", "LOGS", "MAX_ROWS", "MEMORY", "MERGE",
		"MESSAGE_TEXT", "MIN_ROWS", "MODE", "MODIFY", "NAMES", "NEVER", "NEXT", "NO", "NONE", "NOWAIT", "NULLS", "ONLY", "OPEN",
		"OPTIONS", "OTHERS", "OWNER", "PACK_KEYS", "PARSER", "PARTIAL", "PARTITIONING", "PARTITIONS", "PASSWORD", "PERSIST",
		"PERSIST_ONLY", "PLUGIN", "PLUGINS", "PRECEDES", "PRECEDING", "PREPARE", "PRESERVE", "PREV", "PRIVILEGES", "PROCESS",
		"PROCESSLIST", "PROFILE", "PROFILES", "PROXY", "QUERY", "QUICK", "REBUILD", "REDUNDANT", "RELAY", "RELOAD", "REMOVE",
		"REORGANIZE", "REPAIR", "REPEATABLE", "REPLICA", "REPLICATION", "RESET", "RESTART", "RESUME", "RETURNS", "REUSE", "ROLE",
		"ROLLBACK", "ROLLUP", "ROUTINE", "ROW_FORMAT", "SAVEPOINT", "SCHEDULE", "SECURITY", "SERIALIZABLE", "SERVER", "SESSION",
		"SHARE", "SHARED", "SHUTDOWN", "SIMPLE", "SKIP", "SLAVE", "SNAPSHOT", "SOME", "SONAME", "SOUNDS", "SOURCE", "SQL_BUFFER_RESULT",
		"SQL_NO_CACHE", "SQL_THREAD", "START", "STARTS", "STATS", "STATUS", "STOP", "STORAGE", "SUBPARTITION", "SUBPARTITIONS",
		"SUPER", "SUSPEND", "SWAPS", "SWITCHES", "TABLES", "TABLESPACE", "TEMPORARY", "TEMPTABLE", "THAN", "TIES", "TRANSACTION",
		"TRIGGERS", "TRUNCATE", "TYPE", "UNBOUNDED", "UNCOMMITTED", "UNDEFINED", "UNINSTALL", "UNKNOWN", "UNTIL", "UPGRADE", "USER",
		"USER_RESOURCES", "VALIDATION", "VALUE", "VARIABLES", "VIEW", "VISIBLE", "WAIT", "WARNINGS", "WITHOUT", "WORK", "WRAPPER",
		"X509", "XA", "XID", "XML"
	];


	/// <summary>Data types of MySQL and MariaDB.</summary>
	protected static readonly IReadOnlyList<string> _CommonDataTypes =
	[
		"BIGINT", "BINARY", "BIT", "BLOB", "BOOL", "BOOLEAN", "CHAR", "CHARACTER", "DATE", "DATETIME", "DEC", "DECIMAL", "DOUBLE",
		"ENUM", "FIXED", "FLOAT", "GEOMETRY", "GEOMETRYCOLLECTION", "INT", "INTEGER", "JSON", "LINESTRING", "LONGBLOB", "LONGTEXT",
		"MEDIUMBLOB", "MEDIUMINT", "MEDIUMTEXT", "MULTILINESTRING", "MULTIPOINT", "MULTIPOLYGON", "NATIONAL", "NCHAR", "NUMERIC",
		"NVARCHAR", "POINT", "POLYGON", "PRECISION", "REAL", "SERIAL", "SET", "SIGNED", "SMALLINT", "TEXT", "TIME", "TIMESTAMP",
		"TINYBLOB", "TINYINT", "TINYTEXT", "UNSIGNED", "VARBINARY", "VARCHAR", "VARYING", "YEAR", "ZEROFILL"
	];


	/// <summary>Functions with a syntax of their own, which the signature files do not list.</summary>
	protected static readonly IReadOnlyList<string> _SyntaxFunctions =
	[
		"CAST", "CONVERT", "EXTRACT", "POSITION", "SUBSTRING", "TRIM", "MATCH", "INTERVAL", "CHAR", "IF", "VALUES"
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reserved words.</summary>
	private readonly HashSet<string> _Reserved = new(_ReservedWords, StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Language key.</param>
	/// <param name="keywords">Keywords of the product beside <see cref="_ReservedWords"/> and <see cref="_CommonKeywords"/>.</param>
	/// <param name="dataTypes">Data types of the product beside <see cref="_CommonDataTypes"/>.</param>
	/// <param name="functions">Names of the functions of the product beside those of <c>mysqlbase.functions</c>.</param>
	protected MySqlBaseLanguage(string key, IEnumerable<string> keywords, IEnumerable<string> dataTypes, IEnumerable<string> functions):
			  base(key, [.. _ReservedWords, .. _CommonKeywords, .. keywords], [.. _CommonDataTypes, .. dataTypes],
				   [.. _SyntaxFunctions, .. _ReadSignatures(typeof(MySqlBaseLanguage).Assembly, "mysqlbase.functions").Select(m => m.Name), .. functions])
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Parses a value of the type <c>TIME</c>.</summary>
	/// <param name="text">Text, for example <c>-12:30</c>, <c>838:59:59</c> or <c>1 02:00:00.5</c>.</param>
	/// <param name="value">Value.</param>
	/// <returns>Returns TRUE if the text is a time between -838:59:59 and 838:59:59, otherwise returns FALSE.</returns>
	private static bool _TryParseTime(string text, out TimeSpan value)
	{
		value = TimeSpan.Zero;
		Match m = _TimePattern.Match(text);
		if(!m.Success) { return false; }

		try
		{
			long hours = long.Parse(m.Groups["h"].Value, CultureInfo.InvariantCulture);
			if(m.Groups["d"].Success) { hours += (long.Parse(m.Groups["d"].Value, CultureInfo.InvariantCulture) * 24); }
			int minutes = int.Parse(m.Groups["m"].Value, CultureInfo.InvariantCulture);
			int seconds = (m.Groups["s"].Success ? int.Parse(m.Groups["s"].Value, CultureInfo.InvariantCulture) : 0);
			if((minutes > 59) || (seconds > 59)) { return false; }

			long ticks = (m.Groups["f"].Success ? long.Parse(m.Groups["f"].Value.PadRight(7, '0'), CultureInfo.InvariantCulture) : 0);
			value = (TimeSpan.FromHours(hours) + new TimeSpan(0, minutes, seconds) + TimeSpan.FromTicks(ticks));
			if(value > _MaxTime) { return false; }
			if(m.Groups["neg"].Success) { value = value.Negate(); }
			return true;
		}
		catch(OverflowException) { return false; }
	}


	/// <summary>Parses a value of the type <c>BIT</c>.</summary>
	/// <param name="text">Text: binary (<c>b'101'</c>, <c>0b101</c>), hexadecimal (<c>x'1F'</c>, <c>0x1F</c>) or decimal.</param>
	/// <param name="value">Value.</param>
	/// <returns>Returns TRUE if the text is a value of 64 bits at most, otherwise returns FALSE.</returns>
	private static bool _TryParseBits(string text, out ulong value)
	{
		value = 0;
		string t = text.Trim();
		int radix = 10;

		if((t.Length > 3) && ((t[0] is 'b' or 'B') || (t[0] is 'x' or 'X')) && (t[1] == '\'') && (t[^1] == '\''))
		{
			radix = ((t[0] is 'b' or 'B') ? 2 : 16);
			t = t[2..^1];
		}
		else if((t.Length > 2) && (t[0] == '0') && (t[1] is 'b' or 'x'))
		{
			radix = ((t[1] == 'b') ? 2 : 16);
			t = t[2..];
		}
		if(t.Length == 0) { return false; }

		if(radix == 10) { return ulong.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out value); }
		if(radix == 16) { return ulong.TryParse(t, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value); }
		if((t.Length > 64) || t.Any(m => m is not ('0' or '1'))) { return false; }

		value = Convert.ToUInt64(t, 2);
		return true;
	}


	/// <summary>Gets if a token is a keyword or identifier with a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="token">Token.</param>
	/// <param name="keyword">Keyword.</param>
	/// <returns>Returns TRUE if the token is the keyword, otherwise returns FALSE.</returns>
	private static bool _Is(string text, SqlToken token, string keyword)
	{
		return (((token.Kind == SqlTokenKind.KEYWORD) || (token.Kind == SqlTokenKind.IDENTIFIER)) && (token.Length == keyword.Length) &&
				(string.Compare(text, token.Start, keyword, 0, keyword.Length, StringComparison.OrdinalIgnoreCase) == 0));
	}


	/// <summary>Gets if a token is one of a set of keywords.</summary>
	/// <param name="text">Text.</param>
	/// <param name="token">Token.</param>
	/// <param name="keywords">Keywords.</param>
	/// <returns>Returns TRUE if the token is one of the keywords, otherwise returns FALSE.</returns>
	private static bool _IsAny(string text, SqlToken token, HashSet<string> keywords)
	{
		return (((token.Kind == SqlTokenKind.KEYWORD) || (token.Kind == SqlTokenKind.IDENTIFIER)) && keywords.Contains(token.GetText(text)));
	}


	/// <summary>Gets the position after a string with backslash escapes.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position of the opening quote.</param>
	/// <returns>Returns the position after the closing quote, -1 if the string is not terminated.</returns>
	private static int _SkipString(string text, int position)
	{
		char close = text[position];
		for(int i = position + 1; i < text.Length; i++)
		{
			if(text[i] == '\\') { i++; continue; }
			if(text[i] != close) { continue; }
			if((i + 1 < text.Length) && (text[i + 1] == close)) { i++; continue; }
			return (i + 1);
		}
		return -1;
	}


	/// <summary>Gets if a character can be part of a variable name.</summary>
	/// <param name="c">Character.</param>
	/// <returns>Returns TRUE if the character can be part of a variable name, otherwise returns FALSE.</returns>
	private static bool _IsVariablePart(char c)
	{
		return (char.IsLetterOrDigit(c) || (c == '_') || (c == '$') || (c == '.'));
	}


	/// <summary>Gets if a position is at the beginning of a line, with only blanks before it.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns TRUE if only blanks are between the beginning of the line and the position.</returns>
	private static bool _IsLineStart(string text, int position)
	{
		for(int i = position - 1; i >= 0; i--)
		{
			if((text[i] == '\n') || (text[i] == '\r')) { return true; }
			if((text[i] != ' ') && (text[i] != '\t')) { return false; }
		}
		return true;
	}


	/// <summary>Gets the end of the line that contains a position.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the position of the line break, or the length of the text.</returns>
	private static int _GetLineEnd(string text, int position)
	{
		int rval = text.IndexOfAny(['\r', '\n'], position);
		return ((rval < 0) ? text.Length : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a statement is the definition of a routine, a trigger or an event, whose body can be a block.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">Significant tokens of the statement.</param>
	/// <returns>Returns TRUE for <c>CREATE [DEFINER = …] PROCEDURE|FUNCTION|TRIGGER|EVENT|PACKAGE</c>.</returns>
	private static bool _IsRoutine(string text, IReadOnlyList<SqlToken> tokens)
	{
		if((tokens.Count < 2) || (!(_Is(text, tokens[0], "CREATE") || _Is(text, tokens[0], "ALTER")))) { return false; }

		for(int i = 1; i < Math.Min(tokens.Count, 16); i++)
		{
			if(_IsAny(text, tokens[i], _RoutineKinds)) { return true; }
			if(_Is(text, tokens[i], "BEGIN")) { return false; }
		}
		return false;
	}


	/// <summary>Adds the statements of a part of a script that uses the delimiter <c>;</c>.</summary>
	/// <param name="script">Script.</param>
	/// <param name="start">Start of the part.</param>
	/// <param name="end">End of the part.</param>
	/// <param name="statements">Statements.</param>
	private void _SplitPart(string script, int start, int end, List<SqlStatement> statements)
	{
		if(end <= start) { return; }

		foreach(SqlStatement i in base.Split(script[start..end]))
		{
			statements.Add(new(i.Text, i.Start + start, i.Length, i.Kind, i.Verb) { SqlOffset = i.SqlOffset });
		}
	}


	/// <summary>Creates a statement that ends at a delimiter other than <c>;</c>.</summary>
	/// <param name="script">Script.</param>
	/// <param name="start">Start of the statement.</param>
	/// <param name="end">End of the statement.</param>
	/// <returns>Returns the statement, NULL if it has no significant tokens.</returns>
	private SqlStatement? _CreateStatement(string script, int start, int end)
	{
		string text = script[start..end];
		List<SqlToken> tokens = Tokenize(text).Where(m => (m.Kind != SqlTokenKind.WHITESPACE) && (m.Kind != SqlTokenKind.COMMENT)).ToList();
		while((tokens.Count > 0) && (tokens[^1].Kind == SqlTokenKind.DELIMITER)) { tokens.RemoveAt(tokens.Count - 1); }
		if(tokens.Count == 0) { return null; }

		text = text[tokens[0].Start..tokens[^1].End];
		int offset = tokens[0].Start;
		List<SqlToken> shifted = tokens.Select(m => new SqlToken(m.Kind, m.Start - offset, m.Length)).ToList();

		string verb = string.Empty;
		foreach(SqlToken i in shifted)
		{
			if((i.Kind == SqlTokenKind.KEYWORD) || (i.Kind == SqlTokenKind.IDENTIFIER))
			{
				verb = i.GetText(text).ToUpperInvariant();
				break;
			}
		}
		return new(text, start + offset, text.Length, _Classify(text, shifted, verb), verb);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlLanguageBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns backticks.</remarks>
	protected override IReadOnlyList<(char Open, char Close)> _IdentifierQuotes
	{
		get { return [('`', '`')]; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>?</c>, <c>:</c> and <c>$</c>; <c>@</c> starts user variables.</remarks>
	protected override string _ParameterPrefixes
	{
		get { return "?:$"; }
	}


	/// <inheritdoc/>
	/// <remarks>Reads the base functions from <c>mysqlbase.functions</c>; the derived languages add theirs.</remarks>
	protected override IEnumerable<SqlFunctionSignature> _GetSignatures()
	{
		return _ReadSignatures(typeof(MySqlBaseLanguage).Assembly, "mysqlbase.functions");
	}


	/// <inheritdoc/>
	protected override bool _TryReadToken(string text, int position, out SqlToken token)
	{
		char c = text[position];
		int next = position + 1;
		char n = ((next < text.Length) ? text[next] : '\0');

		switch(c)
		{
			case '#':
				token = new(SqlTokenKind.COMMENT, position, _GetLineEnd(text, position) - position);
				return true;
			case '-':
				if((n == '-') && (next + 1 < text.Length) && (!char.IsWhiteSpace(text[next + 1])) && (!char.IsControl(text[next + 1])))
				{
					token = new(SqlTokenKind.OPERATOR, position, 1);
					return true;
				}
				if((n == '>') && (next + 1 < text.Length) && (text[next + 1] == '>'))
				{
					token = new(SqlTokenKind.OPERATOR, position, 3);
					return true;
				}
				break;
			case '/':
				if(n == '*')
				{
					int i = next + 1;
					if((i < text.Length) && ((text[i] == 'M') || (text[i] == 'm')) && (i + 1 < text.Length) && (text[i + 1] == '!')) { i++; }
					if((i < text.Length) && (text[i] == '!'))
					{
						i++;
						while((i < text.Length) && char.IsAsciiDigit(text[i])) { i++; }
						token = new(SqlTokenKind.OPERATOR, position, i - position);
						return true;
					}
				}
				break;
			case '*':
				if(n == '/')
				{
					token = new(SqlTokenKind.OPERATOR, position, 2);
					return true;
				}
				break;
			case '\'':
			case '"':
				int end = _SkipString(text, position);
				token = ((end < 0) ? new(SqlTokenKind.UNKNOWN, position, text.Length - position) : new(SqlTokenKind.STRING, position, end - position));
				return true;
			case '@':
				int j = next;
				if((j < text.Length) && (text[j] == '@')) { j++; }
				int k = j;
				while((k < text.Length) && _IsVariablePart(text[k])) { k++; }
				if(k > j)
				{
					token = new(SqlTokenKind.IDENTIFIER, position, k - position);
					return true;
				}
				break;
		}

		token = default;
		return false;
	}


	/// <inheritdoc/>
	/// <remarks>In the definition of a routine, a trigger or an event, <c>BEGIN</c> opens a block and <c>END</c> closes it;
	///          <c>CASE</c> opens one as well. <c>END IF</c>, <c>END LOOP</c>, <c>END WHILE</c>, <c>END REPEAT</c> and
	///          <c>END FOR</c> close statements that did not open a block, so the keyword after <c>END</c> undoes the closing.
	///          <c>BEGIN NOT ATOMIC</c> starts a compound statement (MariaDB).</remarks>
	protected override int _GetBlockDepth(string text, IReadOnlyList<SqlToken> tokens, int depth)
	{
		SqlToken last = tokens[^1];
		SqlToken? previous = ((tokens.Count > 1) ? tokens[^2] : null);
		bool afterEnd = ((previous is SqlToken p) && _Is(text, p, "END"));

		if(depth == 0)
		{
			if((tokens.Count == 2) && _Is(text, tokens[0], "BEGIN") && _Is(text, last, "NOT")) { return 1; }
			if(!_IsRoutine(text, tokens)) { return 0; }
			if(_Is(text, last, "BEGIN")) { return 1; }
			if(afterEnd && _IsAny(text, last, _EndKeywords)) { return 1; }
			return 0;
		}

		if(_Is(text, last, "BEGIN")) { return (depth + 1); }
		if(_Is(text, last, "CASE")) { return (afterEnd ? depth : (depth + 1)); }
		if(_Is(text, last, "END")) { return (depth - 1); }
		if(afterEnd && _IsAny(text, last, _EndKeywords)) { return (depth + 1); }
		return depth;
	}


	/// <inheritdoc/>
	/// <remarks><c>START</c> is transaction control only with <c>TRANSACTION</c>, <c>BEGIN</c> not with <c>NOT ATOMIC</c>;
	///          <c>LOAD DATA</c> and <c>LOAD XML</c> are DML.</remarks>
	protected override SqlStatementKind _Classify(string text, IReadOnlyList<SqlToken> tokens, string verb)
	{
		switch(verb)
		{
			case "START":
				return (((tokens.Count > 1) && _Is(text, tokens[1], "TRANSACTION")) ? SqlStatementKind.TRANSACTION : SqlStatementKind.OTHER);
			case "BEGIN":
				return (((tokens.Count > 1) && _Is(text, tokens[1], "NOT")) ? SqlStatementKind.OTHER : SqlStatementKind.TRANSACTION);
			case "LOAD":
				return SqlStatementKind.DML;
		}
		return base._Classify(text, tokens, verb);
	}


	/// <inheritdoc/>
	/// <remarks>Names need quotes if they are reserved words, empty, start with a digit or contain characters other than ASCII
	///          letters, digits, <c>_</c> and <c>$</c>.</remarks>
	protected override bool _NeedsQuotes(string name)
	{
		if(name.Length == 0) { return true; }
		if(!(char.IsAsciiLetter(name[0]) || (name[0] == '_'))) { return true; }

		foreach(char i in name)
		{
			if(!(char.IsAsciiLetterOrDigit(i) || (i == '_') || (i == '$'))) { return true; }
		}
		return _Reserved.Contains(name);
	}


	/// <inheritdoc/>
	/// <remarks>Returns the statements of MySQL and MariaDB, for example <c>START TRANSACTION</c>, <c>SET</c>, <c>USE</c>,
	///          <c>CALL</c>, <c>SHOW</c> and <c>DELIMITER</c>.</remarks>
	public override IReadOnlyList<string> StatementKeywords
	{
		get { return _StatementKeywords; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns the statements of compound statements, for example <c>SET</c>, <c>IF</c>, <c>WHILE</c> and <c>DECLARE</c>.</remarks>
	public override IReadOnlyList<string> CompoundStatementKeywords
	{
		get { return _CompoundStatementKeywords; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>:</c>.</remarks>
	public override string DefaultBindPrefixes
	{
		get { return ":"; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns TRUE: DDL statements commit the open transaction.</remarks>
	public override bool DdlCommitsTransaction
	{
		get { return true; }
	}


	/// <inheritdoc/>
	/// <remarks>A line <c>DELIMITER x</c> changes the delimiter to <c>x</c> until the next such line; <c>DELIMITER ;</c> switches
	///          back. With <c>;</c>, the line must start a statement; with another delimiter, any line start counts and ends the
	///          open statement, as in the command line client. Another delimiter also ends a statement right after a word
	///          (<c>END$$</c>), but not in strings, quoted names and comments. The lines are returned as statements with the verb
	///          <see cref="DELIMITER_VERB"/>, which the interpreter does not send to the server but answers with a message.</remarks>
	public override IReadOnlyList<SqlStatement> Split(string script)
	{
		ArgumentNullException.ThrowIfNull(script);
		if(!_DelimiterPattern.IsMatch(script)) { return base.Split(script); }

		List<SqlStatement> rval = [];
		string delimiter = ";";
		string prefix = ClientCommandPrefix;
		int region = 0, start = -1, end = -1, pos = 0;
		bool boundary = true;

		while(pos < script.Length)
		{
			SqlToken t = Tokenize(script, pos).First();

			if((t.Kind == SqlTokenKind.WHITESPACE) || (t.Kind == SqlTokenKind.COMMENT))
			{
				pos = t.End;
				continue;
			}

			if((boundary || (delimiter != ";")) && _Is(script, t, "DELIMITER") && _IsLineStart(script, t.Start))
			{
				int eol = _GetLineEnd(script, t.End);
				string arg = script[t.End..eol].Trim();
				int blank = arg.IndexOfAny([' ', '\t']);
				if(blank > 0) { arg = arg[..blank]; }

				if(arg.Length > 0)
				{
					if(delimiter == ";") { _SplitPart(script, region, t.Start, rval); }
					else if((start >= 0) && (_CreateStatement(script, start, end) is SqlStatement open)) { rval.Add(open); }
					start = -1;

					string line = script[t.Start..eol].TrimEnd();
					rval.Add(new SqlStatement(line, t.Start, line.Length, SqlStatementKind.OTHER, DELIMITER_VERB));
					delimiter = arg;
					pos = region = eol;
					continue;
				}
			}

			if(delimiter == ";")
			{
				if(boundary && (prefix.Length > 0) && (string.CompareOrdinal(script, t.Start, prefix, 0, prefix.Length) == 0) &&
				   (t.Start + prefix.Length < script.Length) && char.IsLetter(script[t.Start + prefix.Length]))
				{
					pos = _GetLineEnd(script, t.Start);
					continue;
				}
				boundary = (t.Kind == SqlTokenKind.DELIMITER);
				pos = t.End;
				continue;
			}

			int at = (((t.Kind == SqlTokenKind.STRING) || (t.Kind == SqlTokenKind.QUOTED_IDENTIFIER) || (t.Kind == SqlTokenKind.COMMENT)) ? -1
					  : script.IndexOf(delimiter, t.Start, t.Length, StringComparison.Ordinal));
			if((at < 0) && (t.Length < delimiter.Length) && (string.CompareOrdinal(script, t.Start, delimiter, 0, delimiter.Length) == 0)) { at = t.Start; }
			if(at >= 0)
			{
				if(at > t.Start)
				{
					if(start < 0) { start = t.Start; }
					end = at;
				}
				if((start >= 0) && (_CreateStatement(script, start, end) is SqlStatement s)) { rval.Add(s); }
				start = -1;
				boundary = true;
				pos = at + delimiter.Length;
				continue;
			}

			if(boundary && (prefix.Length > 0) && (string.CompareOrdinal(script, t.Start, prefix, 0, prefix.Length) == 0) &&
			   (t.Start + prefix.Length < script.Length) && char.IsLetter(script[t.Start + prefix.Length]))
			{
				int eol = _GetLineEnd(script, t.Start);
				_SplitPart(script, t.Start, eol, rval);
				pos = eol;
				continue;
			}

			if(start < 0) { start = t.Start; }
			end = t.End;
			boundary = false;
			pos = t.End;
		}

		if(delimiter == ";") { _SplitPart(script, region, script.Length, rval); }
		else if((start >= 0) && (_CreateStatement(script, start, end) is SqlStatement s)) { rval.Add(s); }

		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Strings escape backslashes as well as quotes, booleans are <c>TRUE</c> and <c>FALSE</c>, date and time values are
	///          strings with microseconds at most; time spans are written in hours, minutes and seconds, as the type <c>TIME</c>
	///          expects; a <see cref="DateTimeOffset"/> is written with its local time, without the offset.</remarks>
	public override string FormatLiteral(object? value)
	{
		switch(value)
		{
			case string s:
				return ("'" + s.Replace("\\", "\\\\").Replace("'", "''") + "'");
			case char ch:
				return ((ch == '\\') ? "'\\\\'" : ((ch == '\'') ? "''''" : ("'" + ch + "'")));
			case bool b:
				return (b ? "TRUE" : "FALSE");
			case DateTime dt:
				return ("'" + dt.ToString("yyyy-MM-dd HH:mm:ss.FFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + "'");
			case DateTimeOffset dto:
				return ("'" + dto.DateTime.ToString("yyyy-MM-dd HH:mm:ss.FFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + "'");
			case TimeOnly ti:
				return ("'" + ti.ToString("HH:mm:ss.FFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + "'");
			case TimeSpan ts:
				TimeSpan d = ts.Duration();
				return ("'" + ((ts < TimeSpan.Zero) ? "-" : string.Empty) + ((long) d.TotalHours).ToString(CultureInfo.InvariantCulture) + ":" +
						d.ToString(@"mm\:ss\.FFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + "'");
		}
		return base.FormatLiteral(value);
	}


	/// <inheritdoc/>
	/// <remarks><para>Values of the type <c>TIME</c> can be negative and have up to 838 hours (<c>-12:30</c>, <c>838:59:59</c>);
	///          values of the type <c>BIT</c> can be written binary (<c>b'101'</c>, <c>0b101</c>), hexadecimal (<c>0x1F</c>) or
	///          decimal. Dates are read as <see cref="DateTime"/>, as the driver returns them; the other types are converted
	///          as by <see cref="SqlLanguageBase.ParseValue"/>, so <c>ENUM</c>, <c>SET</c> and <c>JSON</c> stay texts.</para></remarks>
	public override object? ParseValue(string text, SqlColumn column, IFormatProvider? provider = null)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(column);

		Type type = (Nullable.GetUnderlyingType(column.Type) ?? column.Type);
		if(type == typeof(TimeSpan)) { return (_TryParseTime(text.Trim(), out TimeSpan ts) ? ts : throw _FormatError(text, column)); }
		if((type == typeof(ulong)) && column.DataTypeName.StartsWith("BIT", StringComparison.OrdinalIgnoreCase))
		{
			return (_TryParseBits(text, out ulong bits) ? bits : throw _FormatError(text, column));
		}
		return base.ParseValue(text, column, provider);
	}


	/// <inheritdoc/>
	/// <remarks>Columns of the types <c>JSON</c> and of the spatial types are not comparable either.</remarks>
	public override bool IsComparable(SqlColumn column)
	{
		ArgumentNullException.ThrowIfNull(column);
		if(!base.IsComparable(column)) { return false; }

		string type = column.DataTypeName.ToUpperInvariant();
		return (!((type == "JSON") || type.Contains("GEOMETRY", StringComparison.Ordinal) || (type is "POINT" or "LINESTRING" or "POLYGON")));
	}
}
