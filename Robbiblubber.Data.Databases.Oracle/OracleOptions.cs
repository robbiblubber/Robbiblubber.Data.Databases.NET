namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class implements the options of the Oracle provider, which apply to all Oracle connections.</summary>
/// <remarks>rqoon shows them on the Oracle tab of its settings, in windows of Oracle connections.</remarks>
public sealed class OracleOptions: DbOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if queries and DML are executed when they are explained, so the plan shows what the execution
	///          actually did.</summary>
	/// <remarks><para>The statement is executed with <c>STATISTICS_LEVEL = ALL</c> in a savepoint or a transaction of its own,
	///          which is rolled back afterwards; the rows of queries are read and discarded. The plan is then read from
	///          <c>V$SQL_PLAN_STATISTICS_ALL</c> and shows, for each step, how often it was started, the actual rows, the
	///          actual time and the buffers; steps whose estimated rows differ much from the actual rows are marked
	///          (<see cref="SqlPlanNode.Warning"/>).</para>
	///          <para>Reading the plan needs access to <c>V$SESSION</c> and <c>V$SQL_PLAN_STATISTICS_ALL</c>, for example by
	///          <c>SELECT_CATALOG_ROLE</c>; without it, the estimated plan is shown with a notice. DDL, for example
	///          <c>CREATE TABLE … AS</c>, is never executed. Effects that a rollback does not undo stay, for example values
	///          taken from sequences or the work of autonomous transactions.</para></remarks>
	[DbSetting("oracle:option.explainanalyze", "Execute statements when explaining (actual plan)", Order = 100, Group = "oracle:group.explain", GroupText = "Explain",
			   Description = "Shows actual rows, times and buffers. Needs access to V$SQL_PLAN_STATISTICS_ALL. The statement is rolled back afterwards; values taken from sequences stay taken.")]
	public bool ExplainAnalyze
	{
		get; set;
	} = false;
}
