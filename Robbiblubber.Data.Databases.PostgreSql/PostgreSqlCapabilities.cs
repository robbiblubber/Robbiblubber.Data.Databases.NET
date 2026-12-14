namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class defines the capabilities of <see cref="PostgreSqlProvider"/> that depend on Npgsql
///          (<see cref="IDbCapabilities"/>).</summary>
/// <remarks>With a connection of its own, the provider has all of them; as guest on the connection of another provider, such as
///          ODBC, it has none of them.</remarks>
public static class PostgreSqlCapabilities
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Notifications of <c>LISTEN</c> arrive as messages.</summary>
	public const string NOTIFICATIONS = "postgresql.notifications";

	/// <summary>The connection can switch to another database (<see cref="PostgreSqlProvider.ChangeDatabaseAsync"/>).</summary>
	public const string CHANGE_DATABASE = "postgresql.changedatabase";

	/// <summary>The default schema of the connection can be set (<see cref="PostgreSqlProvider.ChangeSearchPathAsync"/>).</summary>
	public const string CHANGE_SCHEMA = "postgresql.changeschema";

	/// <summary><c>COPY … FROM STDIN</c> and <c>COPY … TO STDOUT</c> stream their data. Without it, import, export, bulk inserts
	///          and scripts work with <c>SELECT</c> and <c>INSERT</c> instead, which is slower.</summary>
	public const string COPY = "postgresql.copy";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static members                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Capabilities that need Npgsql.</summary>
	internal static readonly IReadOnlySet<string> _Npgsql = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { NOTIFICATIONS, CHANGE_DATABASE, CHANGE_SCHEMA, COPY };
}
