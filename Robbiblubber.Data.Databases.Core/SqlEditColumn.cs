namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a column of a result that is edited (see <see cref="SqlEditTarget"/>).</summary>
public sealed class SqlEditColumn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="column">Column of the result.</param>
	/// <param name="table">Base table, NULL if none is known.</param>
	/// <param name="restriction">Restriction, <see cref="SqlEditRestriction.NONE"/> if the column can be edited.</param>
	/// <exception cref="ArgumentNullException">Thrown when the column is NULL.</exception>
	public SqlEditColumn(SqlColumn column, SqlEditTable? table, SqlEditRestriction restriction)
	{
		ArgumentNullException.ThrowIfNull(column);

		Column = column;
		Table = table;
		Restriction = ((table is null) && (restriction == SqlEditRestriction.NONE)) ? SqlEditRestriction.EXPRESSION : restriction;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the column of the result.</summary>
	public SqlColumn Column
	{
		get;
	}


	/// <summary>Gets the position of the column in the result.</summary>
	public int Ordinal
	{
		get { return Column.Ordinal; }
	}


	/// <summary>Gets the base table, NULL if none is known.</summary>
	public SqlEditTable? Table
	{
		get;
	}


	/// <summary>Gets the name of the base column, NULL if none is known.</summary>
	public string? BaseColumn
	{
		get { return Column.BaseColumn; }
	}


	/// <summary>Gets the restriction, <see cref="SqlEditRestriction.NONE"/> if the column can be edited.</summary>
	public SqlEditRestriction Restriction
	{
		get;
	}


	/// <summary>Gets if values of the column can be changed.</summary>
	public bool IsEditable
	{
		get { return (Restriction == SqlEditRestriction.NONE); }
	}


	/// <summary>Gets if the column is a key column of its base table.</summary>
	public bool IsKey
	{
		get { return ((Table is not null) && Table.KeyOrdinals.Contains(Ordinal)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Column.Name;
	}
}
