namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class describes a column of an H2 index.</summary>
public sealed class H2IndexColumn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Column name, unquoted.</param>
	/// <param name="descending">Determines if the column is sorted descending.</param>
	public H2IndexColumn(string name, bool descending = false)
	{
		Name = name;
		IsDescending = descending;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the column name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets if the column is sorted descending.</summary>
	public bool IsDescending
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the column.</summary>
	/// <returns>Returns the copy.</returns>
	public H2IndexColumn Clone()
	{
		return (H2IndexColumn) MemberwiseClone();
	}


	/// <summary>Gets the column as SQL.</summary>
	/// <returns>Returns the SQL, for example <c>NAME DESC</c>.</returns>
	public string ToSql()
	{
		return (_H2Sql._Quote(Name.Trim()) + (IsDescending ? " DESC" : string.Empty));
	}
}
