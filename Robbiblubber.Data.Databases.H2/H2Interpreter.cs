namespace Robbiblubber.Data.Databases.H2;

using System.Data.Common;
using System.Runtime.CompilerServices;

using Robbiblubber.Data.Databases.Remote;



/// <summary>This class implements the SQL interpreter for H2.</summary>
/// <remarks><para>Statements are explained with <c>EXPLAIN</c>: H2 returns the optimized statement with the chosen indexes as
///          comments; the lines become the nodes of the plan, indented lines the children of the line above.</para>
///          <para>Tables without key are edited by the values of their rows, limited to one row with
///          <c>FETCH FIRST 1 ROWS ONLY</c>.</para></remarks>
public class H2Interpreter: RemoteInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	/// <exception cref="ArgumentNullException">Thrown when the provider is NULL.</exception>
	public H2Interpreter(IDbProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Builds the nodes of a plan from the text H2 returns for <c>EXPLAIN</c>.</summary>
	/// <param name="plan">Plan text.</param>
	/// <returns>Returns the nodes: every line that is not empty, lines with more indentation as children of the line above.</returns>
	internal static List<SqlPlanNode> _BuildPlan(string plan)
	{
		List<(int Indent, string Text)> lines = plan.Replace("\r\n", "\n").Split('\n')
													.Where(m => m.Trim().Length > 0)
													.Select(m => ((m.Length - m.TrimStart().Length), m.Trim()))
													.ToList();
		int n = 0;

		List<SqlPlanNode> build(int indent)
		{
			List<SqlPlanNode> rval = [];
			while((n < lines.Count) && (lines[n].Indent >= indent))
			{
				(int i, string text) = lines[n++];
				List<SqlPlanNode> children = (((n < lines.Count) && (lines[n].Indent > i)) ? build(lines[n].Indent) : []);
				rval.Add(new SqlPlanNode(text, children));
			}
			return rval;
		}

		List<SqlPlanNode> result = [];
		while(n < lines.Count) { result.AddRange(build(lines[n].Indent)); }
		return result;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlInterpreter                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>After a statement that may have changed the current schema, the provider reads it again
	///          (<see cref="H2Provider.CurrentSchema"/>).</remarks>
	protected override async IAsyncEnumerable<SqlResult> _ExecuteStatementAsync(SqlStatement statement, SqlExecutionOptions options,
																				[EnumeratorCancellation] CancellationToken cancellationToken)
	{
		await foreach(SqlResult i in base._ExecuteStatementAsync(statement, options, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			yield return i;
		}
		if(Provider is H2Provider provider) { await provider._TrackSchemaAsync(Provider.Connection, statement.Text, cancellationToken).ConfigureAwait(false); }
	}


	/// <inheritdoc/>
	public override bool CanExplain
	{
		get { return true; }
	}


	/// <inheritdoc/>
	/// <remarks>Executes <c>EXPLAIN</c> with the statement.</remarks>
	protected override async IAsyncEnumerable<SqlResult> _ExplainStatementAsync(SqlStatement statement, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		await using DbCommand cmd = _CreateCommand(statement);
		cmd.CommandText = ("EXPLAIN " + statement.Text);
		_BindVariables(cmd);

		using CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { _CancelCommand(cmd); } catch(Exception) {}
		});

		string plan = await Task.Run(async () =>
		{
			List<string> rval = [];
			await using DbDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
			while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
			{
				if(!reader.IsDBNull(0)) { rval.Add(Convert.ToString(reader.GetValue(0)) ?? string.Empty); }
			}
			return string.Join("\n", rval);
		}, cancellationToken).ConfigureAwait(false);

		yield return new SqlPlan(statement, _BuildPlan(plan));
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>FETCH FIRST 1 ROWS ONLY</c>, which H2 accepts in queries, <c>UPDATE</c> and <c>DELETE</c>.</remarks>
	protected override string? _GetRowLimitClause(ITableItem table)
	{
		return "FETCH FIRST 1 ROWS ONLY";
	}
}
