namespace Robbiblubber.Data.Databases.MySql;

using Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class implements the SQL language of MySQL.</summary>
/// <remarks>The rules MySQL shares with MariaDB are implemented by <see cref="MySqlBaseLanguage"/>; this class adds the keywords,
///          data types and functions of MySQL, for example <c>VECTOR</c>, <c>UUID_TO_BIN()</c> and the JSON operators
///          <c>-&gt;</c> and <c>-&gt;&gt;</c>.</remarks>
public sealed class MySqlLanguage: MySqlBaseLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords of MySQL that MariaDB does not have.</summary>
	private static readonly string[] _Keywords =
	[
		"ACTIVE", "ARRAY", "BUCKETS", "ENFORCED", "GTID_ONLY", "HISTOGRAM", "INACTIVE", "MEMBER", "OJ", "RESOURCE", "RETAIN", "SECONDARY",
		"SECONDARY_ENGINE", "SRID", "VCPU"
	];


	/// <summary>Data types of MySQL that MariaDB does not have.</summary>
	private static readonly string[] _DataTypes = ["VECTOR"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Instance.</summary>
	public static readonly MySqlLanguage Instance = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	private MySqlLanguage(): base("mysql", _Keywords, _DataTypes, _ReadSignatures(typeof(MySqlLanguage).Assembly, "mysql.functions").Select(m => m.Name))
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseLanguage                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Adds the functions of <c>mysql.functions</c>.</remarks>
	protected override IEnumerable<SqlFunctionSignature> _GetSignatures()
	{
		return [.. base._GetSignatures(), .. _ReadSignatures(typeof(MySqlLanguage).Assembly, "mysql.functions")];
	}
}
