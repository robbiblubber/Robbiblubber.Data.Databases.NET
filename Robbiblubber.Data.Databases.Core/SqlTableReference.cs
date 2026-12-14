namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a table that is referenced in an SQL statement, for example in its FROM clause.</summary>
/// <remarks>Tables of the database are described by their name; the columns of common table expressions and subqueries are taken
///          from their column lists or select lists (<see cref="Columns"/>, <see cref="StarTables"/>).</remarks>
public sealed class SqlTableReference
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="parts">Parts of the name, unquoted, for example schema and table name.</param>
	/// <param name="alias">Alias, NULL if none.</param>
	/// <param name="source">Source of the rows.</param>
	/// <param name="position">Position of the reference in the script.</param>
	/// <param name="columns">Columns of a common table expression or subquery, NULL for tables of the database.</param>
	/// <param name="starTables">Tables whose columns are all part of a common table expression or subquery (<c>*</c>), NULL
	///                          if none.</param>
	/// <param name="isOuter">Determines if the table belongs to an enclosing query.</param>
	/// <exception cref="ArgumentNullException">Thrown when the parts are NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when there are no parts.</exception>
	public SqlTableReference(IReadOnlyList<string> parts, string? alias, SqlTableSource source, int position, IReadOnlyList<string>? columns = null,
							 IReadOnlyList<SqlTableReference>? starTables = null, bool isOuter = false)
	{
		ArgumentNullException.ThrowIfNull(parts);
		if(parts.Count == 0) { throw new ArgumentException("At least one name part is required.", nameof(parts)); }

		Parts = parts;
		Alias = (string.IsNullOrEmpty(alias) ? null : alias);
		Source = source;
		Position = position;
		Columns = columns;
		StarTables = (starTables ?? []);
		IsOuter = isOuter;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the parts of the name, unquoted.</summary>
	public IReadOnlyList<string> Parts
	{
		get;
	}


	/// <summary>Gets the name of the table, without schema.</summary>
	public string Name
	{
		get { return Parts[^1]; }
	}


	/// <summary>Gets the parts of the name before the table name, for example the schema; empty if the name is not qualified.</summary>
	public IReadOnlyList<string> Qualifier
	{
		get { return Parts.Take(Parts.Count - 1).ToArray(); }
	}


	/// <summary>Gets the alias, NULL if none.</summary>
	public string? Alias
	{
		get;
	}


	/// <summary>Gets the name that qualifies columns of the table: the alias, otherwise the table name.</summary>
	public string ReferenceName
	{
		get { return (Alias ?? Name); }
	}


	/// <summary>Gets where the rows of the table come from.</summary>
	public SqlTableSource Source
	{
		get;
	}


	/// <summary>Gets the position of the reference in the script.</summary>
	public int Position
	{
		get;
	}


	/// <summary>Gets the columns of a common table expression or subquery, NULL for tables of the database and table-valued
	///          functions.</summary>
	public IReadOnlyList<string>? Columns
	{
		get;
	}


	/// <summary>Gets the tables whose columns are all part of a common table expression or subquery (<c>SELECT *</c> or
	///          <c>SELECT t.*</c>).</summary>
	public IReadOnlyList<SqlTableReference> StarTables
	{
		get;
	}


	/// <summary>Gets if the table belongs to an enclosing query; its columns can be used in a correlated subquery.</summary>
	public bool IsOuter
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a copy of the reference that belongs to an enclosing query.</summary>
	/// <returns>Returns the copy, or this instance if it already belongs to an enclosing query.</returns>
	internal SqlTableReference _AsOuter()
	{
		return (IsOuter ? this : new(Parts, Alias, Source, Position, Columns, StarTables, true));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if a qualifier refers to the table.</summary>
	/// <param name="qualifier">Qualifier, unquoted.</param>
	/// <returns>Returns TRUE if the qualifier is the alias or, if there is no alias, the table name; the comparison ignores the
	///          case.</returns>
	public bool IsReferencedBy(string qualifier)
	{
		return string.Equals(ReferenceName, qualifier, StringComparison.OrdinalIgnoreCase);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns a string representation of this instance.</summary>
	/// <returns>Returns the name and the alias.</returns>
	public override string ToString()
	{
		return string.Join('.', Parts) + ((Alias is null) ? string.Empty : (" " + Alias));
	}
}
