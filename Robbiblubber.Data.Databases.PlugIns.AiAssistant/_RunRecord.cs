namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This class keeps what Joey needs of a run: the errors of its statements and the execution plans.</summary>
/// <remarks>A record does not keep the run itself, so that results and their rows are not held in memory.</remarks>
internal sealed class _RunRecord
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of errors kept.</summary>
	internal const int _MAX_ERRORS = 5;

	/// <summary>Maximum number of plans kept.</summary>
	internal const int _MAX_PLANS = 5;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="errors">Errors.</param>
	/// <param name="plans">Execution plans.</param>
	internal _RunRecord(IReadOnlyList<_Error> errors, IReadOnlyList<_Plan> plans)
	{
		_Errors = errors;
		_Plans = plans;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the errors, at most <see cref="_MAX_ERRORS"/>.</summary>
	internal IReadOnlyList<_Error> _Errors
	{
		get;
	}


	/// <summary>Gets the execution plans, at most <see cref="_MAX_PLANS"/>.</summary>
	internal IReadOnlyList<_Plan> _Plans
	{
		get;
	}


	/// <summary>Gets if the run has had errors.</summary>
	internal bool _HasErrors
	{
		get { return (_Errors.Count > 0); }
	}


	/// <summary>Gets if the run has returned execution plans.</summary>
	internal bool _HasPlans
	{
		get { return (_Plans.Count > 0); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the record of a run.</summary>
	/// <param name="e">Event arguments of the run.</param>
	/// <returns>Returns the record.</returns>
	internal static _RunRecord _Create(PlugInRunEventArgs e)
	{
		List<_Error> errors = _GetErrors(e.Run.Results);
		if((e.Failure is not null) && (errors.Count < _MAX_ERRORS)) { errors.Add(new _Error(null, e.Failure.Message, null)); }

		return new _RunRecord(errors, (e.IsExplain ? _GetPlans(e.Run.Results) : []));
	}


	/// <summary>Gets the errors of results.</summary>
	/// <param name="results">Results.</param>
	/// <returns>Returns the errors, at most <see cref="_MAX_ERRORS"/>.</returns>
	internal static List<_Error> _GetErrors(IEnumerable<SqlResult> results)
	{
		return results.OfType<SqlError>().Take(_MAX_ERRORS).Select(m => new _Error(m.Statement?.Text, m.Message, m.Position)).ToList();
	}


	/// <summary>Gets the execution plans of results.</summary>
	/// <param name="results">Results.</param>
	/// <returns>Returns the plans, at most <see cref="_MAX_PLANS"/>.</returns>
	internal static List<_Plan> _GetPlans(IEnumerable<SqlResult> results)
	{
		return results.OfType<SqlPlan>().Where(m => m.Nodes.Count > 0).Take(_MAX_PLANS).Select(m => new _Plan((m.Statement?.Text ?? string.Empty), m.ToText().Replace("\r\n", "\n"))).ToList();
	}


	/// <summary>Finds a statement of a run in the text of the editor, so that "Replace Statement" can replace it.</summary>
	/// <param name="text">Text of the editor.</param>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the position and the text of the statement, NULL if the text does not contain it exactly once.</returns>
	internal static (int Start, int Length, string Text)? _FindStatement(string text, string statement)
	{
		statement = statement.Trim();
		if(statement.Length == 0) { return null; }

		int start = text.IndexOf(statement, StringComparison.Ordinal);
		if((start < 0) || (text.IndexOf(statement, (start + 1), StringComparison.Ordinal) >= 0)) { return null; }
		return (start, statement.Length, statement);
	}


	/// <summary>Gets the line and the column of a position in a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position, from 0.</param>
	/// <returns>Returns the line and the column, both from 1.</returns>
	internal static (int Line, int Column) _GetLineColumn(string text, int position)
	{
		position = Math.Clamp(position, 0, text.Length);
		int line = 1;
		int start = 0;
		for(int i = 0; i < position; i++)
		{
			if(text[i] == '\n')
			{
				line++;
				start = (i + 1);
			}
		}
		return (line, (position - start + 1));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Error                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class represents an error of a run.</summary>
	/// <param name="_Statement">Text of the statement, NULL if the error does not belong to a statement.</param>
	/// <param name="_Message">Error message.</param>
	/// <param name="_Position">Position of the error in the statement, NULL if unknown.</param>
	internal sealed record _Error(string? _Statement, string _Message, int? _Position);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Plan                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class represents the execution plan of a statement.</summary>
	/// <param name="_Statement">Text of the statement.</param>
	/// <param name="_Text">Plan as indented lines (<see cref="SqlPlan.ToText"/>).</param>
	internal sealed record _Plan(string _Statement, string _Text);
}
