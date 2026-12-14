namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a base table of a result that is edited (see <see cref="SqlEditTarget"/>).</summary>
public sealed class SqlEditTable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Catalog item of the table.</param>
	/// <param name="ordinals">Positions of the result columns that come from the table.</param>
	/// <param name="keyColumns">Names of the key columns of the table.</param>
	/// <param name="keyOrdinals">Positions of the result columns of the key columns, in the order of <paramref name="keyColumns"/>;
	///                           empty if the key is incomplete.</param>
	/// <param name="restriction">Restriction of the table: <see cref="SqlEditRestriction.NONE"/>,
	///                           <see cref="SqlEditRestriction.READ_ONLY"/> or <see cref="SqlEditRestriction.NO_KEY"/>.</param>
	/// <param name="limitClause">Clause that limits statements to one row (<see cref="LimitClause"/>), NULL if the key
	///                           identifies the rows.</param>
	/// <param name="insertedKeyExpression">Expression that gives the key of an inserted row (<see cref="InsertedKeyExpression"/>),
	///                                     NULL for none.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public SqlEditTable(ITableItem item, IReadOnlyList<int> ordinals, IReadOnlyList<string> keyColumns, IReadOnlyList<int> keyOrdinals,
						SqlEditRestriction restriction, string? limitClause = null, string? insertedKeyExpression = null)
	{
		ArgumentNullException.ThrowIfNull(item);
		ArgumentNullException.ThrowIfNull(ordinals);
		ArgumentNullException.ThrowIfNull(keyColumns);
		ArgumentNullException.ThrowIfNull(keyOrdinals);

		Item = item;
		Ordinals = ordinals;
		KeyColumns = keyColumns;
		KeyOrdinals = keyOrdinals;
		LimitClause = (string.IsNullOrWhiteSpace(limitClause) ? null : limitClause.Trim());
		InsertedKeyExpression = ((string.IsNullOrWhiteSpace(insertedKeyExpression) || (keyColumns.Count != 1)) ? null : insertedKeyExpression.Trim());
		Restriction = (((restriction == SqlEditRestriction.NONE) && ((keyColumns.Count == 0) || (keyOrdinals.Count != keyColumns.Count))) ?
					   SqlEditRestriction.NO_KEY : restriction);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog item of the table.</summary>
	public ITableItem Item
	{
		get;
	}


	/// <summary>Gets the qualified and quoted name of the table, as used in statements.</summary>
	public string Name
	{
		get { return Item.QualifiedName; }
	}


	/// <summary>Gets the positions of the result columns that come from the table.</summary>
	public IReadOnlyList<int> Ordinals
	{
		get;
	}


	/// <summary>Gets the names of the key columns of the table.</summary>
	public IReadOnlyList<string> KeyColumns
	{
		get;
	}


	/// <summary>Gets the positions of the result columns of the key columns, in the order of <see cref="KeyColumns"/>.</summary>
	public IReadOnlyList<int> KeyOrdinals
	{
		get;
	}


	/// <summary>Gets the restriction of the table: <see cref="SqlEditRestriction.NONE"/> if rows can be identified and
	///          written.</summary>
	public SqlEditRestriction Restriction
	{
		get;
	}


	/// <summary>Gets the clause that limits <c>UPDATE</c>, <c>DELETE</c> and the queries of a row to one row, for example
	///          <c>LIMIT 1</c>; NULL if the key identifies the rows.</summary>
	/// <remarks>A table with a limit clause has no key of its own: its key columns are the columns that can be compared
	///          (<see cref="SqlInterpreter._GetRowLimitClause"/>), and of rows that are equal in them, one is changed.</remarks>
	public string? LimitClause
	{
		get;
	}


	/// <summary>Gets the expression that gives the value of the key column of the row the session has inserted last, for example
	///          <c>LAST_INSERT_ID()</c>; NULL if there is none.</summary>
	/// <remarks>Only tables with one key column have it (see <see cref="SqlInterpreter._GetInsertedKeyExpressionAsync"/>). A row that is
	///          inserted without a value for the key is read again by it right after the <c>INSERT</c>, so the values the server
	///          sets, like the key and defaults, are shown.</remarks>
	public string? InsertedKeyExpression
	{
		get;
	}


	/// <summary>Gets if rows of the table can be identified and written.</summary>
	public bool IsEditable
	{
		get { return (Restriction == SqlEditRestriction.NONE); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Name;
	}
}
