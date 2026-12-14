namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the arguments for events that concern a column of a result.</summary>
public sealed class SqlColumnEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="table">Result.</param>
	/// <param name="column">Column.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public SqlColumnEventArgs(SqlTable table, SqlColumn column)
	{
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(column);
		Table = table;
		Column = column;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the result.</summary>
	public SqlTable Table
	{
		get;
	}


	/// <summary>Gets the column.</summary>
	public SqlColumn Column
	{
		get;
	}
}
