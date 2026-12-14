namespace Robbiblubber.Data.Databases.Remote;

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

using Robbiblubber.Data.Remote;
using Robbiblubber.Data.Remote.Client;



/// <summary>This class implements the SQL interpreter for remote connections.</summary>
/// <remarks>Notices of the host (<see cref="RemoteConnection.Notice"/>), for example warnings of the JDBC driver or notices of
///          PostgreSQL, are returned as <see cref="SqlMessage"/> after the results of the statement: warnings as
///          <see cref="SqlMessageSeverity.WARNING"/>, others as <see cref="SqlMessageSeverity.INFO"/>.</remarks>
public class RemoteInterpreter: SqlInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	/// <exception cref="ArgumentNullException">Thrown when the provider is NULL.</exception>
	public RemoteInterpreter(IDbProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the severity of a notice.</summary>
	/// <param name="e">Event arguments.</param>
	/// <returns>Returns <see cref="SqlMessageSeverity.WARNING"/> for warnings and SQL states of class <c>01</c>, otherwise
	///          <see cref="SqlMessageSeverity.INFO"/>.</returns>
	internal static SqlMessageSeverity _GetSeverity(RemoteNoticeEventArgs e)
	{
		return (((e.Severity == RemoteNoticeSeverity.WARNING) || (e.SqlState?.StartsWith("01", StringComparison.Ordinal) == true)) ?
				SqlMessageSeverity.WARNING : SqlMessageSeverity.INFO);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlInterpreter                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override async IAsyncEnumerable<SqlResult> _ExecuteStatementAsync(SqlStatement statement, SqlExecutionOptions options,
																				 [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		RemoteConnection? connection = (Provider.Connection as RemoteConnection);
		ConcurrentQueue<(SqlMessageSeverity, string)> messages = new();
		void collect(object? sender, RemoteNoticeEventArgs e)
		{
			string text = (e.Text ?? string.Empty).Trim();
			if(text.Length > 0) { messages.Enqueue((_GetSeverity(e), text)); }
		}

		if(connection is not null) { connection.Notice += collect; }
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
			if(connection is not null) { connection.Notice -= collect; }
		}

		while(messages.TryDequeue(out (SqlMessageSeverity Severity, string Text) m)) { yield return new SqlMessage(statement, m.Severity, m.Text); }
	}
}
