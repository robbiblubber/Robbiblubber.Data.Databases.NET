namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class describes a UNIQUE key of a <see cref="MySqlBaseTableDefinition"/>.</summary>
/// <remarks>The table editor shows the UNIQUE keys that consist of whole columns in ascending order; other unique indexes (with
///          prefix lengths, expressions, descending columns, comments, hash indexes or invisible ones) are changed with the index
///          editor.</remarks>
public sealed class MySqlBaseUniqueConstraint: MySqlBaseTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns, unquoted.</param>
	/// <param name="name">Name of the index, NULL to let the server choose one.</param>
	public MySqlBaseUniqueConstraint(IEnumerable<string> columns, string? name = null): base(name)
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
	// [override] MySqlBaseTableConstraint                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns, Func<string, string> quote)
	{
		return ("UNIQUE (" + _Join(columns(Columns), quote) + ")");
	}


	/// <inheritdoc/>
	/// <remarks>A UNIQUE key is an index, which is named after <c>UNIQUE KEY</c>.</remarks>
	internal override string _ToSql(Func<string, string> quote)
	{
		return ("UNIQUE KEY " + (string.IsNullOrWhiteSpace(Name) ? string.Empty : (quote(Name.Trim()) + " ")) + "(" + _Join(Columns, quote) + ")");
	}


	/// <inheritdoc/>
	public override MySqlBaseTableConstraint Clone()
	{
		MySqlBaseUniqueConstraint rval = (MySqlBaseUniqueConstraint) MemberwiseClone();
		rval.Columns = Columns.ToList();
		return rval;
	}
}
