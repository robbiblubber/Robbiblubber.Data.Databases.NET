namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class defines the capabilities of <see cref="OracleProvider"/> that depend on ODP.NET
///          (<see cref="IDbCapabilities"/>).</summary>
/// <remarks>With a connection of its own, the provider has all of them; as guest on the connection of another provider, such as
///          ODBC, it has none of them.</remarks>
public static class OracleCapabilities
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Values of <c>TIMESTAMP WITH TIME ZONE</c> are read with their offset (<see cref="DateTimeOffset"/>). Without it,
	///          they are read as the driver returns them, for example as text.</summary>
	public const string TIMESTAMP_TZ = "oracle.timestamptz";

	/// <summary>Numbers with more digits than <see cref="decimal"/> holds are read exactly, as text. Without it, the driver
	///          decides; ODBC drivers return them as text or round them.</summary>
	public const string LARGE_NUMBERS = "oracle.largenumbers";

	/// <summary>Result sets of <c>DBMS_SQL.RETURN_RESULT</c> in PL/SQL blocks are returned as results.</summary>
	public const string IMPLICIT_RESULTS = "oracle.implicitresults";

	/// <summary>The connection can switch to another container of a container database
	///          (<see cref="OracleProvider.ChangeContainerAsync"/>).</summary>
	public const string CHANGE_CONTAINER = "oracle.changecontainer";

	/// <summary>The default schema of the connection can be set (<see cref="OracleProvider.ChangeSchemaAsync"/>).</summary>
	public const string CHANGE_SCHEMA = "oracle.changeschema";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static members                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Capabilities that need ODP.NET.</summary>
	internal static readonly IReadOnlySet<string> _Native = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { TIMESTAMP_TZ, LARGE_NUMBERS, IMPLICIT_RESULTS, CHANGE_CONTAINER, CHANGE_SCHEMA };
}
