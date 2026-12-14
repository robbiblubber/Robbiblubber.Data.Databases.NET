namespace Robbiblubber.Data.Databases.MySql;

using System.Data.Common;

using Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class implements the SQL interpreter for MySQL.</summary>
/// <remarks>The behavior MySQL shares with MariaDB is implemented by <see cref="MySqlBaseInterpreter"/>; this class connects it
///          to the messages of MySqlConnector.</remarks>
public class MySqlInterpreter: MySqlBaseInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	/// <exception cref="ArgumentNullException">Thrown when the provider is NULL.</exception>
	public MySqlInterpreter(IDbProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseInterpreter                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Observes the <c>InfoMessage</c> event of MySqlConnector.</remarks>
	protected override IDisposable? _ObserveMessages(DbConnection connection, Action<SqlMessageSeverity, int, string> add)
	{
		return _MySqlConnection._Observe(connection, add);
	}
}
