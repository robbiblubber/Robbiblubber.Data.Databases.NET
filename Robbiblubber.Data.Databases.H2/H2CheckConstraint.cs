namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class describes a CHECK constraint of an H2 table.</summary>
public sealed class H2CheckConstraint: H2TableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="expression">Condition, without parentheses.</param>
	/// <param name="name">Name, NULL to let H2 choose one.</param>
	public H2CheckConstraint(string expression, string? name = null): base(name)
	{
		Expression = expression;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the condition.</summary>
	public string Expression
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] H2TableConstraint                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns)
	{
		return ("CHECK (" + Expression.Trim() + ")");
	}


	/// <inheritdoc/>
	public override H2TableConstraint Clone()
	{
		return (H2CheckConstraint) MemberwiseClone();
	}
}
