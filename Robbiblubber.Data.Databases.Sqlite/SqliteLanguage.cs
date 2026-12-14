namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class describes the SQL language of SQLite.</summary>
/// <remarks><para>In addition to ANSI SQL, SQLite accepts identifiers in <c>[…]</c> and <c>`…`</c>, blob literals
///          <c>X'…'</c> and parameters with <c>$</c>. The body of a trigger (<c>BEGIN … END</c>) contains statements with
///          delimiters that do not split.</para>
///          <para>The keywords are the keywords listed in the SQLite documentation.</para></remarks>
public sealed class SqliteLanguage: SqlLanguageBase, ISqlLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>SQLite keywords.</summary>
	private static readonly string[] _SqliteKeywords =
	[
		"ABORT", "ACTION", "ADD", "AFTER", "ALL", "ALTER", "ALWAYS", "ANALYZE", "AND", "AS", "ASC", "ATTACH", "AUTOINCREMENT",
		"BEFORE", "BEGIN", "BETWEEN", "BY", "CASCADE", "CASE", "CAST", "CHECK", "COLLATE", "COLUMN", "COMMIT", "CONFLICT",
		"CONSTRAINT", "CREATE", "CROSS", "CURRENT", "CURRENT_DATE", "CURRENT_TIME", "CURRENT_TIMESTAMP", "DATABASE", "DEFAULT",
		"DEFERRABLE", "DEFERRED", "DELETE", "DESC", "DETACH", "DISTINCT", "DO", "DROP", "EACH", "ELSE", "END", "ESCAPE", "EXCEPT",
		"EXCLUDE", "EXCLUSIVE", "EXISTS", "EXPLAIN", "FAIL", "FILTER", "FIRST", "FOLLOWING", "FOR", "FOREIGN", "FROM", "FULL",
		"GENERATED", "GLOB", "GROUP", "GROUPS", "HAVING", "IF", "IGNORE", "IMMEDIATE", "IN", "INDEX", "INDEXED", "INITIALLY",
		"INNER", "INSERT", "INSTEAD", "INTERSECT", "INTO", "IS", "ISNULL", "JOIN", "KEY", "LAST", "LEFT", "LIKE", "LIMIT", "MATCH",
		"MATERIALIZED", "NATURAL", "NO", "NOT", "NOTHING", "NOTNULL", "NULL", "NULLS", "OF", "OFFSET", "ON", "OR", "ORDER",
		"OTHERS", "OUTER", "OVER", "PARTITION", "PLAN", "PRAGMA", "PRECEDING", "PRIMARY", "QUERY", "RAISE", "RANGE", "RECURSIVE",
		"REFERENCES", "REGEXP", "REINDEX", "RELEASE", "RENAME", "REPLACE", "RESTRICT", "RETURNING", "RIGHT", "ROLLBACK", "ROW",
		"ROWS", "SAVEPOINT", "SELECT", "SET", "TABLE", "TEMP", "TEMPORARY", "THEN", "TIES", "TO", "TRANSACTION", "TRIGGER",
		"UNBOUNDED", "UNION", "UNIQUE", "UPDATE", "USING", "VACUUM", "VALUES", "VIEW", "VIRTUAL", "WHEN", "WHERE", "WINDOW",
		"WITH", "WITHOUT"
	];

	/// <summary>SQLite data types, including the type names SQLite derives an affinity from.</summary>
	private static readonly string[] _SqliteDataTypes =
	[
		"ANY", "BIGINT", "BLOB", "BOOLEAN", "CHAR", "CHARACTER", "CLOB", "DATE", "DATETIME", "DECIMAL", "DOUBLE", "FLOAT", "INT",
		"INT2", "INT8", "INTEGER", "MEDIUMINT", "NATIVE", "NCHAR", "NUMERIC", "NVARCHAR", "PRECISION", "REAL", "SMALLINT", "TEXT",
		"TINYINT", "UNSIGNED", "VARCHAR", "VARYING"
	];

	/// <summary>SQLite built-in functions: core, date and time, math, JSON, aggregate and window functions.</summary>
	private static readonly string[] _SqliteFunctions =
	[
		"abs", "changes", "char", "coalesce", "concat", "concat_ws", "format", "glob", "hex", "ifnull", "iif", "instr",
		"last_insert_rowid", "length", "like", "likelihood", "likely", "load_extension", "lower", "ltrim", "max", "min", "nullif",
		"octet_length", "printf", "quote", "random", "randomblob", "replace", "round", "rtrim", "sign", "soundex",
		"sqlite_compileoption_get", "sqlite_compileoption_used", "sqlite_offset", "sqlite_source_id", "sqlite_version", "substr",
		"substring", "total_changes", "trim", "typeof", "unhex", "unicode", "unlikely", "upper", "zeroblob",
		"date", "time", "datetime", "julianday", "unixepoch", "strftime", "timediff",
		"acos", "acosh", "asin", "asinh", "atan", "atan2", "atanh", "ceil", "ceiling", "cos", "cosh", "degrees", "exp", "floor",
		"ln", "log", "log10", "log2", "mod", "pi", "pow", "power", "radians", "sin", "sinh", "sqrt", "tan", "tanh", "trunc",
		"json", "jsonb", "json_array", "jsonb_array", "json_array_length", "json_error_position", "json_extract", "jsonb_extract",
		"json_insert", "jsonb_insert", "json_object", "jsonb_object", "json_patch", "jsonb_patch", "json_pretty", "json_remove",
		"jsonb_remove", "json_replace", "jsonb_replace", "json_set", "jsonb_set", "json_type", "json_valid", "json_quote",
		"json_group_array", "jsonb_group_array", "json_group_object", "jsonb_group_object", "json_each", "json_tree",
		"avg", "count", "group_concat", "string_agg", "sum", "total",
		"row_number", "rank", "dense_rank", "percent_rank", "cume_dist", "ntile", "lag", "lead", "first_value", "last_value",
		"nth_value"
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared instance.</summary>
	public static readonly SqliteLanguage Instance = new(true);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static members                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Instance that does not write <c>RETURNING</c> clauses, for drivers that cannot read their rows.</summary>
	/// <remarks>Used by the provider as guest of ODBC: the SQLite ODBC driver executes <c>INSERT … RETURNING</c>, but its rows
	///          cannot be fetched.</remarks>
	internal static readonly SqliteLanguage _WithoutReturning = new(false);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if <c>RETURNING</c> is used.</summary>
	private readonly bool _Returning;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="returning">Determines if <c>RETURNING</c> is used.</param>
	private SqliteLanguage(bool returning): base("sqlite", _SqliteKeywords, _SqliteDataTypes, _SqliteFunctions)
	{
		_Returning = returning;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a token is a keyword with a text.</summary>
	/// <param name="text">Script.</param>
	/// <param name="token">Token.</param>
	/// <param name="keyword">Keyword in upper case.</param>
	/// <returns>Returns TRUE if the token is the keyword, otherwise returns FALSE.</returns>
	private static bool _Is(string text, SqlToken token, string keyword)
	{
		return ((token.Kind == SqlTokenKind.KEYWORD) && (token.Length == keyword.Length) &&
				(string.Compare(text, token.Start, keyword, 0, keyword.Length, StringComparison.OrdinalIgnoreCase) == 0));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlLanguageBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override IReadOnlyList<(char Open, char Close)> _IdentifierQuotes
	{
		get { return [('"', '"'), ('[', ']'), ('`', '`')]; }
	}


	/// <inheritdoc/>
	protected override string _ParameterPrefixes
	{
		get { return "?:@$"; }
	}


	/// <inheritdoc/>
	/// <remarks>Reads the resource <c>sqlite.functions</c> of this assembly.</remarks>
	protected override IEnumerable<SqlFunctionSignature> _GetSignatures()
	{
		return _ReadSignatures(typeof(SqliteLanguage).Assembly, "sqlite.functions");
	}


	/// <inheritdoc/>
	/// <remarks>Reads blob literals <c>X'…'</c>.</remarks>
	protected override bool _TryReadToken(string text, int position, out SqlToken token)
	{
		if(((text[position] == 'x') || (text[position] == 'X')) && (position + 1 < text.Length) && (text[position + 1] == '\''))
		{
			int end = text.IndexOf('\'', position + 2);

			token = ((end < 0) ? new(SqlTokenKind.UNKNOWN, position, text.Length - position) : new(SqlTokenKind.BLOB, position, end + 1 - position));
			return true;
		}

		token = default;
		return false;
	}


	/// <inheritdoc/>
	/// <remarks>In <c>CREATE [TEMP] TRIGGER</c>, <c>BEGIN</c> opens the body; inside the body, <c>CASE</c> opens and <c>END</c>
	///          closes a level.</remarks>
	protected override int _GetBlockDepth(string text, IReadOnlyList<SqlToken> tokens, int depth)
	{
		SqlToken last = tokens[^1];

		if(depth > 0)
		{
			if(_Is(text, last, "CASE")) { return (depth + 1); }
			if(_Is(text, last, "END")) { return (depth - 1); }
			return depth;
		}

		if(!_Is(text, last, "BEGIN") || (tokens.Count < 3) || !_Is(text, tokens[0], "CREATE")) { return 0; }

		for(int i = 1; i < Math.Min(tokens.Count, 4); i++)
		{
			if(_Is(text, tokens[i], "TRIGGER")) { return 1; }
		}
		return 0;
	}

	/// <inheritdoc/>
	/// <remarks>SQLite supports <c>RETURNING</c> since version 3.35.</remarks>
	public override bool SupportsReturning
	{
		get { return _Returning; }
	}


	/// <inheritdoc/>
	/// <remarks><para>Converts by the affinity of the declared type (<see cref="SqlColumn.DataTypeName"/>), as SQLite does: INTEGER
	///          affinity (type contains <c>INT</c>) takes integers, REAL affinity (<c>REAL</c>, <c>FLOA</c>, <c>DOUB</c>) numbers,
	///          TEXT affinity (<c>CHAR</c>, <c>CLOB</c>, <c>TEXT</c>) any text and BLOB affinity (<c>BLOB</c> or no type) hexadecimal
	///          digits as blob and any other text as text. NUMERIC affinity (all other types, for example <c>NUMERIC</c>,
	///          <c>BOOLEAN</c> or <c>DATETIME</c>) takes integers, numbers and <c>true</c>/<c>false</c> as numbers and keeps other
	///          texts as text. Integers and numbers are required where the affinity is INTEGER or REAL, unlike in SQLite, which would
	///          store such a text as it is.</para>
	///          <para>Types with <c>DATE</c> or <c>TIME</c> (for example <c>DATETIME</c>, <c>TIMESTAMP</c>) take numbers (Julian days,
	///          Unix times) or dates and times, in ISO format or the culture of the format provider; they are stored as ISO text
	///          (<c>yyyy-MM-dd</c>, <c>yyyy-MM-dd HH:mm:ss</c>, <c>HH:mm:ss</c> for <c>TIME</c>), as the date functions of SQLite
	///          read them. Types with <c>BOOL</c> take only numbers and <c>true</c>/<c>false</c>. Other texts are no values of
	///          these types.</para></remarks>
	public override object? ParseValue(string text, SqlColumn column, IFormatProvider? provider = null)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(column);

		string type = column.DataTypeName.ToUpperInvariant();
		string t = text.Trim();
		provider ??= System.Globalization.CultureInfo.CurrentCulture;

		if(type.Contains("INT"))
		{
			if(_TryParseNumber(t, System.Globalization.NumberStyles.Integer, provider, out decimal n) && (n >= long.MinValue) && (n <= long.MaxValue)) { return (long) n; }
			throw _FormatError(text, column);
		}
		if(type.Contains("CHAR") || type.Contains("CLOB") || type.Contains("TEXT")) { return text; }
		if(type.Contains("BLOB") || (type.Length == 0)) { return (_TryParseBytes(t, out byte[]? bytes) ? bytes : text); }
		if(type.Contains("REAL") || type.Contains("FLOA") || type.Contains("DOUB"))
		{
			if(_TryParseDouble(t, provider, out double d)) { return d; }
			throw _FormatError(text, column);
		}

		if(_TryParseNumber(t, System.Globalization.NumberStyles.Integer, provider, out decimal i) && (i >= long.MinValue) && (i <= long.MaxValue)) { return (long) i; }
		if(_TryParseDouble(t, provider, out double r)) { return r; }
		if(_TryParseBool(t, out bool b) && (!t.All(char.IsDigit))) { return (b ? 1L : 0L); }
		if(type.Contains("BOOL")) { throw _FormatError(text, column); }
		if(type.Contains("DATE") || type.Contains("TIME"))
		{
			System.Globalization.DateTimeStyles styles = System.Globalization.DateTimeStyles.AllowWhiteSpaces;
			bool iso = ((t.Length >= 5) && t[..4].All(char.IsDigit) && (t[4] == '-'));
			IFormatProvider first = (iso ? System.Globalization.CultureInfo.InvariantCulture : provider);
			IFormatProvider second = (iso ? provider : System.Globalization.CultureInfo.InvariantCulture);
			if((!DateTime.TryParse(t, first, styles, out DateTime d)) && (!DateTime.TryParse(t, second, styles, out d)))
			{
				throw _FormatError(text, column);
			}

			string ms = ((d.Millisecond == 0) ? string.Empty : ".fff");
			string format = ((type.Contains("TIME") && (!type.Contains("DATE")) && (!type.Contains("STAMP"))) ? ("HH:mm:ss" + ms)
							 : (((d.TimeOfDay == TimeSpan.Zero) && (!t.Contains(':'))) ? "yyyy-MM-dd" : ("yyyy-MM-dd HH:mm:ss" + ms)));
			return d.ToString(format, System.Globalization.CultureInfo.InvariantCulture);
		}
		return text;
	}
}
