namespace Robbiblubber.Data.Databases;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;

using Robbiblubber.Localization;



/// <summary>This class provides a base implementation for SQL languages.</summary>
/// <remarks><para>The base class implements ANSI SQL: string literals in <c>'…'</c>, identifiers in <c>"…"</c>, comments with
///          <c>--</c> and <c>/* */</c>, numbers, parameters, operators and <c>;</c> as delimiter. DBMS languages adjust it with the
///          protected members: their keywords, further identifier quotes and parameter prefixes, own token types
///          (<see cref="_TryReadToken"/>), blocks in which delimiters do not split (<see cref="_GetBlockDepth"/>) and the
///          classification of statements (<see cref="_Classify"/>).</para>
///          <para>A statement that starts with <see cref="ClientCommandPrefix"/> followed by a letter is a client command; it ends
///          at the end of the line.</para></remarks>
public abstract class SqlLanguageBase: ISqlLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of characters after the end of a token that may have been read to find the token.</summary>
	/// <remarks>For example, <c>1e+</c> is read up to the character after <c>+</c> to decide if <c>e+</c> belongs to the number.
	///          Implementations of <see cref="_TryReadToken"/> must not look further.</remarks>
	public const int TOKEN_LOOKAHEAD = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Operators that consist of two characters.</summary>
	private static readonly string[] _TwoCharOperators = ["<=", ">=", "<>", "!=", "==", "||", "::", "->", "<<", ">>"];

	/// <summary>Verbs of queries.</summary>
	private static readonly HashSet<string> _QueryVerbs = new(["SELECT", "WITH", "VALUES", "TABLE"], StringComparer.Ordinal);

	/// <summary>Verbs of data manipulation statements.</summary>
	private static readonly HashSet<string> _DmlVerbs = new(["INSERT", "UPDATE", "DELETE", "MERGE", "REPLACE", "UPSERT"], StringComparer.Ordinal);

	/// <summary>Verbs of data definition statements.</summary>
	private static readonly HashSet<string> _DdlVerbs = new(["CREATE", "ALTER", "DROP", "TRUNCATE", "COMMENT", "RENAME"], StringComparer.Ordinal);

	/// <summary>Verbs of data control statements.</summary>
	private static readonly HashSet<string> _DclVerbs = new(["GRANT", "REVOKE", "DENY"], StringComparer.Ordinal);

	/// <summary>Verbs of transaction control statements.</summary>
	private static readonly HashSet<string> _TransactionVerbs = new(["BEGIN", "START", "COMMIT", "END", "ROLLBACK", "SAVEPOINT", "RELEASE"], StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static members                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords that start a statement, for languages that do not name their own (<see cref="StatementKeywords"/>).</summary>
	internal static readonly IReadOnlyList<string> _DefaultStatementKeywords =
	[
		"SELECT", "INSERT INTO", "UPDATE", "DELETE FROM", "WITH", "CREATE", "DROP", "ALTER TABLE", "BEGIN", "COMMIT", "ROLLBACK",
		"SAVEPOINT", "RELEASE", "EXPLAIN", "PRAGMA", "ATTACH", "DETACH", "VACUUM", "ANALYZE", "REINDEX", "REPLACE INTO", "VALUES"
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords.</summary>
	private readonly HashSet<string> _Keywords;

	/// <summary>Data types.</summary>
	private readonly HashSet<string> _DataTypes;

	/// <summary>Built-in functions.</summary>
	private readonly HashSet<string> _Functions;

	/// <summary>Signatures of the built-in functions by their names, NULL until they are needed.</summary>
	private Dictionary<string, SqlFunctionSignature[]>? _Signatures = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected static members                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>ANSI SQL keywords.</summary>
	protected static readonly IReadOnlyList<string> _AnsiKeywords =
	[
		"ADD", "ALL", "ALTER", "AND", "ANY", "AS", "ASC", "BEGIN", "BETWEEN", "BY", "CASCADE", "CASE", "CAST", "CHECK", "COLLATE",
		"COLUMN", "COMMIT", "CONSTRAINT", "CREATE", "CROSS", "CURRENT", "CURRENT_DATE", "CURRENT_TIME", "CURRENT_TIMESTAMP",
		"CURRENT_USER", "DEFAULT", "DELETE", "DESC", "DISTINCT", "DROP", "ELSE", "END", "ESCAPE", "EXCEPT", "EXISTS", "FALSE",
		"FETCH", "FOR", "FOREIGN", "FROM", "FULL", "GRANT", "GROUP", "HAVING", "IN", "INDEX", "INNER", "INSERT", "INTERSECT",
		"INTO", "IS", "JOIN", "KEY", "LEFT", "LIKE", "LIMIT", "NATURAL", "NOT", "NULL", "OFFSET", "ON", "OR", "ORDER", "OUTER",
		"OVER", "PARTITION", "PRIMARY", "REFERENCES", "RESTRICT", "REVOKE", "RIGHT", "ROLLBACK", "ROW", "ROWS", "SAVEPOINT",
		"SELECT", "SET", "TABLE", "THEN", "TO", "TRANSACTION", "TRIGGER", "TRUE", "UNION", "UNIQUE", "UPDATE", "USING", "VALUES",
		"VIEW", "WHEN", "WHERE", "WINDOW", "WITH"
	];

	/// <summary>ANSI SQL data types.</summary>
	protected static readonly IReadOnlyList<string> _AnsiDataTypes =
	[
		"BIGINT", "BINARY", "BLOB", "BOOLEAN", "CHAR", "CHARACTER", "CLOB", "DATE", "DECIMAL", "DEC", "DOUBLE", "FLOAT", "INT",
		"INTEGER", "INTERVAL", "NCHAR", "NUMERIC", "NVARCHAR", "PRECISION", "REAL", "SMALLINT", "TIME", "TIMESTAMP", "VARBINARY",
		"VARCHAR", "VARYING", "ZONE"
	];

	/// <summary>ANSI SQL functions.</summary>
	protected static readonly IReadOnlyList<string> _AnsiFunctions =
	[
		"ABS", "AVG", "CAST", "CEIL", "CEILING", "CHAR_LENGTH", "COALESCE", "COUNT", "CUME_DIST", "DENSE_RANK", "EXP", "EXTRACT",
		"FIRST_VALUE", "FLOOR", "LAG", "LAST_VALUE", "LEAD", "LN", "LOWER", "MAX", "MIN", "MOD", "NTH_VALUE", "NTILE", "NULLIF",
		"OCTET_LENGTH", "PERCENT_RANK", "POSITION", "POWER", "RANK", "ROW_NUMBER", "SQRT", "SUBSTRING", "SUM", "TRIM", "UPPER"
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Language key.</param>
	/// <param name="keywords">Keywords of the language, NULL for <see cref="_AnsiKeywords"/>.</param>
	/// <param name="dataTypes">Data types of the language, NULL for <see cref="_AnsiDataTypes"/>.</param>
	/// <param name="functions">Built-in functions of the language, NULL for <see cref="_AnsiFunctions"/>.</param>
	/// <exception cref="ArgumentException">Thrown when the key is NULL or empty.</exception>
	protected SqlLanguageBase(string key, IEnumerable<string>? keywords = null, IEnumerable<string>? dataTypes = null,
							  IEnumerable<string>? functions = null)
	{
		ArgumentException.ThrowIfNullOrEmpty(key);

		Key = key;
		_Keywords = new(keywords ?? _AnsiKeywords, StringComparer.OrdinalIgnoreCase);
		_DataTypes = new(dataTypes ?? _AnsiDataTypes, StringComparer.OrdinalIgnoreCase);
		_Functions = new(functions ?? _AnsiFunctions, StringComparer.OrdinalIgnoreCase);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a character can start an unquoted identifier.</summary>
	/// <param name="c">Character.</param>
	/// <returns>Returns TRUE if the character can start an identifier, otherwise returns FALSE.</returns>
	private static bool _IsIdentifierStart(char c)
	{
		return (char.IsLetter(c) || (c == '_'));
	}


	/// <summary>Gets if a character can be part of an unquoted identifier.</summary>
	/// <param name="c">Character.</param>
	/// <returns>Returns TRUE if the character can be part of an identifier, otherwise returns FALSE.</returns>
	private static bool _IsIdentifierPart(char c)
	{
		return (char.IsLetterOrDigit(c) || (c == '_') || (c == '$'));
	}


	/// <summary>Gets the position after a quoted text.</summary>
	/// <remarks>A doubled closing character is part of the text.</remarks>
	/// <param name="text">Text.</param>
	/// <param name="position">Position of the opening character.</param>
	/// <param name="close">Closing character.</param>
	/// <returns>Returns the position after the closing character, -1 if the text is not terminated.</returns>
	private static int _SkipQuoted(string text, int position, char close)
	{
		for(int i = position + 1; i < text.Length; i++)
		{
			if(text[i] == close)
			{
				if((i + 1 < text.Length) && (text[i + 1] == close)) { i++; continue; }
				return (i + 1);
			}
		}
		return -1;
	}


	/// <summary>Gets the position after a number.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position of the first character.</param>
	/// <returns>Returns the position after the number.</returns>
	private static int _SkipNumber(string text, int position)
	{
		int rval = position;

		if((text[rval] == '0') && (rval + 2 < text.Length) && ((text[rval + 1] == 'x') || (text[rval + 1] == 'X')) && Uri.IsHexDigit(text[rval + 2]))
		{
			rval += 2;
			while((rval < text.Length) && Uri.IsHexDigit(text[rval])) { rval++; }
			return rval;
		}

		while((rval < text.Length) && char.IsAsciiDigit(text[rval])) { rval++; }
		if((rval < text.Length) && (text[rval] == '.'))
		{
			rval++;
			while((rval < text.Length) && char.IsAsciiDigit(text[rval])) { rval++; }
		}
		if((rval < text.Length) && ((text[rval] == 'e') || (text[rval] == 'E')))
		{
			int n = rval + 1;

			if((n < text.Length) && ((text[n] == '+') || (text[n] == '-'))) { n++; }
			if((n < text.Length) && char.IsAsciiDigit(text[n]))
			{
				rval = n;
				while((rval < text.Length) && char.IsAsciiDigit(text[rval])) { rval++; }
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the token at a position.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the token; it is at least one character long.</returns>
	private SqlToken _ReadToken(string text, int position)
	{
		int i = position;
		char c = text[i];

		if(_TryReadToken(text, position, out SqlToken rval) && (rval.Length > 0)) { return rval; }

		if(char.IsWhiteSpace(c))
		{
			while((i < text.Length) && char.IsWhiteSpace(text[i])) { i++; }
			return new(SqlTokenKind.WHITESPACE, position, i - position);
		}

		if((c == '-') && (i + 1 < text.Length) && (text[i + 1] == '-'))
		{
			while((i < text.Length) && (text[i] != '\n') && (text[i] != '\r')) { i++; }
			return new(SqlTokenKind.COMMENT, position, i - position);
		}

		if((c == '/') && (i + 1 < text.Length) && (text[i + 1] == '*'))
		{
			int end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
			return new(SqlTokenKind.COMMENT, position, ((end < 0) ? text.Length : (end + 2)) - position);
		}

		if(c == '\'')
		{
			int end = _SkipQuoted(text, i, '\'');
			return ((end < 0) ? new(SqlTokenKind.UNKNOWN, position, text.Length - position) : new(SqlTokenKind.STRING, position, end - position));
		}

		foreach((char Open, char Close) q in _IdentifierQuotes)
		{
			if(c != q.Open) { continue; }

			int end = _SkipQuoted(text, i, q.Close);
			return ((end < 0) ? new(SqlTokenKind.UNKNOWN, position, text.Length - position) : new(SqlTokenKind.QUOTED_IDENTIFIER, position, end - position));
		}

		if(char.IsAsciiDigit(c) || ((c == '.') && (i + 1 < text.Length) && char.IsAsciiDigit(text[i + 1])))
		{
			return new(SqlTokenKind.NUMBER, position, _SkipNumber(text, i) - position);
		}

		if(_ParameterPrefixes.Contains(c))
		{
			if(c == '?')
			{
				i++;
				while((i < text.Length) && char.IsAsciiDigit(text[i])) { i++; }
				return new(SqlTokenKind.PARAMETER, position, i - position);
			}
			if((i + 1 < text.Length) && _IsIdentifierStart(text[i + 1]))
			{
				i++;
				while((i < text.Length) && _IsIdentifierPart(text[i])) { i++; }
				return new(SqlTokenKind.PARAMETER, position, i - position);
			}
		}

		if(_IsIdentifierStart(c))
		{
			while((i < text.Length) && _IsIdentifierPart(text[i])) { i++; }
			return new(_Keywords.Contains(text.Substring(position, i - position)) ? SqlTokenKind.KEYWORD : SqlTokenKind.IDENTIFIER, position, i - position);
		}

		if(c == ';') { return new(SqlTokenKind.DELIMITER, position, 1); }

		if(i + 1 < text.Length)
		{
			foreach(string j in _TwoCharOperators)
			{
				if((c == j[0]) && (text[i + 1] == j[1])) { return new(SqlTokenKind.OPERATOR, position, 2); }
			}
		}
		return new(SqlTokenKind.OPERATOR, position, 1);
	}


	/// <summary>Splits a text into tokens, starting at a position.</summary>
	/// <param name="text">Text.</param>
	/// <param name="start">Position of the first token.</param>
	/// <returns>Returns the tokens in their order.</returns>
	private IEnumerable<SqlToken> _Tokenize(string text, int start)
	{
		for(int i = start; i < text.Length;)
		{
			SqlToken t = _ReadToken(text, i);

			yield return t;
			i = t.End;
		}
	}


	/// <summary>Gets if a client command starts at a position.</summary>
	/// <param name="script">Script.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns TRUE if a client command starts at the position, otherwise returns FALSE.</returns>
	private bool _IsClientCommandAt(string script, int position)
	{
		string prefix = ClientCommandPrefix;

		if(string.IsNullOrEmpty(prefix)) { return false; }
		if(string.CompareOrdinal(script, position, prefix, 0, prefix.Length) != 0) { return false; }

		return ((position + prefix.Length < script.Length) && char.IsLetter(script[position + prefix.Length]));
	}


	/// <summary>Creates a client command statement.</summary>
	/// <param name="script">Script.</param>
	/// <param name="start">Start position.</param>
	/// <param name="end">Position after the command.</param>
	/// <returns>Returns the statement.</returns>
	private SqlStatement _CreateClientCommand(string script, int start, int end)
	{
		string text = script[start..end].TrimEnd().TrimEnd(';').TrimEnd();
		string name = text[ClientCommandPrefix.Length..];
		int n = name.IndexOfAny([' ', '\t']);

		if(n >= 0) { name = name[..n]; }
		name = name.ToLowerInvariant();
		return new(text, start, text.Length, SqlStatementKind.CLIENT_COMMAND, name) { SqlOffset = ((name == "set") ? _SetCommand._GetSqlOffset(this, text) : -1) };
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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected properties                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the pairs of opening and closing identifier quotes.</summary>
	/// <remarks>The default implementation returns <c>"…"</c>; SQLite adds <c>[…]</c> and <c>`…`</c>. The first pair is used by
	///          <see cref="QuoteIdentifier"/>.</remarks>
	protected virtual IReadOnlyList<(char Open, char Close)> _IdentifierQuotes
	{
		get { return [('"', '"')]; }
	}


	/// <summary>Gets the characters that start a parameter.</summary>
	/// <remarks>The default implementation returns <c>?</c>, <c>:</c> and <c>@</c>; SQLite adds <c>$</c>. A prefix other than
	///          <c>?</c> is only a parameter when a name follows; otherwise it is an operator (for example <c>::</c>).</remarks>
	protected virtual string _ParameterPrefixes
	{
		get { return "?:@"; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the exception for a text that is no value of a column.</summary>
	/// <param name="text">Text.</param>
	/// <param name="column">Column.</param>
	/// <returns>Returns the exception.</returns>
	protected static FormatException _FormatError(string text, SqlColumn column)
	{
		ArgumentNullException.ThrowIfNull(column);

		string type = (string.IsNullOrEmpty(column.DataTypeName) ? column.Type.Name : column.DataTypeName);
		return new FormatException("databases:edit.error.value".LookUp("\"$text\" is not a value of the type $type.", ("text", text), ("type", type)));
	}


	/// <summary>Reads a decimal number in the culture of a format provider and, failing that, in the invariant culture.</summary>
	/// <remarks>Group separators are not allowed, so that <c>2.5</c> is not read as 25 in German.</remarks>
	/// <param name="text">Text.</param>
	/// <param name="styles">Number styles.</param>
	/// <param name="provider">Format provider.</param>
	/// <param name="value">Receives the number.</param>
	/// <returns>Returns TRUE if the text is a number, otherwise returns FALSE.</returns>
	protected static bool _TryParseNumber(string text, NumberStyles styles, IFormatProvider provider, out decimal value)
	{
		return (decimal.TryParse(text, styles, provider, out value) || decimal.TryParse(text, styles, CultureInfo.InvariantCulture, out value));
	}


	/// <summary>Reads a floating point number in the culture of a format provider and, failing that, in the invariant
	///          culture.</summary>
	/// <param name="text">Text.</param>
	/// <param name="provider">Format provider.</param>
	/// <param name="value">Receives the number.</param>
	/// <returns>Returns TRUE if the text is a number, otherwise returns FALSE.</returns>
	protected static bool _TryParseDouble(string text, IFormatProvider provider, out double value)
	{
		return (double.TryParse(text, NumberStyles.Float, provider, out value) || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value));
	}


	/// <summary>Gets the format providers to read a date with, in order.</summary>
	/// <param name="text">Text.</param>
	/// <param name="provider">Format provider.</param>
	/// <returns>Returns the invariant culture first for ISO dates (<c>yyyy-…</c>), otherwise the format provider first, so
	///          <c>01.02.2024</c> is the first of February in German.</returns>
	protected static IFormatProvider[] _GetDateProviders(string text, IFormatProvider provider)
	{
		bool iso = ((text.Length >= 5) && text[..4].All(char.IsAsciiDigit) && (text[4] == '-'));
		return (iso ? [CultureInfo.InvariantCulture, provider] : [provider, CultureInfo.InvariantCulture]);
	}


	/// <summary>Reads a boolean value: <c>true</c>/<c>false</c>, <c>1</c>/<c>0</c>, <c>yes</c>/<c>no</c>, <c>on</c>/<c>off</c>.</summary>
	/// <param name="text">Text.</param>
	/// <param name="value">Receives the value.</param>
	/// <returns>Returns TRUE if the text is a boolean value, otherwise returns FALSE.</returns>
	protected static bool _TryParseBool(string text, out bool value)
	{
		ArgumentNullException.ThrowIfNull(text);

		switch(text.Trim().ToLowerInvariant())
		{
			case "true":
			case "1":
			case "yes":
			case "on":
				value = true;
				return true;
			case "false":
			case "0":
			case "no":
			case "off":
				value = false;
				return true;
		}
		value = false;
		return false;
	}


	/// <summary>Reads hexadecimal digits, optionally written as <c>0x…</c> or <c>X'…'</c>.</summary>
	/// <param name="text">Text.</param>
	/// <param name="value">Receives the bytes.</param>
	/// <returns>Returns TRUE if the text is a binary value, otherwise returns FALSE.</returns>
	protected static bool _TryParseBytes(string text, [NotNullWhen(true)] out byte[]? value)
	{
		ArgumentNullException.ThrowIfNull(text);

		string hex = text.Trim();
		if(hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) { hex = hex[2..]; }
		else if((hex.Length >= 3) && ((hex[0] == 'X') || (hex[0] == 'x')) && (hex[1] == '\'') && (hex[^1] == '\'')) { hex = hex[2..^1]; }

		value = null;
		if((hex.Length % 2) != 0) { return false; }
		try
		{
			value = Convert.FromHexString(hex);
			return true;
		}
		catch(FormatException) { return false; }
	}


	/// <summary>Gets the signatures of the built-in functions.</summary>
	/// <remarks>Called once, when signatures are needed for the first time. The default implementation reads the ANSI functions
	///          from the resource <c>ansi.functions</c> of this assembly.</remarks>
	/// <returns>Returns the signatures; overloads with fewer parameters come first.</returns>
	protected virtual IEnumerable<SqlFunctionSignature> _GetSignatures()
	{
		return _ReadSignatures(typeof(SqlLanguageBase).Assembly, "ansi.functions");
	}


	/// <summary>Reads signatures from an embedded resource in the format of <see cref="SqlFunctionSignature.Parse"/>.</summary>
	/// <param name="assembly">Assembly.</param>
	/// <param name="name">Resource name.</param>
	/// <returns>Returns the signatures, none if the resource does not exist.</returns>
	protected static IReadOnlyList<SqlFunctionSignature> _ReadSignatures(Assembly assembly, string name)
	{
		ArgumentNullException.ThrowIfNull(assembly);

		using Stream? stream = assembly.GetManifestResourceStream(name);
		if(stream is null) { return []; }

		using StreamReader reader = new(stream);
		return SqlFunctionSignature.Parse(reader.ReadToEnd());
	}


	/// <summary>Reads a DBMS-specific token.</summary>
	/// <remarks>Called at every position before the ANSI rules are applied. The default implementation returns FALSE.</remarks>
	/// <param name="text">Text.</param>
	/// <param name="position">Position.</param>
	/// <param name="token">Token, if one has been read.</param>
	/// <returns>Returns TRUE if a token has been read, otherwise returns FALSE.</returns>
	protected virtual bool _TryReadToken(string text, int position, out SqlToken token)
	{
		token = default;
		return false;
	}


	/// <summary>Gets the block depth after a token of a statement.</summary>
	/// <remarks>Delimiters only split at depth 0. The default implementation always returns 0; SQLite opens a block with
	///          <c>BEGIN</c> inside <c>CREATE TRIGGER</c> and closes it with <c>END</c>.</remarks>
	/// <param name="text">Script.</param>
	/// <param name="tokens">Significant tokens of the statement so far, without white space and comments; positions refer to the
	///                      script.</param>
	/// <param name="depth">Block depth before the last token.</param>
	/// <returns>Returns the block depth after the last token.</returns>
	protected virtual int _GetBlockDepth(string text, IReadOnlyList<SqlToken> tokens, int depth)
	{
		return 0;
	}


	/// <summary>Classifies a statement.</summary>
	/// <remarks>The default implementation classifies by the verb: <c>SELECT</c>, <c>WITH</c>, <c>VALUES</c> and <c>TABLE</c> are
	///          queries, <c>INSERT</c>, <c>UPDATE</c>, <c>DELETE</c>, <c>MERGE</c>, <c>REPLACE</c> and <c>UPSERT</c> are DML,
	///          <c>CREATE</c>, <c>ALTER</c>, <c>DROP</c>, <c>TRUNCATE</c>, <c>COMMENT</c> and <c>RENAME</c> are DDL, <c>GRANT</c>,
	///          <c>REVOKE</c> and <c>DENY</c> are DCL, <c>BEGIN</c>, <c>START</c>, <c>COMMIT</c>, <c>END</c>, <c>ROLLBACK</c>,
	///          <c>SAVEPOINT</c> and <c>RELEASE</c> are transaction control. A <c>WITH</c> statement that contains <c>INSERT</c>,
	///          <c>UPDATE</c> or <c>DELETE</c> is DML.</remarks>
	/// <param name="text">Statement text.</param>
	/// <param name="tokens">Significant tokens of the statement, without white space and comments; positions refer to the
	///                      statement text.</param>
	/// <param name="verb">First keyword in upper case.</param>
	/// <returns>Returns the statement kind.</returns>
	protected virtual SqlStatementKind _Classify(string text, IReadOnlyList<SqlToken> tokens, string verb)
	{
		if(verb == "WITH")
		{
			foreach(SqlToken i in tokens)
			{
				if((i.Kind == SqlTokenKind.KEYWORD) && _DmlVerbs.Contains(i.GetText(text).ToUpperInvariant())) { return SqlStatementKind.DML; }
			}
			return SqlStatementKind.QUERY;
		}

		if(_QueryVerbs.Contains(verb)) { return SqlStatementKind.QUERY; }
		if(_DmlVerbs.Contains(verb)) { return SqlStatementKind.DML; }
		if(_DdlVerbs.Contains(verb)) { return SqlStatementKind.DDL; }
		if(_DclVerbs.Contains(verb)) { return SqlStatementKind.DCL; }
		if(_TransactionVerbs.Contains(verb)) { return SqlStatementKind.TRANSACTION; }

		return SqlStatementKind.OTHER;
	}


	/// <summary>Gets if an identifier needs quotes.</summary>
	/// <remarks>The default implementation returns TRUE for keywords, empty names and names that do not consist of ASCII letters,
	///          digits and underscores or start with a digit. DBMS that fold unquoted names (for example PostgreSQL to lower case)
	///          also return TRUE for names that would be changed.</remarks>
	/// <param name="name">Name.</param>
	/// <returns>Returns TRUE if the identifier needs quotes, otherwise returns FALSE.</returns>
	protected virtual bool _NeedsQuotes(string name)
	{
		if(name.Length == 0) { return true; }
		if(!(char.IsAsciiLetter(name[0]) || (name[0] == '_'))) { return true; }

		foreach(char i in name)
		{
			if(!(char.IsAsciiLetterOrDigit(i) || (i == '_'))) { return true; }
		}
		return _Keywords.Contains(name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlLanguage                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get;
	}


	/// <inheritdoc/>
	public IReadOnlySet<string> Keywords
	{
		get { return _Keywords; }
	}


	/// <inheritdoc/>
	public IReadOnlySet<string> DataTypes
	{
		get { return _DataTypes; }
	}


	/// <inheritdoc/>
	public IReadOnlySet<string> Functions
	{
		get { return _Functions; }
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns <c>/</c>.</remarks>
	public virtual string ClientCommandPrefix
	{
		get { return "/"; }
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns the parameter prefixes except <c>?</c>.</remarks>
	public virtual string BindPrefixes
	{
		get { return _ParameterPrefixes.Replace("?", string.Empty); }
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns all <see cref="BindPrefixes"/>.</remarks>
	public virtual string DefaultBindPrefixes
	{
		get { return BindPrefixes; }
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns FALSE.</remarks>
	public virtual bool DdlCommitsTransaction
	{
		get { return false; }
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns FALSE.</remarks>
	public virtual bool SupportsReturning
	{
		get { return false; }
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns TRUE.</remarks>
	public virtual bool SupportsTransactions
	{
		get { return true; }
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns the statements of SQLite and the common ones of ANSI SQL, for example
	///          <c>SELECT</c>, <c>INSERT INTO</c>, <c>ALTER TABLE</c>, <c>PRAGMA</c> and <c>VACUUM</c>.</remarks>
	public virtual IReadOnlyList<string> StatementKeywords
	{
		get { return _DefaultStatementKeywords; }
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns an empty list.</remarks>
	public virtual IReadOnlyList<string> CompoundStatementKeywords
	{
		get { return []; }
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns <see cref="SqlCompletionDialect.Default"/>.</remarks>
	public virtual SqlCompletionDialect CompletionDialect
	{
		get { return SqlCompletionDialect.Default; }
	}


	/// <inheritdoc/>
	public virtual IReadOnlyList<SqlFunctionSignature> GetSignatures(string name)
	{
		ArgumentNullException.ThrowIfNull(name);

		Dictionary<string, SqlFunctionSignature[]> signatures = LazyInitializer.EnsureInitialized(ref _Signatures, () =>
			_GetSignatures().GroupBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(m => m.Key, m => m.ToArray(), StringComparer.OrdinalIgnoreCase));

		return (signatures.TryGetValue(name, out SqlFunctionSignature[]? rval) ? rval : []);
	}


	/// <inheritdoc/>
	public IEnumerable<SqlToken> Tokenize(string text)
	{
		return Tokenize(text, 0);
	}


	/// <inheritdoc/>
	public virtual IEnumerable<SqlToken> Tokenize(string text, int start)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentOutOfRangeException.ThrowIfNegative(start);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(start, text.Length);

		return _Tokenize(text, start);
	}


	/// <inheritdoc/>
	public virtual IReadOnlyList<SqlStatement> Split(string script)
	{
		ArgumentNullException.ThrowIfNull(script);

		List<SqlStatement> rval = [];
		List<SqlToken> tokens = [];
		int depth = 0;

		for(int pos = 0; pos < script.Length;)
		{
			SqlToken i = _ReadToken(script, pos);

			pos = i.End;
			if((i.Kind == SqlTokenKind.WHITESPACE) || (i.Kind == SqlTokenKind.COMMENT)) { continue; }

			if(tokens.Count == 0)
			{
				if(i.Kind == SqlTokenKind.DELIMITER) { continue; }

				if(_IsClientCommandAt(script, i.Start))
				{
					int eol = script.IndexOfAny(['\r', '\n'], i.Start);

					pos = ((eol < 0) ? script.Length : eol);
					rval.Add(_CreateClientCommand(script, i.Start, pos));
					continue;
				}
			}

			if((i.Kind == SqlTokenKind.DELIMITER) && (depth == 0))
			{
				rval.Add(_CreateStatement(script, tokens));
				tokens.Clear();
				continue;
			}

			tokens.Add(i);
			depth = _GetBlockDepth(script, tokens, depth);
		}

		if(tokens.Count > 0) { rval.Add(_CreateStatement(script, tokens)); }
		return rval;
	}


	/// <inheritdoc/>
	public virtual SqlStatement? GetStatementAt(string script, int position)
	{
		SqlStatement? rval = null;

		foreach(SqlStatement i in Split(script))
		{
			if(i.Start > position) { break; }
			rval = i;
		}
		return rval;
	}


	/// <inheritdoc/>
	public virtual string QuoteIdentifier(string name)
	{
		ArgumentNullException.ThrowIfNull(name);

		if(!_NeedsQuotes(name)) { return name; }

		(char open, char close) = _IdentifierQuotes[0];
		return open + name.Replace(close.ToString(), new string(close, 2)) + close;
	}


	/// <inheritdoc/>
	public virtual string QuoteQualifiedName(params string[] parts)
	{
		ArgumentNullException.ThrowIfNull(parts);
		if(parts.Length == 0) { throw new ArgumentException("At least one name part is required.", nameof(parts)); }

		return string.Join('.', parts.Select(QuoteIdentifier));
	}


	/// <inheritdoc/>
	public virtual IReadOnlyList<SqlBindReference> GetBindReferences(string text, string prefixes)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(prefixes);

		List<SqlBindReference> rval = [];
		if(prefixes.Length == 0) { return rval; }

		foreach(SqlToken i in Tokenize(text))
		{
			if((i.Kind != SqlTokenKind.PARAMETER) || (i.Length < 2) || (!prefixes.Contains(text[i.Start]))) { continue; }

			string name = text.Substring(i.Start + 1, i.Length - 1);
			if(SqlBindVariable.IsValidName(name)) { rval.Add(new(text[i.Start], name, i.Start)); }
		}
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns <c>SELECT</c> followed by the expression.</remarks>
	public virtual string GetExpressionQuery(string expression)
	{
		ArgumentNullException.ThrowIfNull(expression);
		return "SELECT " + expression;
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation writes strings, numbers, booleans as <c>1</c>/<c>0</c>, byte arrays as <c>X'…'</c>,
	///          GUIDs as strings and date and time values as strings in the format <c>yyyy-MM-dd HH:mm:ss.fffffff</c>.</remarks>
	public virtual string FormatLiteral(object? value)
	{
		switch(value)
		{
			case null:
			case DBNull:
				return "NULL";
			case string s:
				return "'" + s.Replace("'", "''") + "'";
			case char c:
				return ((c == '\'') ? "''''" : ("'" + c + "'"));
			case bool b:
				return (b ? "1" : "0");
			case byte[] bytes:
				return "X'" + Convert.ToHexString(bytes) + "'";
			case float f when (!float.IsFinite(f)):
				throw new NotSupportedException("NaN and infinity cannot be written as SQL literals.");
			case double d when (!double.IsFinite(d)):
				throw new NotSupportedException("NaN and infinity cannot be written as SQL literals.");
			case Enum e:
				return Convert.ToInt64(e, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
			case sbyte or byte or short or ushort or int or uint or long or ulong or decimal:
				return Convert.ToString(value, CultureInfo.InvariantCulture)!;
			case float f:
				return f.ToString("R", CultureInfo.InvariantCulture);
			case double d:
				return d.ToString("R", CultureInfo.InvariantCulture);
			case DateTime dt:
				return "'" + dt.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture) + "'";
			case DateTimeOffset dto:
				return "'" + dto.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture) + "'";
			case DateOnly da:
				return "'" + da.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "'";
			case TimeOnly ti:
				return "'" + ti.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture) + "'";
			case Guid g:
				return "'" + g.ToString("D") + "'";
		}
		throw new NotSupportedException($"Values of type {value?.GetType().FullName} cannot be written as SQL literals.");
	}

	/// <inheritdoc/>
	/// <remarks>The default implementation returns <c>SAVEPOINT name</c>.</remarks>
	public virtual string? GetSavepointStatement(string name)
	{
		ArgumentException.ThrowIfNullOrEmpty(name);
		return ("SAVEPOINT " + name);
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns <c>ROLLBACK TO SAVEPOINT name</c>.</remarks>
	public virtual string? GetRollbackToSavepointStatement(string name)
	{
		ArgumentException.ThrowIfNullOrEmpty(name);
		return ("ROLLBACK TO SAVEPOINT " + name);
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns <c>RELEASE SAVEPOINT name</c>.</remarks>
	public virtual string? GetReleaseSavepointStatement(string name)
	{
		ArgumentException.ThrowIfNullOrEmpty(name);
		return ("RELEASE SAVEPOINT " + name);
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation returns FALSE for columns of the .NET types <see cref="T:byte[]"/>, <see cref="float"/>
	///          and <see cref="double"/>, otherwise TRUE.</remarks>
	public virtual bool IsComparable(SqlColumn column)
	{
		ArgumentNullException.ThrowIfNull(column);

		Type type = (Nullable.GetUnderlyingType(column.Type) ?? column.Type);
		return ((type != typeof(byte[])) && (type != typeof(float)) && (type != typeof(double)));
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation converts by the .NET type of the column (<see cref="SqlColumn.Type"/>).</remarks>
	public virtual object? ParseValue(string text, SqlColumn column, IFormatProvider? provider = null)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(column);

		Type type = (Nullable.GetUnderlyingType(column.Type) ?? column.Type);
		string t = text.Trim();
		provider ??= CultureInfo.CurrentCulture;

		if((type == typeof(string)) || (type == typeof(object))) { return text; }
		if(type == typeof(char))
		{
			if(text.Length != 1) { throw _FormatError(text, column); }
			return text[0];
		}
		if(type == typeof(byte[])) { return (_TryParseBytes(t, out byte[]? bytes) ? bytes : throw _FormatError(text, column)); }
		if(type == typeof(bool)) { return (_TryParseBool(t, out bool b) ? b : throw _FormatError(text, column)); }
		if(type == typeof(Guid)) { return (Guid.TryParse(t, out Guid g) ? g : throw _FormatError(text, column)); }
		IFormatProvider[] dates = _GetDateProviders(t, provider);
		if(type == typeof(DateTimeOffset))
		{
			foreach(IFormatProvider i in dates)
			{
				if(DateTimeOffset.TryParse(t, i, DateTimeStyles.AllowWhiteSpaces, out DateTimeOffset o)) { return o; }
			}
			throw _FormatError(text, column);
		}
		if(type == typeof(DateOnly))
		{
			foreach(IFormatProvider i in dates)
			{
				if(DateOnly.TryParse(t, i, out DateOnly da)) { return da; }
			}
			throw _FormatError(text, column);
		}
		if(type == typeof(TimeOnly))
		{
			return ((TimeOnly.TryParse(t, CultureInfo.InvariantCulture, out TimeOnly ti) || TimeOnly.TryParse(t, provider, out ti)) ? ti : throw _FormatError(text, column));
		}
		if(type == typeof(TimeSpan)) { return (TimeSpan.TryParse(t, CultureInfo.InvariantCulture, out TimeSpan ts) ? ts : throw _FormatError(text, column)); }

		try
		{
			switch(Type.GetTypeCode(type))
			{
				case TypeCode.SByte:
				case TypeCode.Byte:
				case TypeCode.Int16:
				case TypeCode.UInt16:
				case TypeCode.Int32:
				case TypeCode.UInt32:
				case TypeCode.Int64:
				case TypeCode.UInt64:
					if(!_TryParseNumber(t, NumberStyles.Integer, provider, out decimal n)) { throw _FormatError(text, column); }
					return Convert.ChangeType(n, type, CultureInfo.InvariantCulture);
				case TypeCode.Decimal:
					return (_TryParseNumber(t, NumberStyles.Float, provider, out decimal d) ? d : throw _FormatError(text, column));
				case TypeCode.Single:
				case TypeCode.Double:
					if(!_TryParseDouble(t, provider, out double f)) { throw _FormatError(text, column); }
					return ((type == typeof(float)) ? (float) f : f);
				case TypeCode.DateTime:
					if(DateTime.TryParse(t, dates[0], DateTimeStyles.AllowWhiteSpaces, out DateTime dt) ||
					   DateTime.TryParse(t, dates[1], DateTimeStyles.AllowWhiteSpaces, out dt))
					{
						return dt;
					}
					throw _FormatError(text, column);
			}
		}
		catch(OverflowException) { throw _FormatError(text, column); }

		return text;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Key;
	}
}
