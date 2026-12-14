namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a parameter of a function signature.</summary>
public sealed class SqlFunctionParameter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name.</param>
	/// <param name="isVariadic">Determines if the parameter can be repeated.</param>
	/// <exception cref="ArgumentException">Thrown when the name is NULL or empty.</exception>
	public SqlFunctionParameter(string name, bool isVariadic = false)
	{
		ArgumentException.ThrowIfNullOrEmpty(name);

		Name = name;
		IsVariadic = isVariadic;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the parameter, for example <c>string</c> or <c>*</c>.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets if the parameter can be repeated; only the last parameter of a signature can be variadic.</summary>
	public bool IsVariadic
	{
		get;
	}


	/// <summary>Gets the label of the parameter: the name, followed by <c>...</c> if it is variadic.</summary>
	public string Label
	{
		get { return (IsVariadic ? (Name + "...") : Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns a string representation of this instance.</summary>
	/// <returns>Returns the label.</returns>
	public override string ToString()
	{
		return Label;
	}
}
