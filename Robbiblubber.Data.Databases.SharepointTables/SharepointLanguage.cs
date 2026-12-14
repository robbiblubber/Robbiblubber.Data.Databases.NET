namespace Robbiblubber.Data.Databases.SharepointTables;

using System.Globalization;



/// <summary>This class describes the SQL language of SharePoint lists: the subset that the driver
///          <see cref="Robbiblubber.Data.SharepointTables.SharepointConnection"/> understands.</summary>
/// <remarks><para>Statements: <c>SELECT</c> with columns or <c>*</c>, <c>WHERE</c>, <c>ORDER BY</c>, <c>TOP</c>, <c>LIMIT</c> and
///          <c>OFFSET</c> on one list; <c>INSERT … VALUES</c>, <c>UPDATE … SET</c> and <c>DELETE</c> with values and parameters.
///          There are no joins, functions, aggregates or transactions.</para>
///          <para>Definitions: <c>CREATE TABLE</c>, <c>ALTER TABLE … ADD|DROP|ALTER COLUMN</c> and <c>DROP TABLE</c> create,
///          change and delete lists and columns; the types are the column types of the driver (and <c>DATE</c> for dates without
///          time), the options <c>NOT NULL</c>, <c>DEFAULT</c>, <c>UNIQUE</c>, <c>INDEXED</c>, <c>DISPLAY 'name'</c> and
///          <c>DESCRIPTION 'text'</c>.</para>
///          <para>Identifiers can be quoted with <c>"…"</c>, <c>[…]</c> and <c>`…`</c>; parameters start with <c>@</c>,
///          <c>:</c> or <c>$</c>. Dates are written as ISO texts in UTC, for example <c>'2026-11-10T08:00:00Z'</c>.</para></remarks>
public sealed class SharepointLanguage: SqlLanguageBase, ISqlLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords of the driver, including those it recognizes to report that they are not supported.</summary>
	private static readonly string[] _SharepointKeywords =
	[
		"ADD", "ALTER", "AND", "AS", "ASC", "BETWEEN", "BY", "CHOICES", "COLUMN", "CREATE", "CROSS", "DEFAULT", "DELETE", "DESC",
		"DESCRIPTION", "DISPLAY", "DISTINCT", "DROP", "EXISTS", "FALSE", "FROM", "GROUP", "HAVING", "IF", "IN", "INDEXED", "INNER",
		"INSERT", "INTO", "IS", "JOIN", "KEY", "LEFT", "LIKE", "LIMIT", "NOT", "NULL", "OFFSET", "ON", "OR", "ORDER", "PRIMARY",
		"RIGHT", "SELECT", "SET", "TABLE", "TOP", "TRUE", "UNION", "UNIQUE", "UPDATE", "VALUES", "WHERE"
	];

	/// <summary>Data types: the column types of SharePoint lists, as the driver names them.</summary>
	private static readonly string[] _SharepointDataTypes =
	[
		"APPROVAL_STATUS", "BOOLEAN", "CALCULATED", "CHOICE", "COMPUTED", "COUNTER", "CURRENCY", "DATE", "DATE_TIME", "GEOLOCATION",
		"HYPERLINK", "LOCATION", "LOOKUP", "MULTI_CHOICE", "MULTI_LOOKUP", "MULTI_PERSON", "MULTI_TERM", "NOTE", "NUMBER", "PERSON",
		"PICTURE", "TERM", "TEXT", "THUMBNAIL"
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared instance.</summary>
	public static readonly SharepointLanguage Instance = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	private SharepointLanguage(): base(SharepointProviderDescriptor.KEY, _SharepointKeywords, _SharepointDataTypes, [])
	{}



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
		get { return "@:$"; }
	}


	/// <inheritdoc/>
	/// <remarks>The driver has no functions.</remarks>
	protected override IEnumerable<SqlFunctionSignature> _GetSignatures()
	{
		return [];
	}


	/// <inheritdoc/>
	/// <remarks>Returns FALSE: SharePoint lists do not support transactions.</remarks>
	public override bool SupportsTransactions
	{
		get { return false; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns NULL: SharePoint lists have no savepoints.</remarks>
	public override string? GetSavepointStatement(string name)
	{
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>Returns NULL: SharePoint lists have no savepoints.</remarks>
	public override string? GetRollbackToSavepointStatement(string name)
	{
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>Returns NULL: SharePoint lists have no savepoints.</remarks>
	public override string? GetReleaseSavepointStatement(string name)
	{
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>Booleans are written as <c>TRUE</c> and <c>FALSE</c>; date and time values as ISO texts in UTC
	///          (<c>'2026-11-10T08:00:00Z'</c>), local times are converted; dates without time as <c>'2026-11-10'</c>.</remarks>
	public override string FormatLiteral(object? value)
	{
		switch(value)
		{
			case bool b:
				return (b ? "TRUE" : "FALSE");
			case DateTime dt:
				if(dt.Kind == DateTimeKind.Local) { dt = dt.ToUniversalTime(); }
				return "'" + dt.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) + "'";
			case DateTimeOffset dto:
				return "'" + dto.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture) + "'";
		}
		return base.FormatLiteral(value);
	}
}
