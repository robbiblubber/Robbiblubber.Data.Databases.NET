namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class describes a UNIQUE constraint of a <see cref="SqlServerTableDefinition"/>.</summary>
public sealed class SqlServerUniqueConstraint: SqlServerTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns, unquoted.</param>
	/// <param name="name">Name, NULL to let SQL Server choose one.</param>
	public SqlServerUniqueConstraint(IEnumerable<string> columns, string? name = null): base(name)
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


	/// <summary>Gets or sets if the index of the constraint is clustered.</summary>
	public bool Clustered
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlServerTableConstraint                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	internal override string _GetBody(Func<string, string> columns)
	{
		return ("UNIQUE " + (Clustered ? "CLUSTERED" : "NONCLUSTERED") + " (" + _Join(Columns.Select(columns)) + ")");
	}


	/// <inheritdoc/>
	public override SqlServerTableConstraint Clone()
	{
		SqlServerUniqueConstraint rval = (SqlServerUniqueConstraint) MemberwiseClone();
		rval.Columns = Columns.ToList();
		return rval;
	}
}
