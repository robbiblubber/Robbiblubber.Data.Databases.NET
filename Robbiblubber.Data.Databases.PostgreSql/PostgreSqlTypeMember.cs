namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class holds an attribute of a composite type, a value of an enum or a check constraint of a domain for the type
///          editor.</summary>
public sealed class PostgreSqlTypeMember
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name of the attribute, label of the value or name of the constraint, unquoted.</param>
	/// <param name="value">Data type of the attribute or expression of the check constraint; empty for values of an enum.</param>
	/// <param name="original">Name on the server, NULL for a new member.</param>
	public PostgreSqlTypeMember(string name, string value = "", string? original = null)
	{
		Name = name;
		Value = value;
		Original = original;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name of the attribute, the label of the value or the name of the constraint, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the data type of the attribute or the expression of the check constraint (without <c>CHECK</c> and
	///          the outer parentheses); empty for values of an enum.</summary>
	public string Value
	{
		get; set;
	}


	/// <summary>Gets or sets the name on the server, NULL for a new member.</summary>
	public string? Original
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the member.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlTypeMember Clone()
	{
		return new(Name, Value, Original);
	}
}
