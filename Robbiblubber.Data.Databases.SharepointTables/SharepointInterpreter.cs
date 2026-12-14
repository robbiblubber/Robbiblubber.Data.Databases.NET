namespace Robbiblubber.Data.Databases.SharepointTables;

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

using Robbiblubber.Data.SharepointTables;



/// <summary>This class implements the SQL interpreter for SharePoint lists.</summary>
/// <remarks><para>The interpreter always works in <see cref="SqlTransactionMode.AUTO_COMMIT"/>: SharePoint lists do not support
///          transactions (see <see cref="SharepointLanguage.SupportsTransactions"/>).</para>
///          <para>Notes of the driver, for example that a condition is evaluated on the client or that items have been changed by
///          someone else in the meantime, are returned as <see cref="SqlMessage"/> after the results of the statement.</para></remarks>
public class SharepointInterpreter: SqlInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	public SharepointInterpreter(IDbProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlInterpreter                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Notes of the driver (<see cref="SharepointConnection.InfoMessage"/>) are returned as <see cref="SqlMessage"/> with
	///          <see cref="SqlMessageSeverity.INFO"/> after the results.</remarks>
	protected override async IAsyncEnumerable<SqlResult> _ExecuteStatementAsync(SqlStatement statement, SqlExecutionOptions options,
																			   [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		SharepointConnection? connection = (Provider.Connection as SharepointConnection);
		ConcurrentQueue<string> messages = new();
		void collect(object? sender, SharepointInfoMessageEventArgs e) => messages.Enqueue(e.Message);

		if(connection is not null) { connection.InfoMessage += collect; }
		try
		{
			await foreach(SqlResult i in base._ExecuteStatementAsync(statement, options, cancellationToken).ConfigureAwait(false))
			{
				yield return i;
			}
		}
		finally
		{
			if(connection is not null) { connection.InfoMessage -= collect; }
		}

		while(messages.TryDequeue(out string? text)) { yield return new SqlMessage(statement, SqlMessageSeverity.INFO, text); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns the position the driver reports (<see cref="SharepointException.Position"/>).</remarks>
	protected override int? _GetErrorPosition(Exception exception, SqlStatement statement)
	{
		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			if((i is SharepointException e) && (e.Position is int n) && (n >= 0) && (n <= statement.Text.Length)) { return n; }
		}
		return null;
	}
}
