namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class describes how a row command (<see cref="ISqlRowCommand"/>) has changed the rows of an edited result.</summary>
/// <remarks>The result view takes the values over without changes that would have to be applied: the command has written them to the
///          database already (<see cref="SqlTableChanges.RefreshRow"/>, <see cref="SqlTableChanges.AddExistingRow"/>).</remarks>
public sealed class SqlRowCommandResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="refresh">Determines if the current row gets new values.</param>
	/// <param name="add">Determines if a row is added.</param>
	/// <param name="values">Values, by the positions of the result.</param>
	private SqlRowCommandResult(bool refresh, bool add, IReadOnlyList<object?>? values)
	{
		RefreshesRow = refresh;
		AddsRow = add;
		Values = values;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the result of a command that has changed nothing.</summary>
	public static SqlRowCommandResult None
	{
		get;
	} = new(false, false, null);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the result of a command that has written the current row.</summary>
	/// <param name="values">Values of the row as they are in the database now, by the positions of the result; NULL if the row does
	///                      not exist anymore: it is removed from the result.</param>
	/// <returns>Returns the result.</returns>
	public static SqlRowCommandResult Refresh(IReadOnlyList<object?>? values)
	{
		return new(true, false, values);
	}


	/// <summary>Creates the result of a command that has inserted a row.</summary>
	/// <param name="values">Values of the row, by the positions of the result.</param>
	/// <returns>Returns the result.</returns>
	public static SqlRowCommandResult Add(IReadOnlyList<object?> values)
	{
		ArgumentNullException.ThrowIfNull(values);
		return new(false, true, values);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the current row gets the values (<see cref="Values"/>), or is removed if they are NULL.</summary>
	public bool RefreshesRow
	{
		get;
	}


	/// <summary>Gets if a row with the values (<see cref="Values"/>) is added.</summary>
	public bool AddsRow
	{
		get;
	}


	/// <summary>Gets the values of the row, by the positions of the result; NULL for none.</summary>
	public IReadOnlyList<object?>? Values
	{
		get;
	}
}
