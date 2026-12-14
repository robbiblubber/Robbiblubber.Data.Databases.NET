namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class defines the capabilities of <see cref="SqlServerProvider"/> that depend on Microsoft.Data.SqlClient
///          (<see cref="IDbCapabilities"/>).</summary>
/// <remarks>With a connection of its own, the provider has all of them; as guest on the connection of another provider, such as
///          ODBC, it has none of them.</remarks>
public static class SqlServerCapabilities
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Numbers with more digits than <see cref="decimal"/> holds (<c>decimal(38)</c>) are read exactly, as text. Without
	///          it, the driver decides.</summary>
	public const string LARGE_NUMBERS = "sqlserver.largenumbers";

	/// <summary>Values of the CLR types <c>hierarchyid</c>, <c>geometry</c> and <c>geography</c> and of user-defined CLR types are
	///          read as their bytes instead of failing.</summary>
	public const string CLR_TYPES = "sqlserver.clrtypes";

	/// <summary>Messages (<c>PRINT</c>, <c>RAISERROR</c>) come with their severity, state, line and procedure.</summary>
	public const string MESSAGE_DETAILS = "sqlserver.messagedetails";

	/// <summary>Bulk inserts send the rows with <c>SqlBulkCopy</c> (<see cref="SqlServerBulkInsert"/>) instead of
	///          <c>INSERT … VALUES</c> statements.</summary>
	public const string BULK_COPY = "sqlserver.bulkcopy";

	/// <summary>The connection can switch to another database by opening it again (<see cref="SqlServerProvider.ChangeDatabaseAsync"/>);
	///          unlike <c>USE</c>, this also works with Azure SQL Database.</summary>
	public const string CHANGE_DATABASE = "sqlserver.changedatabase";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static members                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Capabilities that need SqlClient.</summary>
	internal static readonly IReadOnlySet<string> _Native = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { LARGE_NUMBERS, CLR_TYPES, MESSAGE_DETAILS, CHANGE_DATABASE, BULK_COPY };
}
