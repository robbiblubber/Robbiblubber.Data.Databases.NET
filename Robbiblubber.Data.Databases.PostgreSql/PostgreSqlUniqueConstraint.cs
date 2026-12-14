namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class describes a UNIQUE constraint of a <see cref="PostgreSqlTableDefinition"/>.</summary>
public sealed class PostgreSqlUniqueConstraint: PostgreSqlTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns, unquoted.</param>
	/// <param name="name">Name, NULL to let PostgreSQL choose one.</param>
	public PostgreSqlUniqueConstraint(IEnumerable<string> columns, string? name = null): base(name)
	{
		Columns = columns.ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns, unquoted.</summary>
	public List<string> Columns
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] PostgreSqlTableConstraint                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns)
	{
		return ("UNIQUE (" + _Join(columns(Columns)) + ")");
	}


	/// <inheritdoc/>
	public override PostgreSqlTableConstraint Clone()
	{
		PostgreSqlUniqueConstraint rval = (PostgreSqlUniqueConstraint) MemberwiseClone();
		rval.Columns = Columns.ToList();
		return rval;
	}
}
