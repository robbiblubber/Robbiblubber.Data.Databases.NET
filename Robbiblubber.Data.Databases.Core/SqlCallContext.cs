namespace Robbiblubber.Data.Databases;



/// <summary>This class describes the call at a position of an SQL script; it is created by <see cref="SqlCallAnalyzer"/>.</summary>
/// <remarks>For a function, <see cref="Name"/> and <see cref="Qualifier"/> are the function name as written. For a row of
///          <c>INSERT … VALUES</c>, they are the table name, and <see cref="Columns"/> holds the column list of the statement.</remarks>
public sealed class SqlCallContext
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="kind">Kind of the call.</param>
	/// <param name="name">Name without quotes.</param>
	/// <param name="qualifier">Qualifier parts without quotes.</param>
	/// <param name="nameStart">Position of the name.</param>
	/// <param name="openIndex">Position of the opening parenthesis.</param>
	/// <param name="argumentIndex">Index of the argument at the position.</param>
	/// <param name="argumentStart">Position where the argument at the position starts.</param>
	internal SqlCallContext(SqlCallKind kind, string name, IReadOnlyList<string> qualifier, int nameStart, int openIndex, int argumentIndex, int argumentStart)
	{
		Kind = kind;
		Name = name;
		Qualifier = qualifier;
		NameStart = nameStart;
		OpenIndex = openIndex;
		ArgumentIndex = argumentIndex;
		ArgumentStart = argumentStart;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of the call.</summary>
	public SqlCallKind Kind
	{
		get;
	}


	/// <summary>Gets the name of the function, or of the table for <see cref="SqlCallKind.VALUES"/>, without quotes.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the parts of the qualifier of the name without quotes, for example the schema; empty if there is none.</summary>
	public IReadOnlyList<string> Qualifier
	{
		get;
	}


	/// <summary>Gets the position of the name; for <see cref="SqlCallKind.VALUES"/> the position of the opening parenthesis.</summary>
	public int NameStart
	{
		get;
	}


	/// <summary>Gets the position of the opening parenthesis.</summary>
	public int OpenIndex
	{
		get;
	}


	/// <summary>Gets the index of the argument at the position, starting with 0.</summary>
	public int ArgumentIndex
	{
		get;
	}


	/// <summary>Gets the position where the argument at the position starts: after the opening parenthesis or the last separator.</summary>
	public int ArgumentStart
	{
		get;
	}


	/// <summary>Gets the columns of the column list of an INSERT statement without quotes, NULL if the statement has no column
	///          list or the call is no <see cref="SqlCallKind.VALUES"/> row.</summary>
	public IReadOnlyList<string>? Columns
	{
		get; internal set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns a string representation of this instance.</summary>
	/// <returns>Returns a string representation of this instance.</returns>
	public override string ToString()
	{
		return Kind.ToString() + " " + string.Concat(Qualifier.Select(m => m + ".")) + Name + "(#" + ArgumentIndex.ToString() + ")" +
			   ((Columns is null) ? string.Empty : (" [" + string.Join(", ", Columns) + "]"));
	}
}
