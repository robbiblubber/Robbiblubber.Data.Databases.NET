namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class implements the options of the PostgreSQL provider, which apply to all PostgreSQL connections.</summary>
/// <remarks>rqoon shows them on the PostgreSQL tab of its settings, in windows of PostgreSQL connections.</remarks>
public sealed class PostgreSqlOptions: DbOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the options of <c>EXPLAIN</c>.</summary>
	/// <returns>Returns the options separated by commas, without parentheses.</returns>
	internal string _GetExplainOptions()
	{
		return ("FORMAT JSON, VERBOSE" + (ExplainAnalyze ? ", ANALYZE" : string.Empty) + (ExplainBuffers ? ", BUFFERS" : string.Empty) +
				(ExplainSettings ? ", SETTINGS" : string.Empty));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if statements are executed when they are explained (<c>EXPLAIN ANALYZE</c>).</summary>
	/// <remarks>The plan then shows the actual times and rows. The statement is executed in a transaction or savepoint of its own,
	///          which is rolled back afterwards; effects that a rollback does not undo stay, for example values taken from
	///          sequences.</remarks>
	[DbSetting("postgresql:option.explainanalyze", "Execute statements when explaining (ANALYZE)", Order = 100, Group = "postgresql:group.explain", GroupText = "Explain",
			   Description = "Shows actual times and rows. The statement is rolled back afterwards; values taken from sequences stay taken.")]
	public bool ExplainAnalyze
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if plans show the use of buffers (<c>BUFFERS</c>).</summary>
	[DbSetting("postgresql:option.explainbuffers", "Show buffer usage (BUFFERS)", Order = 110, Group = "postgresql:group.explain", GroupText = "Explain",
			   Description = "Most useful together with ANALYZE.")]
	public bool ExplainBuffers
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if plans show the settings that differ from the defaults and affect planning (<c>SETTINGS</c>).</summary>
	[DbSetting("postgresql:option.explainsettings", "Show changed planner settings (SETTINGS)", Order = 120, Group = "postgresql:group.explain", GroupText = "Explain")]
	public bool ExplainSettings
	{
		get; set;
	} = false;
}
