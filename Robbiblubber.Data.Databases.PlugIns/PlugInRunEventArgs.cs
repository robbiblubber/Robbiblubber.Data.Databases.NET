namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>This class provides the data of the <see cref="IPlugInWindow.RunCompleted"/> event.</summary>
public sealed class PlugInRunEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="run">Run.</param>
	/// <param name="explain">Determines if the statements have been explained instead of executed.</param>
	/// <param name="failure">Exception that has stopped the run, NULL if it has ended normally.</param>
	public PlugInRunEventArgs(SqlRun run, bool explain, Exception? failure = null): base()
	{
		ArgumentNullException.ThrowIfNull(run);
		Run = run;
		IsExplain = explain;
		Failure = failure;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the run; <see cref="SqlRun.Results"/> contains the results, <see cref="SqlError"/> results describe the
	///          errors.</summary>
	public SqlRun Run
	{
		get;
	}


	/// <summary>Gets if the statements have been explained instead of executed; the plans are <see cref="SqlPlan"/> results.</summary>
	public bool IsExplain
	{
		get;
	}


	/// <summary>Gets the exception that has stopped the run, for example a lost connection; NULL if the run has ended normally.
	///          Errors of statements are results of the run.</summary>
	public Exception? Failure
	{
		get;
	}


	/// <summary>Gets if the run has had errors.</summary>
	public bool HasErrors
	{
		get { return ((Failure is not null) || (Run.ErrorCount > 0)); }
	}
}
