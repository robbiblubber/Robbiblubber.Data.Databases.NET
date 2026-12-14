namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class describes a UNIQUE constraint of an H2 table.</summary>
public sealed class H2UniqueConstraint: H2TableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns, unquoted.</param>
	/// <param name="name">Name, NULL to let H2 choose one.</param>
	public H2UniqueConstraint(IEnumerable<string> columns, string? name = null): base(name)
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
	// [override] H2TableConstraint                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns)
	{
		return ("UNIQUE (" + _Join(columns(Columns)) + ")");
	}


	/// <inheritdoc/>
	public override H2TableConstraint Clone()
	{
		H2UniqueConstraint rval = (H2UniqueConstraint) MemberwiseClone();
		rval.Columns = Columns.ToList();
		return rval;
	}
}
