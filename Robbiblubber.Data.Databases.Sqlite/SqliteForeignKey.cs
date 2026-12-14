namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class describes a foreign key of an SQLite table.</summary>
public sealed class SqliteForeignKey
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns of the table, unquoted.</param>
	/// <param name="table">Referenced table, unquoted.</param>
	/// <param name="referencedColumns">Referenced columns, unquoted; empty for the primary key of the referenced table.</param>
	public SqliteForeignKey(IEnumerable<string> columns, string table, IEnumerable<string>? referencedColumns = null)
	{
		ArgumentNullException.ThrowIfNull(columns);
		ArgumentNullException.ThrowIfNull(table);

		Columns = columns.ToList();
		Table = table;
		ReferencedColumns = (referencedColumns?.ToList() ?? []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the REFERENCES clause.</summary>
	/// <returns>Returns the SQL from REFERENCES on.</returns>
	internal string _GetReferences()
	{
		string rval = ("REFERENCES " + SqliteLanguage.Instance.QuoteIdentifier(Table));
		if(ReferencedColumns.Count > 0) { rval += (" (" + SqliteTableDefinition._Names(ReferencedColumns) + ")"); }
		if(!string.IsNullOrWhiteSpace(OnDelete)) { rval += (" ON DELETE " + OnDelete.Trim().ToUpperInvariant()); }
		if(!string.IsNullOrWhiteSpace(OnUpdate)) { rval += (" ON UPDATE " + OnUpdate.Trim().ToUpperInvariant()); }
		if(!string.IsNullOrWhiteSpace(Options)) { rval += (" " + Options.Trim()); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name of the constraint, NULL for none.</summary>
	public string? Name
	{
		get; set;
	}


	/// <summary>Gets the columns of the table, unquoted.</summary>
	public List<string> Columns
	{
		get; private set;
	}


	/// <summary>Gets or sets the referenced table, unquoted.</summary>
	public string Table
	{
		get; set;
	}


	/// <summary>Gets the referenced columns, unquoted; empty for the primary key of the referenced table.</summary>
	public List<string> ReferencedColumns
	{
		get; private set;
	}


	/// <summary>Gets or sets the action on delete, for example <c>CASCADE</c> or <c>SET NULL</c>; NULL for none (NO ACTION).</summary>
	public string? OnDelete
	{
		get; set;
	}


	/// <summary>Gets or sets the action on update, for example <c>CASCADE</c>; NULL for none (NO ACTION).</summary>
	public string? OnUpdate
	{
		get; set;
	}


	/// <summary>Gets or sets further clauses as SQL, for example <c>DEFERRABLE INITIALLY DEFERRED</c>; NULL for none.</summary>
	public string? Options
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
		return (SqliteTableDefinition._ConstraintName(Name) + "FOREIGN KEY (" + SqliteTableDefinition._Names(Columns) + ") " + _GetReferences());
	}


	/// <summary>Creates a copy of the foreign key.</summary>
	/// <returns>Returns the copy.</returns>
	public SqliteForeignKey Clone()
	{
		SqliteForeignKey rval = (SqliteForeignKey) MemberwiseClone();
		rval.Columns = [.. Columns];
		rval.ReferencedColumns = [.. ReferencedColumns];

		return rval;
	}
}
