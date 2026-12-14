namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class describes a CHECK constraint of a <see cref="SqlServerTableDefinition"/>.</summary>
public sealed class SqlServerCheckConstraint: SqlServerTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="expression">Condition, without the parentheses around it.</param>
	/// <param name="name">Name, NULL to let SQL Server choose one.</param>
	public SqlServerCheckConstraint(string expression, string? name = null): base(name)
	{
		Expression = expression;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the condition, without the parentheses around it.</summary>
	public string Expression
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlServerTableConstraint                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The condition is not changed; SQL Server changes it itself when a column is renamed.</remarks>
	internal override string _GetBody(Func<string, string> columns)
	{
		return ("CHECK (" + Expression.Trim() + ")");
	}


	/// <inheritdoc/>
	public override SqlServerTableConstraint Clone()
	{
		return (SqlServerCheckConstraint) MemberwiseClone();
	}
}
