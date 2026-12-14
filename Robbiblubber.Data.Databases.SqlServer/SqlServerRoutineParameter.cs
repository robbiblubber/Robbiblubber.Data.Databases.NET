namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class describes a parameter of a SQL Server procedure or function (<see cref="SqlServerRoutineDefinition"/>).</summary>
public sealed class SqlServerRoutineParameter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name with <c>@</c>, for example <c>@id</c>.</param>
	/// <param name="dataType">Data type as it is written in SQL, for example <c>nvarchar(50)</c>.</param>
	public SqlServerRoutineParameter(string name, string dataType)
	{
		Name = name;
		DataType = dataType;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name with <c>@</c>.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the data type as it is written in SQL; it may end with <c>VARYING</c> or <c>NULL</c>.</summary>
	public string DataType
	{
		get; set;
	}


	/// <summary>Gets or sets the default value as an expression, NULL for none.</summary>
	public string? Default
	{
		get; set;
	}


	/// <summary>Gets or sets if the parameter returns a value (<c>OUTPUT</c>); only for procedures.</summary>
	public bool Output
	{
		get; set;
	}


	/// <summary>Gets or sets if the parameter is read-only (<c>READONLY</c>), as table-valued parameters must be.</summary>
	public bool ReadOnly
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the parameter.</summary>
	/// <returns>Returns the copy.</returns>
	public SqlServerRoutineParameter Clone()
	{
		return (SqlServerRoutineParameter) MemberwiseClone();
	}


	/// <summary>Gets the parameter as it is written in SQL.</summary>
	/// <returns>Returns the text, for example <c>@id int = 0 OUTPUT</c>.</returns>
	public string GetText()
	{
		return (Name + " " + DataType.Trim() + (string.IsNullOrWhiteSpace(Default) ? string.Empty : (" = " + Default.Trim())) + (Output ? " OUTPUT" : string.Empty) +
				(ReadOnly ? " READONLY" : string.Empty));
	}
}
