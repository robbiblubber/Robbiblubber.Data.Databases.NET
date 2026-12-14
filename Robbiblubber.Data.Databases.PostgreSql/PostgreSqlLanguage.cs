namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Collections;
using System.Globalization;
using System.Text.RegularExpressions;



/// <summary>This class describes the SQL language of PostgreSQL.</summary>
/// <remarks><para>In addition to ANSI SQL, the language reads dollar-quoted strings (<c>$$…$$</c>, <c>$tag$…$tag$</c>), escape
///          strings (<c>E'…'</c> with backslash escapes), bit strings (<c>B'…'</c>, <c>X'…'</c>), Unicode strings and identifiers
///          (<c>U&amp;'…'</c>, <c>U&amp;"…"</c>), nested block comments and positional parameters (<c>$1</c>). Casts with
///          <c>::</c> are operators, not bind variables.</para>
///          <para>The body of a function or procedure in SQL standard form (<c>BEGIN ATOMIC … END</c>) contains statements with
///          delimiters that do not split; bodies in dollar quotes are single strings anyway.</para>
///          <para>Bind variables start with <c>:</c> or <c>@</c>; the operator <c>?</c> of <c>jsonb</c> is no parameter.</para>
///          <para>PostgreSQL folds unquoted names to lower case, so names with upper case letters are quoted
///          (<see cref="SqlLanguageBase.QuoteIdentifier"/>), as are reserved keywords.</para>
///          <para>DDL is transactional: it does not commit an open transaction.</para></remarks>
public sealed class PostgreSqlLanguage: SqlLanguageBase, ISqlLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reserved keywords of PostgreSQL, which cannot be used as names without quotes.</summary>
	private static readonly HashSet<string> _Reserved = new(
	[
		"ALL", "ANALYSE", "ANALYZE", "AND", "ANY", "ARRAY", "AS", "ASC", "ASYMMETRIC", "AUTHORIZATION", "BINARY", "BOTH", "CASE",
		"CAST", "CHECK", "COLLATE", "COLLATION", "COLUMN", "CONCURRENTLY", "CONSTRAINT", "CREATE", "CROSS", "CURRENT_CATALOG",
		"CURRENT_DATE", "CURRENT_ROLE", "CURRENT_SCHEMA", "CURRENT_TIME", "CURRENT_TIMESTAMP", "CURRENT_USER", "DEFAULT",
		"DEFERRABLE", "DESC", "DISTINCT", "DO", "ELSE", "END", "EXCEPT", "FALSE", "FETCH", "FOR", "FOREIGN", "FREEZE", "FROM",
		"FULL", "GRANT", "GROUP", "HAVING", "ILIKE", "IN", "INITIALLY", "INNER", "INTERSECT", "INTO", "IS", "ISNULL", "JOIN",
		"LATERAL", "LEADING", "LEFT", "LIKE", "LIMIT", "LOCALTIME", "LOCALTIMESTAMP", "NATURAL", "NOT", "NOTNULL", "NULL",
		"OFFSET", "ON", "ONLY", "OR", "ORDER", "OUTER", "OVERLAPS", "PLACING", "PRIMARY", "REFERENCES", "RETURNING", "RIGHT",
		"SELECT", "SESSION_USER", "SIMILAR", "SOME", "SYMMETRIC", "SYSTEM_USER", "TABLE", "TABLESAMPLE", "THEN", "TO",
		"TRAILING", "TRUE", "UNION", "UNIQUE", "USER", "USING", "VARIADIC", "VERBOSE", "WHEN", "WHERE", "WINDOW", "WITH"
	], StringComparer.OrdinalIgnoreCase);

	/// <summary>Further keywords of PostgreSQL statements, highlighted as keywords.</summary>
	private static readonly string[] _Keywords =
	[
		"ABORT", "ACTION", "ADD", "AFTER", "AGGREGATE", "ALSO", "ALTER", "ALWAYS", "ATOMIC", "ATTACH", "BEFORE", "BEGIN", "BETWEEN",
		"BY", "CACHE", "CALL", "CASCADE", "CASCADED", "CHECKPOINT", "CLOSE", "CLUSTER", "COMMENT", "COMMIT", "COMMITTED", "CONFLICT",
		"CONNECTION", "CONSTRAINTS", "CONTINUE", "COPY", "CURSOR", "CYCLE", "DATABASE", "DEALLOCATE", "DECLARE", "DEFERRED",
		"DEFINER", "DELETE", "DELIMITER", "DETACH", "DISABLE", "DISCARD", "DOMAIN", "DROP", "EACH", "ENABLE", "ENCODING", "ENUM",
		"ESCAPE", "EVENT", "EXCLUDE", "EXCLUDING", "EXECUTE", "EXISTS", "EXPLAIN", "EXTENSION", "FILTER", "FIRST", "FOLLOWING",
		"FORCE", "FUNCTION", "FUNCTIONS", "GENERATED", "GLOBAL", "GROUPS", "HANDLER", "IDENTITY", "IF", "IMMUTABLE", "IMPORT",
		"INCLUDE", "INCLUDING", "INCREMENT", "INDEX", "INHERIT", "INHERITS", "INSERT", "INSTEAD", "INVOKER", "ISOLATION", "KEY",
		"LANGUAGE", "LAST", "LISTEN", "LOAD", "LOCAL", "LOCK", "LOGGED", "MAPPING", "MATCH", "MATERIALIZED", "MAXVALUE", "MERGE",
		"MINVALUE", "NO", "NOTHING", "NOTIFY", "NOWAIT", "NULLS", "OF", "OPERATOR", "OPTIONS", "OTHERS", "OVER", "OVERRIDING",
		"OWNED", "OWNER", "PARALLEL", "PARTITION", "POLICY", "PRECEDING", "PREPARE", "PRIVILEGES", "PROCEDURE", "PROCEDURES",
		"PUBLICATION", "RANGE", "REASSIGN", "RECURSIVE", "REFERENCING", "REFRESH", "REINDEX", "RELEASE", "RENAME", "REPEATABLE",
		"REPLACE", "RESET", "RESTART", "RESTRICT", "RETURN", "RETURNS", "REVOKE", "ROLLBACK", "ROUTINE", "ROUTINES", "ROW", "ROWS",
		"RULE", "SAVEPOINT", "SCHEMA", "SCHEMAS", "SECURITY", "SEQUENCE", "SEQUENCES", "SERIALIZABLE", "SERVER", "SET", "SETOF",
		"SHOW", "SKIP", "STABLE", "START", "STDIN", "STDOUT", "STORED", "STRICT", "SUBSCRIPTION", "TABLES", "TABLESPACE", "TEMP",
		"TEMPORARY", "TIES", "TRANSACTION", "TRIGGER", "TRUNCATE", "TRUSTED", "UNBOUNDED", "UNCOMMITTED", "UNLISTEN", "UNLOGGED",
		"UNTIL", "UPDATE", "VACUUM", "VALID", "VALIDATE", "VALIDATOR", "VALUES", "VIEW", "VOLATILE", "WITHIN", "WITHOUT", "WORK",
		"WRAPPER", "ZONE"
	];

	/// <summary>PostgreSQL data types, including the common aliases.</summary>
	private static readonly string[] _DataTypes =
	[
		"BIGINT", "BIGSERIAL", "BIT", "BOOL", "BOOLEAN", "BOX", "BYTEA", "CHAR", "CHARACTER", "CIDR", "CIRCLE", "DATE",
		"DATEMULTIRANGE", "DATERANGE", "DECIMAL", "DOUBLE", "FLOAT", "FLOAT4", "FLOAT8", "INET", "INT", "INT2", "INT4",
		"INT4MULTIRANGE", "INT4RANGE", "INT8", "INT8MULTIRANGE", "INT8RANGE", "INTEGER", "INTERVAL", "JSON", "JSONB", "JSONPATH",
		"LINE", "LSEG", "MACADDR", "MACADDR8", "MONEY", "NAME", "NUMERIC", "NUMMULTIRANGE", "NUMRANGE", "OID", "PATH", "PG_LSN",
		"POINT", "POLYGON", "PRECISION", "REAL", "REGCLASS", "REGPROC", "REGTYPE", "SERIAL", "SERIAL2", "SERIAL4", "SERIAL8",
		"SMALLINT", "SMALLSERIAL", "TEXT", "TIME", "TIMESTAMP", "TIMESTAMPTZ", "TIMETZ", "TSMULTIRANGE", "TSQUERY", "TSRANGE",
		"TSTZMULTIRANGE", "TSTZRANGE", "TSVECTOR", "UUID", "VARBIT", "VARCHAR", "VARYING", "XML"
	];

	/// <summary>Types whose values are compared with <c>=</c> to find conflicts when edits are applied, without type modifiers and
	///          array brackets.</summary>
	/// <remarks>Types without an equality operator (<c>json</c>, <c>xml</c>, <c>point</c>), with an unusual one (<c>box</c>
	///          compares areas) and types that are not known, for example of extensions, are not compared.</remarks>
	private static readonly HashSet<string> _ComparableTypes = new(
	[
		"bigint", "bit", "bit varying", "boolean", "\"char\"", "character", "character varying", "cidr", "date", "inet", "integer",
		"interval", "jsonb", "macaddr", "macaddr8", "money", "name", "numeric", "oid", "smallint", "text", "time with time zone",
		"time without time zone", "timestamp with time zone", "timestamp without time zone", "uuid"
	], StringComparer.OrdinalIgnoreCase);

	/// <summary>Pattern of the type modifiers in a type name, for example <c>(10, 2)</c>.</summary>
	private static readonly Regex _TypeModifiers = new(@"\s*\(\s*\d+(?:\s*,\s*\d+)?\s*\)", RegexOptions.CultureInvariant);

	/// <summary>Names of the built-in functions.</summary>
	/// <remarks>The list holds the functions of <c>postgresql.functions</c> and some special forms without signatures there.</remarks>
	private static readonly string[] _Functions =
	[
		"coalesce", "nullif", "greatest", "least", "exists", "extract", "overlay", "position", "substring", "trim"
	];

	/// <summary>Keywords that start a statement.</summary>
	private static readonly IReadOnlyList<string> _StatementKeywords =
	[
		"SELECT", "INSERT INTO", "UPDATE", "DELETE FROM", "MERGE INTO", "WITH", "TABLE", "VALUES", "CREATE", "ALTER", "DROP",
		"TRUNCATE", "COMMENT ON", "START TRANSACTION", "BEGIN", "COMMIT", "ROLLBACK", "SAVEPOINT", "RELEASE SAVEPOINT",
		"SET", "RESET", "SHOW", "CALL", "DO", "COPY", "EXPLAIN", "ANALYZE", "VACUUM", "REINDEX", "CLUSTER", "CHECKPOINT",
		"REFRESH MATERIALIZED VIEW", "GRANT", "REVOKE", "REASSIGN OWNED BY", "LOCK", "LISTEN", "NOTIFY", "UNLISTEN", "PREPARE",
		"EXECUTE", "DEALLOCATE", "DISCARD", "DECLARE", "FETCH", "CLOSE", "IMPORT FOREIGN SCHEMA", "LOAD"
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared instance.</summary>
	public static readonly PostgreSqlLanguage Instance = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	private PostgreSqlLanguage(): base("postgresql", [.. _Reserved, .. _Keywords], _DataTypes,
									   [.. _Functions, .. _ReadSignatures(typeof(PostgreSqlLanguage).Assembly, "postgresql.functions").Select(m => m.Name)])
	{}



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
		return (((token.Kind == SqlTokenKind.KEYWORD) || (token.Kind == SqlTokenKind.IDENTIFIER)) && (token.Length == keyword.Length) &&
				(string.Compare(text, token.Start, keyword, 0, keyword.Length, StringComparison.OrdinalIgnoreCase) == 0));
	}


	/// <summary>Reads the tag of a dollar quote.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position of the first <c>$</c>.</param>
	/// <returns>Returns the tag including both <c>$</c>, NULL if there is no dollar quote at the position.</returns>
	private static string? _ReadDollarTag(string text, int position)
	{
		int i = position + 1;
		if(i >= text.Length) { return null; }
		if(text[i] == '$') { return "$$"; }
		if(!(char.IsLetter(text[i]) || (text[i] == '_'))) { return null; }

		while((i < text.Length) && (char.IsLetterOrDigit(text[i]) || (text[i] == '_'))) { i++; }
		if((i >= text.Length) || (text[i] != '$')) { return null; }
		return text[position..(i + 1)];
	}


	/// <summary>Skips a quoted text in which a backslash escapes the next character.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position of the opening quote.</param>
	/// <returns>Returns the position after the closing quote, -1 if the text is not closed.</returns>
	private static int _SkipEscaped(string text, int position)
	{
		for(int i = position + 1; i < text.Length; i++)
		{
			if(text[i] == '\\') { i++; continue; }
			if(text[i] == '\'')
			{
				if((i + 1 < text.Length) && (text[i + 1] == '\'')) { i++; continue; }
				return (i + 1);
			}
		}
		return -1;
	}


	/// <summary>Skips a quoted text in which a doubled quote stands for the quote.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position of the opening quote.</param>
	/// <returns>Returns the position after the closing quote, -1 if the text is not closed.</returns>
	private static int _SkipQuoted(string text, int position)
	{
		char close = text[position];
		for(int i = position + 1; i < text.Length; i++)
		{
			if(text[i] != close) { continue; }
			if((i + 1 < text.Length) && (text[i + 1] == close)) { i++; continue; }
			return (i + 1);
		}
		return -1;
	}


	/// <summary>Creates a token for a quoted text.</summary>
	/// <param name="kind">Kind of the token.</param>
	/// <param name="text">Text.</param>
	/// <param name="start">Start of the token.</param>
	/// <param name="end">Position after the closing quote, -1 if the text is not closed.</param>
	/// <returns>Returns the token; an unclosed text is an unknown token up to the end of the text.</returns>
	private static SqlToken _Quoted(SqlTokenKind kind, string text, int start, int end)
	{
		return ((end < 0) ? new(SqlTokenKind.UNKNOWN, start, text.Length - start) : new(kind, start, end - start));
	}



	/// <summary>Gets the name of the type of a column without type modifiers and array brackets.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the name, for example <c>numeric</c> for <c>numeric(10, 2)[]</c>.</returns>
	private static string _GetBaseType(SqlColumn column)
	{
		string rval = _TypeModifiers.Replace(column.DataTypeName, string.Empty).Trim();
		while(rval.EndsWith("[]", StringComparison.Ordinal)) { rval = rval[..^2].TrimEnd(); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats an array as array constructor.</summary>
	/// <param name="array">Array.</param>
	/// <returns>Returns the literal.</returns>
	private string _FormatArray(Array array)
	{
		if(array.Rank != 1) { throw new NotSupportedException("Only arrays with one dimension can be written as SQL literals."); }

		List<string> items = [];
		foreach(object? i in (IEnumerable) array) { items.Add(FormatLiteral(i)); }
		return ("ARRAY[" + string.Join(", ", items) + "]");
	}


	/// <summary>Gets if a statement is <c>COPY … FROM STDIN</c>.</summary>
	/// <param name="text">Script.</param>
	/// <param name="tokens">Tokens of the statement, without white space and comments.</param>
	/// <returns>Returns TRUE if the statement copies from the client, otherwise returns FALSE.</returns>
	private static bool _IsCopyFromStdin(string text, IReadOnlyList<SqlToken> tokens)
	{
		if((tokens.Count < 4) || (!_Is(text, tokens[0], "COPY"))) { return false; }

		for(int i = 1; i < tokens.Count - 1; i++)
		{
			if(_Is(text, tokens[i], "FROM")) { return _Is(text, tokens[i + 1], "STDIN"); }
		}
		return false;
	}


	/// <summary>Finds the statements <c>COPY … FROM STDIN</c> of a script with their data.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the ranges of the statements: the start, the position of the delimiter, the start and end of the data
	///          and the position after the line <c>\.</c> that ends the data (or the end of the script).</returns>
	/// <remarks>As in psql, the data starts on the line after the statement and ends with a line <c>\.</c> or at the end of
	///          the script; the rest of the line of the statement is ignored.</remarks>
	private List<(int Start, int Delimiter, int DataStart, int DataEnd, int End)> _FindCopies(string script)
	{
		List<(int Start, int Delimiter, int DataStart, int DataEnd, int End)> rval = [];
		List<SqlToken> tokens = [];
		int depth = 0, pos = 0;
		string prefix = ClientCommandPrefix;

		for(bool restart = true; restart;)
		{
			restart = false;
			foreach(SqlToken i in Tokenize(script, pos))
			{
				if((i.Kind == SqlTokenKind.WHITESPACE) || (i.Kind == SqlTokenKind.COMMENT)) { continue; }

				if(tokens.Count == 0)
				{
					if(i.Kind == SqlTokenKind.DELIMITER) { continue; }
					if((prefix.Length > 0) && (string.CompareOrdinal(script, i.Start, prefix, 0, prefix.Length) == 0) &&
					   (i.Start + prefix.Length < script.Length) && char.IsLetter(script[i.Start + prefix.Length]))
					{
						int eol = script.IndexOfAny(['\r', '\n'], i.Start);
						pos = ((eol < 0) ? script.Length : eol);
						restart = true;
						break;
					}
				}

				if((i.Kind == SqlTokenKind.DELIMITER) && (depth == 0))
				{
					if(_IsCopyFromStdin(script, tokens))
					{
						int eol = script.IndexOf('\n', i.End);
						int data = ((eol < 0) ? script.Length : (eol + 1)), end = script.Length, dataEnd = script.Length;
						for(int line = data; line < script.Length;)
						{
							int next = script.IndexOf('\n', line);
							int stop = ((next < 0) ? script.Length : next);
							if(script.AsSpan(line, stop - line).TrimEnd('\r').SequenceEqual("\\."))
							{
								dataEnd = line;
								end = ((next < 0) ? script.Length : (next + 1));
								break;
							}
							line = ((next < 0) ? script.Length : (next + 1));
						}
						rval.Add((tokens[0].Start, i.Start, data, dataEnd, end));
						tokens.Clear();
						depth = 0;
						pos = end;
						restart = true;
						break;
					}
					tokens.Clear();
					continue;
				}

				tokens.Add(i);
				depth = _GetBlockDepth(script, tokens, depth);
			}
		}
		return rval;
	}


	/// <summary>Splits a part of a script and adds its statements.</summary>
	/// <param name="script">Script.</param>
	/// <param name="start">Start of the part.</param>
	/// <param name="end">End of the part.</param>
	/// <param name="statements">List the statements are added to.</param>
	private void _SplitPart(string script, int start, int end, List<SqlStatement> statements)
	{
		if(end <= start) { return; }

		foreach(SqlStatement i in base.Split(script[start..end]))
		{
			statements.Add(new(i.Text, i.Start + start, i.Length, i.Kind, i.Verb) { SqlOffset = i.SqlOffset });
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the command and the data of a statement <c>COPY … FROM STDIN</c> as <see cref="Split"/> returns it.</summary>
	/// <param name="text">Text of the statement.</param>
	/// <returns>Returns the command without delimiter and the data (empty if the statement has none), NULL if the statement
	///          does not copy from the client.</returns>
	internal (string Command, string Data)? _GetCopy(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		if(_FindCopies(text) is [var copy, ..] && (copy.Start == 0)) { return (text[..copy.Delimiter].TrimEnd(), text[copy.DataStart..copy.DataEnd]); }

		List<SqlToken> tokens = Tokenize(text).Where(m => (m.Kind != SqlTokenKind.WHITESPACE) && (m.Kind != SqlTokenKind.COMMENT)).ToList();
		return (_IsCopyFromStdin(text, tokens) ? (text.TrimEnd().TrimEnd(';').TrimEnd(), string.Empty) : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlLanguageBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _ParameterPrefixes
	{
		get { return ":@"; }
	}


	/// <inheritdoc/>
	/// <remarks>Reads the resource <c>postgresql.functions</c> of this assembly.</remarks>
	protected override IEnumerable<SqlFunctionSignature> _GetSignatures()
	{
		return _ReadSignatures(typeof(PostgreSqlLanguage).Assembly, "postgresql.functions");
	}


	/// <inheritdoc/>
	/// <remarks>Reads dollar quotes, positional parameters, escape, bit, national and Unicode strings, Unicode identifiers and
	///          nested block comments.</remarks>
	protected override bool _TryReadToken(string text, int position, out SqlToken token)
	{
		char c = text[position];
		int next = position + 1;
		char n = ((next < text.Length) ? text[next] : '\0');

		if(c == '$')
		{
			if(char.IsAsciiDigit(n))
			{
				int i = next;
				while((i < text.Length) && char.IsAsciiDigit(text[i])) { i++; }
				token = new(SqlTokenKind.PARAMETER, position, i - position);
				return true;
			}
			if(_ReadDollarTag(text, position) is string tag)
			{
				int end = text.IndexOf(tag, position + tag.Length, StringComparison.Ordinal);
				token = _Quoted(SqlTokenKind.STRING, text, position, ((end < 0) ? -1 : (end + tag.Length)));
				return true;
			}
		}
		else if((c == '/') && (n == '*'))
		{
			int depth = 0, i = position;
			while(i < text.Length - 1)
			{
				if((text[i] == '/') && (text[i + 1] == '*')) { depth++; i += 2; continue; }
				if((text[i] == '*') && (text[i + 1] == '/'))
				{
					i += 2;
					if(--depth == 0) { break; }
					continue;
				}
				i++;
			}
			token = new(SqlTokenKind.COMMENT, position, (((depth == 0) ? i : text.Length) - position));
			return true;
		}
		else if(n == '\'')
		{
			switch(c)
			{
				case 'e':
				case 'E':
					token = _Quoted(SqlTokenKind.STRING, text, position, _SkipEscaped(text, next));
					return true;
				case 'b':
				case 'B':
				case 'x':
				case 'X':
				case 'n':
				case 'N':
					token = _Quoted(SqlTokenKind.STRING, text, position, _SkipQuoted(text, next));
					return true;
			}
		}
		else if(((c == 'u') || (c == 'U')) && (n == '&') && (position + 2 < text.Length) && ((text[position + 2] == '\'') || (text[position + 2] == '"')))
		{
			bool identifier = (text[position + 2] == '"');
			token = _Quoted((identifier ? SqlTokenKind.QUOTED_IDENTIFIER : SqlTokenKind.STRING), text, position, _SkipQuoted(text, position + 2));
			return true;
		}

		token = default;
		return false;
	}


	/// <inheritdoc/>
	/// <remarks>In <c>CREATE [OR REPLACE] FUNCTION</c> and <c>PROCEDURE</c>, <c>BEGIN ATOMIC</c> opens the body; inside the body,
	///          <c>CASE</c> opens and <c>END</c> closes a level.</remarks>
	protected override int _GetBlockDepth(string text, IReadOnlyList<SqlToken> tokens, int depth)
	{
		SqlToken last = tokens[^1];

		if(depth > 0)
		{
			if(_Is(text, last, "CASE")) { return (depth + 1); }
			if(_Is(text, last, "END")) { return (depth - 1); }
			return depth;
		}

		if((tokens.Count < 4) || (!_Is(text, last, "ATOMIC")) || (!_Is(text, tokens[^2], "BEGIN")) || (!_Is(text, tokens[0], "CREATE"))) { return 0; }

		for(int i = 1; i < Math.Min(tokens.Count, 5); i++)
		{
			if(_Is(text, tokens[i], "FUNCTION") || _Is(text, tokens[i], "PROCEDURE")) { return 1; }
		}
		return 0;
	}


	/// <inheritdoc/>
	/// <remarks>PostgreSQL folds unquoted names to lower case: names that are not lower case letters, digits, <c>_</c> and
	///          <c>$</c> (not first) need quotes, as do the reserved keywords.</remarks>
	protected override bool _NeedsQuotes(string name)
	{
		if(name.Length == 0) { return true; }
		if(!(char.IsAsciiLetterLower(name[0]) || (name[0] == '_'))) { return true; }

		foreach(char i in name)
		{
			if(!(char.IsAsciiLetterLower(i) || char.IsAsciiDigit(i) || (i == '_') || (i == '$'))) { return true; }
		}
		return _Reserved.Contains(name);
	}


	/// <inheritdoc/>
	/// <remarks>Returns the statements of PostgreSQL, for example <c>START TRANSACTION</c>, <c>SET</c>, <c>SHOW</c>, <c>COPY</c>
	///          and <c>REFRESH MATERIALIZED VIEW</c>.</remarks>
	public override IReadOnlyList<string> StatementKeywords
	{
		get { return _StatementKeywords; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns TRUE: <c>INSERT</c>, <c>UPDATE</c>, <c>DELETE</c> and <c>MERGE</c> (since PostgreSQL 17) support
	///          <c>RETURNING</c>.</remarks>
	public override bool SupportsReturning
	{
		get { return true; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns FALSE: DDL in PostgreSQL is transactional.</remarks>
	public override bool DdlCommitsTransaction
	{
		get { return false; }
	}


	/// <inheritdoc/>
	/// <remarks>A statement <c>COPY … FROM STDIN</c> includes its data: the lines after the statement up to a line <c>\.</c>,
	///          as in scripts of psql and pg_dump. The interpreter sends them to the server.</remarks>
	public override IReadOnlyList<SqlStatement> Split(string script)
	{
		ArgumentNullException.ThrowIfNull(script);

		List<(int Start, int Delimiter, int DataStart, int DataEnd, int End)> copies = _FindCopies(script);
		if(copies.Count == 0) { return base.Split(script); }

		List<SqlStatement> rval = [];
		int pos = 0;
		foreach((int Start, int Delimiter, int DataStart, int DataEnd, int End) i in copies)
		{
			_SplitPart(script, pos, i.Start, rval);

			SqlStatement head = base.Split(script[i.Start..i.Delimiter])[0];
			string text = script[i.Start..i.End].TrimEnd();
			rval.Add(new(text, i.Start, text.Length, head.Kind, head.Verb));
			pos = i.End;
		}
		_SplitPart(script, pos, script.Length, rval);

		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Booleans are written as <c>TRUE</c> and <c>FALSE</c>, byte arrays as <c>'\x…'::bytea</c>, time spans as
	///          <c>INTERVAL</c>, not finite floating point numbers as <c>'NaN'</c> and <c>'Infinity'</c> and arrays with one dimension
	///          as <c>ARRAY[…]</c>; strings with control characters keep them, standard strings take every character but the
	///          quote literally.</remarks>
	public override string FormatLiteral(object? value)
	{
		switch(value)
		{
			case bool b:
				return (b ? "TRUE" : "FALSE");
			case byte[] bytes:
				return ("'\\x" + Convert.ToHexString(bytes).ToLowerInvariant() + "'::bytea");
			case float f when (!float.IsFinite(f)):
				return ("'" + (float.IsNaN(f) ? "NaN" : ((f > 0) ? "Infinity" : "-Infinity")) + "'::real");
			case double d when (!double.IsFinite(d)):
				return ("'" + (double.IsNaN(d) ? "NaN" : ((d > 0) ? "Infinity" : "-Infinity")) + "'::double precision");
			case TimeSpan ts:
				return ("INTERVAL '" + ((ts < TimeSpan.Zero) ? "-" : string.Empty) + ((long) Math.Abs(ts.TotalDays)).ToString(CultureInfo.InvariantCulture) + " " +
						ts.Duration().ToString(@"hh\:mm\:ss\.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + "'");
			case DateTime dt:
				return ((dt.Kind == DateTimeKind.Utc) ? ("TIMESTAMPTZ '" + dt.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + "+00'")
													  : ("TIMESTAMP '" + dt.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + "'"));
			case DateTimeOffset dto:
				return ("TIMESTAMPTZ '" + dto.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + dto.ToString("zzz", CultureInfo.InvariantCulture) + "'");
			case DateOnly da:
				return ("DATE '" + da.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "'");
			case TimeOnly ti:
				return ("TIME '" + ti.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + "'");
			case Guid g:
				return ("'" + g.ToString("D") + "'::uuid");
			case Array a when (value is not byte[]):
				return _FormatArray(a);
		}
		return base.FormatLiteral(value);
	}


	/// <inheritdoc/>
	/// <remarks>Compares columns of the built-in types with an equality operator, for example numbers, texts, dates and times,
	///          <c>uuid</c>, <c>inet</c> and <c>jsonb</c>, and arrays of them. Floating point numbers, <c>bytea</c>, <c>json</c>,
	///          <c>xml</c>, geometric types, ranges and types of the user or of extensions are not compared.</remarks>
	public override bool IsComparable(SqlColumn column)
	{
		return (base.IsComparable(column) && _ComparableTypes.Contains(_GetBaseType(column)));
	}


	/// <inheritdoc/>
	/// <remarks><para>Values of types that are read as text (see <see cref="PostgreSqlInterpreter"/>), for example intervals,
	///          arrays, ranges or <c>inet</c>, stay text; the server checks them when the changes are applied. <c>numeric</c> takes
	///          numbers in the invariant culture, in the culture of the format provider and <c>NaN</c>, <c>Infinity</c> and
	///          <c>-Infinity</c>; they are stored as text in the invariant culture.</para>
	///          <para><c>timestamp with time zone</c> is read as UTC time, as the values of the column are shown; a text with an
	///          offset, for example <c>2024-01-02 10:00+01</c>, is converted to UTC. Other types are converted as in
	///          <see cref="SqlLanguageBase.ParseValue"/>.</para></remarks>
	public override object? ParseValue(string text, SqlColumn column, IFormatProvider? provider = null)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(column);

		string type = _GetBaseType(column);
		string t = text.Trim();
		provider ??= CultureInfo.CurrentCulture;

		if((column.Type == typeof(string)) && (type is "numeric" or "decimal") && (!column.DataTypeName.EndsWith("]", StringComparison.Ordinal)))
		{
			if(t is "NaN" or "Infinity" or "-Infinity") { return t; }
			if(decimal.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) { return t; }
			if(decimal.TryParse(t, NumberStyles.Float, provider, out decimal d)) { return d.ToString(CultureInfo.InvariantCulture); }
			throw _FormatError(text, column);
		}
		if((column.Type == typeof(DateTime)) && string.Equals(type, "timestamp with time zone", StringComparison.OrdinalIgnoreCase))
		{
			DateTimeStyles styles = (DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
			IFormatProvider[] dates = _GetDateProviders(t, provider);
			if(DateTime.TryParse(t, dates[0], styles, out DateTime dt) || DateTime.TryParse(t, dates[1], styles, out dt))
			{
				return DateTime.SpecifyKind(dt, DateTimeKind.Utc);
			}
		}
		return base.ParseValue(text, column, provider);
	}
}
