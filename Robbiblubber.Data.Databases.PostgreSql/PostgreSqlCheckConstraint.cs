namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class describes a CHECK constraint of a <see cref="PostgreSqlTableDefinition"/>.</summary>
public sealed class PostgreSqlCheckConstraint: PostgreSqlTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="expression">Condition.</param>
	/// <param name="name">Name, NULL to let PostgreSQL choose one.</param>
	public PostgreSqlCheckConstraint(string expression, string? name = null): base(name)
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
	// [override] PostgreSqlTableConstraint                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns)
	{
		return ("CHECK (" + Expression.Trim() + ")");
	}


	/// <inheritdoc/>
	public override PostgreSqlTableConstraint Clone()
	{
		return (PostgreSqlCheckConstraint) MemberwiseClone();
	}
}
