namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class describes a column of an SQLite table in a <see cref="SqliteTableDefinition"/>.</summary>
/// <remarks>Primary key, UNIQUE, CHECK and foreign key constraints belong to the table, also if they are written at the column.</remarks>
public sealed class SqliteColumnDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="type">Declared type, for example <c>INTEGER</c> or <c>VARCHAR(50)</c>; empty for none.</param>
	public SqliteColumnDefinition(string name, string type = "")
	{
		ArgumentNullException.ThrowIfNull(name);
		ArgumentNullException.ThrowIfNull(type);

		Name = name;
		Type = type;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of the column definition without the name, as it is written in CREATE TABLE.</summary>
	/// <param name="primaryKey">PRIMARY KEY clause that follows the type, NULL for none.</param>
	/// <returns>Returns the type and the attributes of the column; the constraints of the table are not contained.</returns>
	internal string _GetAttributes(string? primaryKey = null)
	{
		List<string> rval = [];
		if(!string.IsNullOrWhiteSpace(Type)) { rval.Add(Type.Trim()); }
		if(!string.IsNullOrEmpty(primaryKey)) { rval.Add(primaryKey); }
		if(IsNotNull) { rval.Add("NOT NULL" + (string.IsNullOrEmpty(NotNullConflict) ? string.Empty : (" " + NotNullConflict))); }
		if(!string.IsNullOrWhiteSpace(Default)) { rval.Add("DEFAULT " + Default.Trim()); }
		if(!string.IsNullOrWhiteSpace(Collation)) { rval.Add("COLLATE " + Collation.Trim()); }
		if(!string.IsNullOrWhiteSpace(Generated)) { rval.Add("GENERATED ALWAYS AS (" + Generated.Trim() + ")" + (IsStored ? " STORED" : " VIRTUAL")); }

		return string.Join(" ", rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the name of the column in the existing table, NULL for a new column.</summary>
	/// <remarks><see cref="SqliteTableDefinition.Parse"/> sets it to the name; the column is renamed if the name differs.</remarks>
	public string? OriginalName
	{
		get; set;
	}


	/// <summary>Gets or sets the declared type, empty for none.</summary>
	public string Type
	{
		get; set;
	}


	/// <summary>Gets or sets if the column is NOT NULL.</summary>
	public bool IsNotNull
	{
		get; set;
	}


	/// <summary>Gets or sets the conflict clause of NOT NULL, for example <c>ON CONFLICT REPLACE</c>; NULL for none.</summary>
	public string? NotNullConflict
	{
		get; set;
	}


	/// <summary>Gets or sets the default value as SQL, for example <c>'x'</c>, <c>0</c>, <c>CURRENT_TIMESTAMP</c> or
	///          <c>(1 + 2)</c>; NULL for none.</summary>
	public string? Default
	{
		get; set;
	}


	/// <summary>Gets or sets the collation, NULL for none.</summary>
	public string? Collation
	{
		get; set;
	}


	/// <summary>Gets or sets the expression of a generated column, NULL for a normal column.</summary>
	public string? Generated
	{
		get; set;
	}


	/// <summary>Gets or sets if a generated column is stored; otherwise it is virtual.</summary>
	public bool IsStored
	{
		get; set;
	}


	/// <summary>Gets if the default value can be added to existing rows by ALTER TABLE ADD COLUMN.</summary>
	/// <remarks>SQLite does not allow CURRENT_TIME, CURRENT_DATE, CURRENT_TIMESTAMP or an expression in parentheses there.</remarks>
	public bool HasConstantDefault
	{
		get
		{
			string d = (Default ?? string.Empty).Trim();
			return (!d.StartsWith('(')) && (!d.StartsWith("CURRENT_", StringComparison.OrdinalIgnoreCase));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the column.</summary>
	/// <returns>Returns the copy.</returns>
	public SqliteColumnDefinition Clone()
	{
		return (SqliteColumnDefinition) MemberwiseClone();
	}
}
