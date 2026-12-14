namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class implements the options of the SQL Server provider, which apply to all SQL Server connections.</summary>
/// <remarks>rqoon shows them on the SQL Server tab of its settings, in windows of SQL Server connections.</remarks>
public sealed class SqlServerOptions: DbOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if queries and DML are executed when they are explained, so the plan shows what the execution
	///          actually did.</summary>
	/// <remarks><para>The statement is executed with <c>SET STATISTICS XML ON</c> in a savepoint or a transaction of its own,
	///          which is rolled back afterwards; the rows of queries are read and discarded. The plan shows, for each operator,
	///          the executions, the actual rows, the elapsed and CPU time and the reads; operators whose estimated rows differ much
	///          from the actual rows are marked (<see cref="SqlPlanNode.Warning"/>).</para>
	///          <para>Other statements, for example DDL or procedure calls, are not executed; they show their estimated plan.
	///          Effects that a rollback does not undo stay, for example values taken from sequences and identities.</para></remarks>
	[DbSetting("sqlserver:option.explainanalyze", "Execute statements when explaining (actual plan)", Order = 100, Group = "sqlserver:group.explain", GroupText = "Explain",
			   Description = "Shows actual rows, times and reads. The statement is rolled back afterwards; values taken from sequences and identities stay taken.")]
	public bool ExplainAnalyze
	{
		get; set;
	} = false;
}
