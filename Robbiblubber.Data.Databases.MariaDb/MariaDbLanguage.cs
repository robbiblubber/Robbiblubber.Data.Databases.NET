namespace Robbiblubber.Data.Databases.MariaDb;

using Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class implements the SQL language of MariaDB.</summary>
/// <remarks>The rules MariaDB shares with MySQL are implemented by <see cref="MySqlBaseLanguage"/>; this class adds the keywords,
///          data types and functions of MariaDB, for example sequences (<c>NEXTVAL()</c>), system versioning
///          (<c>FOR SYSTEM_TIME</c>) and the types <c>UUID</c>, <c>INET4</c> and <c>INET6</c>.</remarks>
public sealed class MariaDbLanguage: MySqlBaseLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords of MariaDB that MySQL does not have.</summary>
	private static readonly string[] _Keywords =
	[
		"ATOMIC", "BODY", "CYCLE", "HISTORY", "IGNORED", "INCREMENT", "MINVALUE", "NOCACHE", "NOCYCLE", "NOMAXVALUE", "NOMINVALUE",
		"PACKAGE", "PERIOD", "PERSISTENT", "ROWNUM", "SEQUENCE", "SYSTEM_TIME", "VERSIONING"
	];


	/// <summary>Data types of MariaDB that MySQL does not have.</summary>
	private static readonly string[] _DataTypes = ["INET4", "INET6", "UUID", "VECTOR"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Instance.</summary>
	public static readonly MariaDbLanguage Instance = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	private MariaDbLanguage(): base("mariadb", _Keywords, _DataTypes, _ReadSignatures(typeof(MariaDbLanguage).Assembly, "mariadb.functions").Select(m => m.Name))
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseLanguage                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Adds the functions of <c>mariadb.functions</c>.</remarks>
	protected override IEnumerable<SqlFunctionSignature> _GetSignatures()
	{
		return [.. base._GetSignatures(), .. _ReadSignatures(typeof(MariaDbLanguage).Assembly, "mariadb.functions")];
	}
}
