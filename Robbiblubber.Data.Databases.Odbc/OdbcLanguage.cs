namespace Robbiblubber.Data.Databases.Odbc;



/// <summary>This class implements the SQL language of an ODBC connection.</summary>
/// <remarks><para>The language does not know the dialect of the DBMS. It has the ANSI rules of <see cref="SqlLanguageBase"/> and
///          adds what the driver reports: the identifier quotes and the data types of the database. Keywords are the ANSI keywords
///          and the reserved words of ODBC.</para>
///          <para>Bind variables have the prefixes <c>:</c> and <c>$</c>, by default <c>:</c>; <c>@</c> is left to the DBMS, for
///          example for the variables of SQL Server and MySQL. The driver gets positional markers (<c>?</c>).</para></remarks>
public sealed class OdbcLanguage: SqlLanguageBase, ISqlLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reserved words of ODBC 3.</summary>
	private static readonly string[] _OdbcKeywords =
	[
		"ABSOLUTE", "ACTION", "ADA", "ADD", "ALL", "ALLOCATE", "ALTER", "AND", "ANY", "ARE", "AS", "ASC", "ASSERTION", "AT",
		"AUTHORIZATION", "AVG", "BEGIN", "BETWEEN", "BIT", "BIT_LENGTH", "BOTH", "BY", "CASCADE", "CASCADED", "CASE", "CAST",
		"CATALOG", "CHAR", "CHAR_LENGTH", "CHARACTER", "CHARACTER_LENGTH", "CHECK", "CLOSE", "COALESCE", "COLLATE", "COLLATION",
		"COLUMN", "COMMIT", "CONNECT", "CONNECTION", "CONSTRAINT", "CONSTRAINTS", "CONTINUE", "CONVERT", "CORRESPONDING", "COUNT",
		"CREATE", "CROSS", "CURRENT", "CURRENT_DATE", "CURRENT_TIME", "CURRENT_TIMESTAMP", "CURRENT_USER", "CURSOR", "DATE",
		"DAY", "DEALLOCATE", "DEC", "DECIMAL", "DECLARE", "DEFAULT", "DEFERRABLE", "DEFERRED", "DELETE", "DESC", "DESCRIBE",
		"DESCRIPTOR", "DIAGNOSTICS", "DISCONNECT", "DISTINCT", "DOMAIN", "DOUBLE", "DROP", "ELSE", "END", "END-EXEC", "ESCAPE",
		"EXCEPT", "EXCEPTION", "EXEC", "EXECUTE", "EXISTS", "EXTERNAL", "EXTRACT", "FALSE", "FETCH", "FIRST", "FLOAT", "FOR",
		"FOREIGN", "FORTRAN", "FOUND", "FROM", "FULL", "GET", "GLOBAL", "GO", "GOTO", "GRANT", "GROUP", "HAVING", "HOUR",
		"IDENTITY", "IMMEDIATE", "IN", "INCLUDE", "INDEX", "INDICATOR", "INITIALLY", "INNER", "INPUT", "INSENSITIVE", "INSERT",
		"INT", "INTEGER", "INTERSECT", "INTERVAL", "INTO", "IS", "ISOLATION", "JOIN", "KEY", "LANGUAGE", "LAST", "LEADING",
		"LEFT", "LEVEL", "LIKE", "LOCAL", "LOWER", "MATCH", "MAX", "MIN", "MINUTE", "MODULE", "MONTH", "NAMES", "NATIONAL",
		"NATURAL", "NCHAR", "NEXT", "NO", "NONE", "NOT", "NULL", "NULLIF", "NUMERIC", "OCTET_LENGTH", "OF", "ON", "ONLY",
		"OPEN", "OPTION", "OR", "ORDER", "OUTER", "OUTPUT", "OVERLAPS", "PAD", "PARTIAL", "PASCAL", "POSITION", "PRECISION",
		"PREPARE", "PRESERVE", "PRIMARY", "PRIOR", "PRIVILEGES", "PROCEDURE", "PUBLIC", "READ", "REAL", "REFERENCES",
		"RELATIVE", "RESTRICT", "REVOKE", "RIGHT", "ROLLBACK", "ROWS", "SCHEMA", "SCROLL", "SECOND", "SECTION", "SELECT",
		"SESSION", "SESSION_USER", "SET", "SIZE", "SMALLINT", "SOME", "SPACE", "SQL", "SQLCA", "SQLCODE", "SQLERROR",
		"SQLSTATE", "SQLWARNING", "SUBSTRING", "SUM", "SYSTEM_USER", "TABLE", "TEMPORARY", "THEN", "TIME", "TIMESTAMP",
		"TIMEZONE_HOUR", "TIMEZONE_MINUTE", "TO", "TRAILING", "TRANSACTION", "TRANSLATE", "TRANSLATION", "TRIM", "TRUE", "UNION",
		"UNIQUE", "UNKNOWN", "UPDATE", "UPPER", "USAGE", "USER", "USING", "VALUE", "VALUES", "VARCHAR", "VARYING", "VIEW",
		"WHEN", "WHENEVER", "WHERE", "WITH", "WORK", "WRITE", "YEAR", "ZONE"
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Language without profile: ANSI identifier quotes and data types.</summary>
	public static readonly OdbcLanguage Default = new("\"", "\"", []);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Identifier quotes.</summary>
	private readonly (char Open, char Close)[] _Quotes;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="quotePrefix">Opening identifier quote the driver reports; empty or blank if the DBMS has none.</param>
	/// <param name="quoteSuffix">Closing identifier quote the driver reports.</param>
	/// <param name="dataTypes">Data types the driver reports; the ANSI types are added.</param>
	public OdbcLanguage(string quotePrefix, string quoteSuffix, IEnumerable<string> dataTypes):
		   base("odbc", _AnsiKeywords.Concat(_OdbcKeywords), _AnsiDataTypes.Concat(dataTypes ?? []))
	{
		char open = (string.IsNullOrWhiteSpace(quotePrefix) ? '"' : quotePrefix.Trim()[0]);
		char close = (string.IsNullOrWhiteSpace(quoteSuffix) ? open : quoteSuffix.Trim()[0]);

		_Quotes = (((open == '"') && (close == '"')) ? [('"', '"')] : [(open, close), ('"', '"')]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlLanguageBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns the quotes of the driver and <c>"…"</c>.</remarks>
	protected override IReadOnlyList<(char Open, char Close)> _IdentifierQuotes
	{
		get { return _Quotes; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>?</c>, <c>:</c>, <c>@</c> and <c>$</c>.</remarks>
	protected override string _ParameterPrefixes
	{
		get { return "?:@$"; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>:</c> and <c>$</c>.</remarks>
	public override string BindPrefixes
	{
		get { return ":$"; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>:</c>.</remarks>
	public override string DefaultBindPrefixes
	{
		get { return ":"; }
	}
}
