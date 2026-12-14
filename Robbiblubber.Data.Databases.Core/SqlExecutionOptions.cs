namespace Robbiblubber.Data.Databases;



/// <summary>This class provides options for the execution of a script.</summary>
public sealed class SqlExecutionOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the default options.</summary>
	public static SqlExecutionOptions Default
	{
		get { return new(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if the execution stops at the first error.</summary>
	/// <remarks>The default is TRUE.</remarks>
	public bool StopOnError
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the maximum number of rows read per result set, NULL for all rows.</summary>
	/// <remarks>Further rows are discarded and <see cref="SqlResultSet.HasMoreRows"/> is set. To get more rows, the statement is
	///          executed again with a higher limit.</remarks>
	public int? MaxRows
	{
		get; set;
	} = null;


	/// <summary>Gets or sets if the statements are explained instead of executed: each statement returns its execution plan
	///          (<see cref="SqlPlan"/>).</summary>
	/// <remarks><para>The default is FALSE. Bind variables are bound as for the execution. Client commands and transaction control
	///          are not explained; they return a message. No transaction is begun, and the statements are neither recorded nor
	///          reported by <see cref="ISqlInterpreter.Executed"/>.</para>
	///          <para>Interpreters that cannot explain statements (<see cref="ISqlInterpreter.CanExplain"/>) return an error for
	///          each statement.</para></remarks>
	public bool Explain
	{
		get; set;
	} = false;
}
