namespace Robbiblubber.Data.Databases.H2;

using System.Globalization;



/// <summary>This class describes the SQL language of H2 2.x.</summary>
/// <remarks><para>H2 folds unquoted identifiers to upper case, so names that are not in upper case are quoted
///          (<see cref="SqlLanguageBase.QuoteIdentifier"/>), like the reserved words of H2. Strings can also be written in
///          dollar quotes (<c>$$…$$</c>), for example the Java source of <c>CREATE ALIAS</c>.</para>
///          <para>Parameters are written as <c>:name</c> or <c>?</c>; the connections translate named markers to positional
///          markers before a statement is sent to the host. <c>@name</c> is a session variable of H2, not a parameter.</para>
///          <para>DDL statements commit the open transaction. Date and time values are written as typed literals
///          (<c>TIMESTAMP '…'</c>), Booleans as <c>TRUE</c> and <c>FALSE</c>.</para></remarks>
public sealed class H2Language: SqlLanguageBase, ISqlLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reserved words of H2 2.x; identifiers with these names are quoted.</summary>
	private static readonly HashSet<string> _RESERVED = new(
	[
		"_ROWID_", "ALL", "AND", "ANY", "ARRAY", "AS", "ASYMMETRIC", "AUTHORIZATION", "BETWEEN", "BOTH", "CASE", "CAST", "CHECK",
		"CONSTRAINT", "CROSS", "CURRENT_CATALOG", "CURRENT_DATE", "CURRENT_PATH", "CURRENT_ROLE", "CURRENT_SCHEMA", "CURRENT_TIME",
		"CURRENT_TIMESTAMP", "CURRENT_USER", "DAY", "DEFAULT", "DISTINCT", "ELSE", "END", "EXCEPT", "EXISTS", "FALSE", "FETCH",
		"FOR", "FOREIGN", "FROM", "FULL", "GROUP", "GROUPS", "HAVING", "HOUR", "IF", "ILIKE", "IN", "INNER", "INTERSECT",
		"INTERVAL", "IS", "JOIN", "KEY", "LEADING", "LEFT", "LIKE", "LIMIT", "LOCALTIME", "LOCALTIMESTAMP", "MINUS", "MINUTE",
		"MONTH", "NATURAL", "NOT", "NULL", "OFFSET", "ON", "OR", "ORDER", "OVER", "PARTITION", "PRIMARY", "QUALIFY", "RANGE",
		"REGEXP", "RIGHT", "ROW", "ROWNUM", "ROWS", "SECOND", "SELECT", "SESSION_USER", "SET", "SOME", "SYMMETRIC", "SYSTEM_USER",
		"TABLE", "TO", "TOP", "TRAILING", "TRUE", "UESCAPE", "UNION", "UNIQUE", "UNKNOWN", "USER", "USING", "VALUE", "VALUES",
		"WHEN", "WHERE", "WINDOW", "WITH", "YEAR"
	], StringComparer.OrdinalIgnoreCase);


	/// <summary>Keywords of H2 2.x: the reserved words and the words of its statements.</summary>
	private static readonly string[] _H2Keywords =
	[
		.._RESERVED.Where(m => m != "_ROWID_"),
		"ACTION", "ADD", "ADMIN", "AFTER", "AGGREGATE", "ALIAS", "ALTER", "ALWAYS", "ANALYZE", "ASC", "BACKUP", "BEFORE", "BEGIN",
		"BY", "CACHE", "CACHED", "CALL", "CASCADE", "CHECKPOINT", "COLLATION", "COLUMN", "COMMENT", "COMMIT", "COMPRESSION",
		"CREATE", "CURRENT", "CYCLE", "DATABASE", "DEALLOCATE", "DEFERRABLE", "DELETE", "DESC", "DOMAIN", "DROP", "EACH",
		"ENCRYPTION", "EXCLUSIVE", "EXECUTE", "EXPLAIN", "FINAL", "FIRST", "FOLLOWING", "FORCE", "GENERATED", "GRANT", "HASH",
		"IDENTITY", "IGNORE", "IMMEDIATE", "INCREMENT", "INDEX", "INSERT", "INSTEAD", "INTO", "LAST", "LINKED", "LOCAL", "MATCHED",
		"MAXVALUE", "MEMORY", "MERGE", "MINVALUE", "NEW", "NEXT", "NO", "NOCACHE", "NOCHECK", "NOCYCLE", "NODATA", "NOPASSWORDS",
		"NOSETTINGS", "NULLS", "OF", "OLD", "ONLY", "OUTER", "PASSWORD", "PERSISTENT", "PRECEDING", "PREPARE", "QUERY", "READ",
		"RECURSIVE", "REFERENCES", "REFERENTIAL_INTEGRITY", "RELEASE", "RENAME", "REPEATABLE", "REPLACE", "RESTART", "RESTRICT",
		"REVOKE", "ROLE", "ROLLBACK", "RUNSCRIPT", "SAVEPOINT", "SCHEMA", "SCRIPT", "SEQUENCE", "SERIALIZABLE", "SESSION", "SHOW",
		"SHUTDOWN", "SIMPLE", "START", "SYNONYM", "TEMP", "TEMPORARY", "THEN", "TIES", "TRANSACTION", "TRIGGER", "TRUNCATE",
		"UNBOUNDED", "UPDATE", "VIEW", "WITHOUT", "WORK"
	];


	/// <summary>Data types of H2 2.x.</summary>
	private static readonly string[] _H2DataTypes =
	[
		"ARRAY", "BIGINT", "BINARY", "BLOB", "BOOLEAN", "CHAR", "CHARACTER", "CLOB", "DATE", "DECFLOAT", "DECIMAL", "DEC", "DOUBLE",
		"ENUM", "FLOAT", "GEOMETRY", "INT", "INTEGER", "INTERVAL", "JAVA_OBJECT", "JSON", "LARGE", "NUMERIC", "OBJECT", "PRECISION",
		"REAL", "SMALLINT", "TIME", "TIMESTAMP", "TINYINT", "UUID", "VARBINARY", "VARCHAR", "VARCHAR_IGNORECASE", "VARYING", "ZONE"
	];


	/// <summary>Built-in functions of H2 2.x.</summary>
	private static readonly string[] _H2Functions =
	[
		"abs", "acos", "any_value", "array_agg", "array_contains", "array_length", "array_slice", "ascii", "asin", "atan", "atan2",
		"avg", "bit_and_agg", "bit_length", "bit_or_agg", "bitand", "bitnot", "bitor", "bitxor", "bool_and", "bool_or",
		"cardinality", "casewhen", "ceiling", "char", "char_length", "coalesce", "concat", "concat_ws", "convert", "cos", "cot",
		"count", "csvread", "csvwrite", "cume_dist", "currval", "data_type_sql", "database_path", "date_trunc", "dateadd",
		"datediff", "day_of_month", "day_of_week", "day_of_year", "dayname", "db_object_id", "db_object_sql", "decode", "degrees",
		"dense_rank", "difference", "disk_space_used", "exp", "extract", "file_read", "file_write", "first_value", "floor",
		"formatdatetime", "greatest", "h2version", "hextoraw", "ifnull", "insert", "instr", "iso_week", "iso_year", "json_array",
		"json_arrayagg", "json_object", "json_objectagg", "lag", "last_value", "lead", "least", "length", "listagg", "ln",
		"locate", "lock_mode", "lock_timeout", "log", "log10", "lower", "lpad", "ltrim", "max", "median", "min", "mod", "mode",
		"monthname", "nextval", "nth_value", "ntile", "nullif", "nvl2", "octet_length", "parsedatetime", "percent_rank", "pi",
		"position", "power", "quarter", "quote_ident", "radians", "rand", "random_uuid", "rank", "rawtohex", "readonly",
		"regexp_like", "regexp_replace", "regexp_substr", "repeat", "replace", "round", "row_number", "rpad", "rtrim",
		"session_id", "sign", "sin", "soundex", "space", "sqrt", "stddev_pop", "stddev_samp", "stringdecode", "stringencode",
		"stringtoutf8", "substring", "sum", "tan", "to_char", "transaction_id", "translate", "trim", "trunc", "truncate_value",
		"unnest", "upper", "utf8tostring", "var_pop", "var_samp", "week"
	];


	/// <summary>Keywords that start a statement.</summary>
	private static readonly string[] _StatementKeywords =
	[
		"SELECT", "INSERT INTO", "UPDATE", "DELETE FROM", "MERGE INTO", "WITH", "VALUES", "TABLE", "CREATE", "DROP", "ALTER TABLE",
		"TRUNCATE TABLE", "COMMENT ON", "COMMIT", "ROLLBACK", "SAVEPOINT", "RELEASE SAVEPOINT", "EXPLAIN", "EXPLAIN ANALYZE",
		"CALL", "SCRIPT", "RUNSCRIPT FROM", "BACKUP TO", "SHOW", "SET", "GRANT", "REVOKE", "ANALYZE", "CHECKPOINT"
	];


	/// <summary>Verbs of statements that return rows.</summary>
	private static readonly HashSet<string> _QueryVerbs = new(["SHOW", "EXPLAIN", "SCRIPT", "CALL"], StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared instance.</summary>
	public static readonly H2Language Instance = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	private H2Language(): base("h2", _H2Keywords, _H2DataTypes, _H2Functions)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlLanguageBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks><c>?</c> and <c>:</c>; <c>@</c> starts session variables in H2.</remarks>
	protected override string _ParameterPrefixes
	{
		get { return "?:"; }
	}


	/// <inheritdoc/>
	/// <remarks>Reads the resource <c>h2.functions</c> of this assembly.</remarks>
	protected override IEnumerable<SqlFunctionSignature> _GetSignatures()
	{
		return _ReadSignatures(typeof(H2Language).Assembly, "h2.functions");
	}


	/// <inheritdoc/>
	/// <remarks>Reads dollar-quoted strings (<c>$$…$$</c>).</remarks>
	protected override bool _TryReadToken(string text, int position, out SqlToken token)
	{
		if((text[position] == '$') && ((position + 1) < text.Length) && (text[position + 1] == '$'))
		{
			int end = text.IndexOf("$$", position + 2, StringComparison.Ordinal);
			token = ((end < 0) ? new(SqlTokenKind.UNKNOWN, position, text.Length - position) : new(SqlTokenKind.STRING, position, end + 2 - position));
			return true;
		}

		token = default;
		return false;
	}


	/// <inheritdoc/>
	/// <remarks><c>SHOW</c>, <c>EXPLAIN</c>, <c>SCRIPT</c> and <c>CALL</c> are queries; everything else is classified by the base
	///          class.</remarks>
	protected override SqlStatementKind _Classify(string text, IReadOnlyList<SqlToken> tokens, string verb)
	{
		if(_QueryVerbs.Contains(verb)) { return SqlStatementKind.QUERY; }
		return base._Classify(text, tokens, verb);
	}


	/// <inheritdoc/>
	/// <remarks>Names that are not upper-case identifiers of ASCII letters, digits and underscores and the reserved words of H2
	///          need quotes.</remarks>
	protected override bool _NeedsQuotes(string name)
	{
		if(name.Length == 0) { return true; }
		if(!(char.IsAsciiLetterUpper(name[0]) || (name[0] == '_'))) { return true; }

		foreach(char i in name)
		{
			if(!(char.IsAsciiLetterUpper(i) || char.IsAsciiDigit(i) || (i == '_'))) { return true; }
		}
		return _RESERVED.Contains(name);
	}


	/// <inheritdoc/>
	public override string BindPrefixes
	{
		get { return ":"; }
	}


	/// <inheritdoc/>
	/// <remarks>H2 commits the open transaction before and after DDL statements.</remarks>
	public override bool DdlCommitsTransaction
	{
		get { return true; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> StatementKeywords
	{
		get { return _StatementKeywords; }
	}


	/// <inheritdoc/>
	/// <remarks>Booleans are written as <c>TRUE</c> and <c>FALSE</c>, date and time values as typed literals, GUIDs as
	///          <c>UUID '…'</c>.</remarks>
	public override string FormatLiteral(object? value)
	{
		return value switch
		{
			bool b => (b ? "TRUE" : "FALSE"),
			DateTime dt => ("TIMESTAMP '" + dt.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + "'"),
			DateTimeOffset dto => ("TIMESTAMP WITH TIME ZONE '" + dto.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') +
								   dto.ToString("zzz", CultureInfo.InvariantCulture) + "'"),
			DateOnly da => ("DATE '" + da.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "'"),
			TimeOnly ti => ("TIME '" + ti.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + "'"),
			Guid g => ("UUID '" + g.ToString("D") + "'"),
			_ => base.FormatLiteral(value)
		};
	}
}
