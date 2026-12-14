namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a reference to a bind variable in a statement, for example <c>:id</c>.</summary>
public sealed class SqlBindReference
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="prefix">Prefix, for example <c>:</c>.</param>
	/// <param name="name">Name of the variable, without the prefix.</param>
	/// <param name="start">Position of the prefix in the text.</param>
	/// <exception cref="ArgumentNullException">Thrown when the name is NULL.</exception>
	public SqlBindReference(char prefix, string name, int start)
	{
		ArgumentNullException.ThrowIfNull(name);

		Prefix = prefix;
		Name = name;
		Start = start;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the prefix, for example <c>:</c>.</summary>
	public char Prefix
	{
		get;
	}


	/// <summary>Gets the name of the variable, without the prefix.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the position of the prefix in the text.</summary>
	public int Start
	{
		get;
	}


	/// <summary>Gets the length of the reference, with the prefix.</summary>
	public int Length
	{
		get { return (Name.Length + 1); }
	}


	/// <summary>Gets the reference as it is written, for example <c>:id</c>; the name of the parameter of the command.</summary>
	public string Text
	{
		get { return (Prefix + Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Text;
	}
}
