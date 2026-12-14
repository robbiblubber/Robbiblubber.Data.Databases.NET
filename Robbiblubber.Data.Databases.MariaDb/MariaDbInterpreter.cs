namespace Robbiblubber.Data.Databases.MariaDb;

using System.Data.Common;

using Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class implements the SQL interpreter for MariaDB.</summary>
/// <remarks>The behavior MariaDB shares with MySQL is implemented by <see cref="MySqlBaseInterpreter"/>; this class connects it
///          to the messages of MySqlConnector.</remarks>
public class MariaDbInterpreter: MySqlBaseInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	/// <exception cref="ArgumentNullException">Thrown when the provider is NULL.</exception>
	public MariaDbInterpreter(IDbProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseInterpreter                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Observes the <c>InfoMessage</c> event of MySqlConnector.</remarks>
	protected override IDisposable? _ObserveMessages(DbConnection connection, Action<SqlMessageSeverity, int, string> add)
	{
		return _MariaDbConnection._Observe(connection, add);
	}


	/// <inheritdoc/>
	/// <remarks>MariaDB keeps the warnings for statements without tables; a query on <c>information_schema</c> that returns no
	///          rows clears them.</remarks>
	protected override string? _GetClearWarningsStatement()
	{
		return "SELECT 1 FROM information_schema.ENGINES LIMIT 0";
	}
}
