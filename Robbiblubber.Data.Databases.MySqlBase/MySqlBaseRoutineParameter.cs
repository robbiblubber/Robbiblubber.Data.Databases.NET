namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class describes a parameter of a <see cref="MySqlBaseRoutineDefinition"/>.</summary>
public sealed class MySqlBaseRoutineParameter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The parameter passes a value to the procedure.</summary>
	public const string IN = "IN";

	/// <summary>The procedure passes a value back in the parameter.</summary>
	public const string OUT = "OUT";

	/// <summary>The parameter passes a value to the procedure, which can change it.</summary>
	public const string INOUT = "INOUT";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="type">Data type as it is written in SQL, for example <c>VARCHAR(20) CHARSET utf8mb4</c>.</param>
	/// <param name="mode">Mode of a parameter of a procedure: <see cref="IN"/>, <see cref="OUT"/> or <see cref="INOUT"/>; NULL for
	///                    parameters of functions.</param>
	public MySqlBaseRoutineParameter(string name, string type, string? mode = null)
	{
		Name = name;
		Type = type;
		Mode = mode;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the parameter as it is written in CREATE FUNCTION and CREATE PROCEDURE.</summary>
	/// <param name="quote">Function that quotes names.</param>
	/// <param name="procedure">Determines if the parameter belongs to a procedure, which writes the mode.</param>
	/// <returns>Returns the SQL.</returns>
	internal string _ToSql(Func<string, string> quote, bool procedure)
	{
		return ((procedure ? ((Mode ?? IN).Trim().ToUpperInvariant() + " ") : string.Empty) + quote(Name.Trim()) + " " + Type.Trim());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the mode of a parameter of a procedure: <see cref="IN"/>, <see cref="OUT"/> or <see cref="INOUT"/>;
	///          NULL for parameters of functions.</summary>
	public string? Mode
	{
		get; set;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the data type as it is written in SQL.</summary>
	public string Type
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the parameter.</summary>
	/// <returns>Returns the copy.</returns>
	public MySqlBaseRoutineParameter Clone()
	{
		return (MySqlBaseRoutineParameter) MemberwiseClone();
	}
}
