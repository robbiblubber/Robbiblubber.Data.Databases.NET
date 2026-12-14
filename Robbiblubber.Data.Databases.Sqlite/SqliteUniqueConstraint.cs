namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class describes a UNIQUE constraint of an SQLite table.</summary>
public sealed class SqliteUniqueConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns, unquoted.</param>
	public SqliteUniqueConstraint(IEnumerable<string> columns)
	{
		ArgumentNullException.ThrowIfNull(columns);
		Columns = columns.ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name of the constraint, NULL for none.</summary>
	public string? Name
	{
		get; set;
	}


	/// <summary>Gets the columns, unquoted.</summary>
	public List<string> Columns
	{
		get; private set;
	}


	/// <summary>Gets or sets the conflict clause, for example <c>ON CONFLICT REPLACE</c>; NULL for none.</summary>
	public string? Conflict
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the constraint as it is written in CREATE TABLE.</summary>
	/// <returns>Returns the SQL.</returns>
	public string ToSql()
	{
		return (SqliteTableDefinition._ConstraintName(Name) + "UNIQUE (" + SqliteTableDefinition._Names(Columns) + ")" +
				(string.IsNullOrEmpty(Conflict) ? string.Empty : (" " + Conflict)));
	}


	/// <summary>Creates a copy of the constraint.</summary>
	/// <returns>Returns the copy.</returns>
	public SqliteUniqueConstraint Clone()
	{
		SqliteUniqueConstraint rval = (SqliteUniqueConstraint) MemberwiseClone();
		rval.Columns = [.. Columns];

		return rval;
	}
}
