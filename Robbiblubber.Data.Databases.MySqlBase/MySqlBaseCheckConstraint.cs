namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class describes a CHECK constraint of a <see cref="MySqlBaseTableDefinition"/>.</summary>
public sealed class MySqlBaseCheckConstraint: MySqlBaseTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="expression">Condition.</param>
	/// <param name="name">Name, NULL to let the server choose one.</param>
	public MySqlBaseCheckConstraint(string expression, string? name = null): base(name)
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


	/// <summary>Gets or sets if the server checks the condition; MySQL can keep a constraint without checking it
	///          (<c>NOT ENFORCED</c>).</summary>
	public bool IsEnforced
	{
		get; set;
	} = true;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseTableConstraint                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns, Func<string, string> quote)
	{
		return ("CHECK (" + Expression.Trim() + ")" + (IsEnforced ? string.Empty : " NOT ENFORCED"));
	}


	/// <inheritdoc/>
	public override MySqlBaseTableConstraint Clone()
	{
		return (MySqlBaseCheckConstraint) MemberwiseClone();
	}
}
