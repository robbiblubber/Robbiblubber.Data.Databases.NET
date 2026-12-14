namespace Robbiblubber.Data.Databases;

using Robbiblubber.Localization;



/// <summary>This class describes if and how a result can be edited: where its columns are written to and how rows are
///          identified.</summary>
/// <remarks><para>A column can be edited if it comes from a base table that is found in the catalog, can be updated and has all
///          its key columns in the result. Results of statements that read from views cannot be edited. Rows can be inserted and
///          deleted if all base columns come from one table that can be edited.</para>
///          <para>Targets are created by <see cref="ISqlInterpreter.GetEditTargetAsync"/>; changes are collected with
///          <see cref="SqlTableChanges"/>.</para></remarks>
public sealed class SqlEditTarget
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="table">Result.</param>
	/// <param name="columns">Columns, one for each column of the result.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when the columns do not match the result.</exception>
	public SqlEditTarget(SqlTable table, IReadOnlyList<SqlEditColumn> columns)
	{
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(columns);
		if(columns.Count != table.Columns.Count) { throw new ArgumentException("The columns do not match the result.", nameof(columns)); }

		Table = table;
		Columns = columns;
		Tables = columns.Select(m => m.Table).OfType<SqlEditTable>().Distinct().ToList();

		bool single = ((Tables.Count == 1) && Tables[0].IsEditable && columns.All(m => (m.Table is not null) || (m.Restriction == SqlEditRestriction.EXPRESSION)) &&
					   (!columns.Any(m => m.Restriction is SqlEditRestriction.UNKNOWN_TABLE or SqlEditRestriction.VIEW)));
		InsertTable = (single ? Tables[0] : null);

		if(columns.Any(m => m.IsEditable) || single) { Restriction = SqlEditRestriction.NONE; }
		else
		{
			SqlEditRestriction[] order = [SqlEditRestriction.VIEW, SqlEditRestriction.NO_KEY, SqlEditRestriction.READ_ONLY, SqlEditRestriction.UNKNOWN_TABLE,
										  SqlEditRestriction.SYSTEM_COLUMN, SqlEditRestriction.GENERATED, SqlEditRestriction.DUPLICATE,
										  SqlEditRestriction.EXPRESSION];
			Restriction = order.FirstOrDefault(m => columns.Any(n => n.Restriction == m), SqlEditRestriction.EXPRESSION);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the result.</summary>
	public SqlTable Table
	{
		get;
	}


	/// <summary>Gets the columns, one for each column of the result.</summary>
	public IReadOnlyList<SqlEditColumn> Columns
	{
		get;
	}


	/// <summary>Gets the base tables of the result that have been found in the catalog.</summary>
	public IReadOnlyList<SqlEditTable> Tables
	{
		get;
	}


	/// <summary>Gets the table that rows are inserted into and deleted from, NULL if rows cannot be inserted and deleted.</summary>
	public SqlEditTable? InsertTable
	{
		get;
	}


	/// <summary>Gets if anything of the result can be edited.</summary>
	public bool IsEditable
	{
		get { return (Restriction == SqlEditRestriction.NONE); }
	}


	/// <summary>Gets if rows can be inserted.</summary>
	public bool CanInsert
	{
		get { return (InsertTable is not null); }
	}


	/// <summary>Gets if rows can be deleted.</summary>
	public bool CanDelete
	{
		get { return (InsertTable is not null); }
	}


	/// <summary>Gets why the result cannot be edited, <see cref="SqlEditRestriction.NONE"/> if it can.</summary>
	public SqlEditRestriction Restriction
	{
		get;
	}


	/// <summary>Gets the text that tells why the result cannot be edited, NULL if it can.</summary>
	public string? RestrictionText
	{
		get { return (IsEditable ? null : GetText(Restriction)); }
	}


	/// <summary>Gets a note on how the result is edited, NULL if there is none.</summary>
	/// <remarks>Tells that rows of a table without key are found by their values (<see cref="SqlEditTable.LimitClause"/>).</remarks>
	public string? Note
	{
		get
		{
			if((!IsEditable) || (!Tables.Any(m => m.IsEditable && (m.LimitClause is not null)))) { return null; }
			return "databases:edit.note.nokey".LookUp("The table has no key: rows are found by their values, and of equal rows only one is changed.");
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a target for a result that cannot be edited.</summary>
	/// <param name="table">Result.</param>
	/// <param name="restriction">Restriction of all columns.</param>
	/// <returns>Returns the target.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the result is NULL.</exception>
	public static SqlEditTarget CreateReadOnly(SqlTable table, SqlEditRestriction restriction)
	{
		ArgumentNullException.ThrowIfNull(table);
		if(restriction == SqlEditRestriction.NONE) { restriction = SqlEditRestriction.EXPRESSION; }

		return new SqlEditTarget(table, table.Columns.Select(m => new SqlEditColumn(m, null, restriction)).ToList());
	}


	/// <summary>Gets the text that tells the user what a restriction means.</summary>
	/// <param name="restriction">Restriction.</param>
	/// <returns>Returns the text, an empty string for <see cref="SqlEditRestriction.NONE"/>.</returns>
	public static string GetText(SqlEditRestriction restriction)
	{
		return restriction switch
		{
			SqlEditRestriction.EXPRESSION => "databases:edit.restriction.expression".LookUp("The column is computed or has no base table."),
			SqlEditRestriction.VIEW => "databases:edit.restriction.view".LookUp("The statement reads from a view. Results of views cannot be edited."),
			SqlEditRestriction.UNKNOWN_TABLE => "databases:edit.restriction.unknowntable".LookUp("The base table has not been found in the catalog or is ambiguous."),
			SqlEditRestriction.READ_ONLY => "databases:edit.restriction.readonly".LookUp("The base table cannot be updated."),
			SqlEditRestriction.NO_KEY => "databases:edit.restriction.nokey".LookUp("The result does not contain the key of the base table."),
			SqlEditRestriction.DUPLICATE => "databases:edit.restriction.duplicate".LookUp("The column is already in the result and can be edited there."),
			SqlEditRestriction.SYSTEM_COLUMN => "databases:edit.restriction.systemcolumn".LookUp("The column identifies the row and cannot be edited."),
			SqlEditRestriction.GENERATED => "databases:edit.restriction.generated".LookUp("The database generates the value of the column."),
			_ => string.Empty
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the column at a position.</summary>
	/// <param name="ordinal">Position.</param>
	/// <returns>Returns the column.</returns>
	public SqlEditColumn GetColumn(int ordinal)
	{
		return Columns[ordinal];
	}
}
