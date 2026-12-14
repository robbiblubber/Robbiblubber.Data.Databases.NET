namespace Robbiblubber.Data.Databases.Odbc;

using System.Collections.Concurrent;
using System.Data.Odbc;
using System.Runtime.CompilerServices;



/// <summary>This class implements the SQL interpreter for ODBC.</summary>
/// <remarks><para>Without key information (<see cref="System.Data.CommandBehavior.KeyInfo"/>), drivers do not report the base
///          tables of result columns; key information is not requested, because some drivers crash on it (the MariaDB driver,
///          for example, on <c>SELECT count(*)</c>). <see cref="SqlInterpreter"/> takes the base table of simple queries on one
///          table from the statement instead.</para>
///          <para>Messages of the driver (<see cref="OdbcConnection.InfoMessage"/>), for example notices of PostgreSQL or warnings of
///          MariaDB, are returned as <see cref="SqlMessage"/> after the results of the statement: SQL states of class
///          <c>01</c> as <see cref="SqlMessageSeverity.WARNING"/>, others as <see cref="SqlMessageSeverity.INFO"/>.</para></remarks>
public class OdbcInterpreter: SqlInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	/// <exception cref="ArgumentNullException">Thrown when the provider is NULL.</exception>
	public OdbcInterpreter(IDbProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the messages of an event of the driver.</summary>
	/// <param name="e">Event arguments.</param>
	/// <returns>Returns the severity and text of each message, without duplicates.</returns>
	internal static IEnumerable<(SqlMessageSeverity Severity, string Text)> _GetMessages(OdbcInfoMessageEventArgs e)
	{
		HashSet<string> seen = [];
		foreach(OdbcError i in e.Errors)
		{
			string text = _OdbcException._Undouble((i.Message ?? string.Empty).Trim());
			if((text.Length == 0) || !seen.Add(text)) { continue; }
			yield return (_GetSeverity(i.SQLState), text);
		}
	}


	/// <summary>Gets the severity of a SQL state.</summary>
	/// <param name="sqlState">SQL state.</param>
	/// <returns>Returns <see cref="SqlMessageSeverity.WARNING"/> for class <c>01</c>, otherwise
	///          <see cref="SqlMessageSeverity.INFO"/>.</returns>
	internal static SqlMessageSeverity _GetSeverity(string? sqlState)
	{
		return ((sqlState?.StartsWith("01", StringComparison.Ordinal) == true) ? SqlMessageSeverity.WARNING : SqlMessageSeverity.INFO);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlInterpreter                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override async IAsyncEnumerable<SqlResult> _ExecuteStatementAsync(SqlStatement statement, SqlExecutionOptions options,
																				 [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		OdbcConnection? connection = (Provider.Connection as _OdbcConnection)?._Inner;
		ConcurrentQueue<(SqlMessageSeverity, string)> messages = new();
		void collect(object? sender, OdbcInfoMessageEventArgs e) { foreach((SqlMessageSeverity, string) i in _GetMessages(e)) { messages.Enqueue(i); } }

		if(connection is not null) { connection.InfoMessage += collect; }
		try
		{
			await foreach(SqlResult i in base._ExecuteStatementAsync(statement, options, cancellationToken).ConfigureAwait(false))
			{
				while(messages.TryDequeue(out (SqlMessageSeverity Severity, string Text) m)) { yield return new SqlMessage(statement, m.Severity, m.Text); }
				yield return i;
			}
		}
		finally
		{
			if(connection is not null) { connection.InfoMessage -= collect; }
		}

		while(messages.TryDequeue(out (SqlMessageSeverity Severity, string Text) m)) { yield return new SqlMessage(statement, m.Severity, m.Text); }
	}
}
