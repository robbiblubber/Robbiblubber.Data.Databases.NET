namespace Robbiblubber.Data.Databases;



/// <summary>This class represents a result set whose rows have been read into memory.</summary>
/// <remarks>Created by <see cref="SqlRun"/> from a <see cref="SqlResultSet"/>, so views can show it later and more than once.
///          The rows change only when edited rows are applied (<see cref="ISqlInterpreter.ApplyChangesAsync"/>); <see cref="Changed"/>
///          occurs then.</remarks>
public sealed class SqlTable: SqlResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Rows.</summary>
	private IReadOnlyList<object?[]> _Rows;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="rows">Rows.</param>
	/// <param name="hasMoreRows">Determines if rows have been discarded because of <see cref="SqlExecutionOptions.MaxRows"/>.</param>
	public SqlTable(SqlStatement statement, IReadOnlyList<SqlColumn> columns, IReadOnlyList<object?[]> rows, bool hasMoreRows): base(statement)
	{
		Columns = columns;
		_Rows = rows;
		HasMoreRows = hasMoreRows;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Replaces the rows after changes have been applied.</summary>
	/// <param name="rows">Rows.</param>
	internal void _SetRows(IReadOnlyList<object?[]> rows)
	{
		_Rows = rows;
		Changed?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the rows have changed because edited rows have been applied.</summary>
	public event EventHandler? Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns.</summary>
	public IReadOnlyList<SqlColumn> Columns
	{
		get;
	}


	/// <summary>Gets the rows.</summary>
	public IReadOnlyList<object?[]> Rows
	{
		get { return _Rows; }
	}


	/// <summary>Gets if rows have been discarded because of <see cref="SqlExecutionOptions.MaxRows"/>.</summary>
	public bool HasMoreRows
	{
		get;
	}
}
