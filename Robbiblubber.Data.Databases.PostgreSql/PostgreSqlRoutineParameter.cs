namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class holds a parameter of a PostgreSQL function or procedure (<see cref="PostgreSqlRoutineDefinition"/>).</summary>
public sealed class PostgreSqlRoutineParameter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Input parameter.</summary>
	public const string IN = "IN";

	/// <summary>Output parameter.</summary>
	public const string OUT = "OUT";

	/// <summary>Input and output parameter.</summary>
	public const string INOUT = "INOUT";

	/// <summary>Variadic input parameter: an array of the arguments that remain.</summary>
	public const string VARIADIC = "VARIADIC";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name, empty for an unnamed parameter.</param>
	/// <param name="type">Data type, for example <c>integer</c>.</param>
	/// <param name="mode">Mode: <see cref="IN"/>, <see cref="OUT"/>, <see cref="INOUT"/> or <see cref="VARIADIC"/>.</param>
	/// <param name="defaultValue">Default value as an SQL expression, NULL for none.</param>
	public PostgreSqlRoutineParameter(string name, string type, string mode = IN, string? defaultValue = null)
	{
		Name = name;
		Type = type;
		Mode = mode;
		Default = defaultValue;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name, empty for an unnamed parameter.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the data type.</summary>
	public string Type
	{
		get; set;
	}


	/// <summary>Gets or sets the mode: <see cref="IN"/>, <see cref="OUT"/>, <see cref="INOUT"/> or <see cref="VARIADIC"/>.</summary>
	public string Mode
	{
		get; set;
	}


	/// <summary>Gets or sets the default value as an SQL expression, NULL for none.</summary>
	public string? Default
	{
		get; set;
	}


	/// <summary>Gets if the parameter is an input parameter: <see cref="IN"/>, <see cref="INOUT"/> or <see cref="VARIADIC"/>.</summary>
	public bool IsInput
	{
		get { return (Mode != OUT); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the parameter.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlRoutineParameter Clone()
	{
		return (PostgreSqlRoutineParameter) MemberwiseClone();
	}


	/// <summary>Gets the parameter as it is written in CREATE FUNCTION.</summary>
	/// <returns>Returns the text: mode (except for IN), name, type and default.</returns>
	public string GetSql()
	{
		string rval = ((Mode == IN) ? string.Empty : (Mode + " "));
		if(Name.Trim().Length > 0) { rval += PostgreSqlCatalog._Quote(Name.Trim()) + " "; }
		rval += Type.Trim();
		if(!string.IsNullOrWhiteSpace(Default)) { rval += " DEFAULT " + Default.Trim(); }
		return rval;
	}
}
