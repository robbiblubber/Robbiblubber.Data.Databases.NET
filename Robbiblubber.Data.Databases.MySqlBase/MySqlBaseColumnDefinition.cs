namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class describes a column of a <see cref="MySqlBaseTableDefinition"/>.</summary>
/// <remarks>Columns that have been read from the database remember their position, so the table editor tells renamed and moved
///          columns from new ones.</remarks>
public sealed class MySqlBaseColumnDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="type">Data type as it is written in SQL, for example <c>decimal(10,2)</c> or <c>int unsigned</c>.</param>
	public MySqlBaseColumnDefinition(string name, string type)
	{
		Name = name;
		Type = type;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the column as it is written in CREATE TABLE, ADD COLUMN and CHANGE COLUMN.</summary>
	/// <param name="quote">Function that quotes names.</param>
	/// <returns>Returns the SQL: name, type, collation, expression or default, NOT NULL, ON UPDATE, AUTO_INCREMENT, INVISIBLE,
	///          comment and CHECK.</returns>
	internal string _ToSql(Func<string, string> quote)
	{
		string rval = (quote(Name) + " " + Type.Trim());
		if(!string.IsNullOrWhiteSpace(Collation)) { rval += (" COLLATE " + Collation.Trim()); }

		if(!string.IsNullOrWhiteSpace(Generated))
		{
			rval += (" GENERATED ALWAYS AS (" + Generated.Trim() + ") " + (IsStored ? "STORED" : "VIRTUAL"));
			if(IsNotNull) { rval += " NOT NULL"; }
		}
		else
		{
			if(IsNotNull) { rval += " NOT NULL"; }
			if(!string.IsNullOrWhiteSpace(Default)) { rval += (" DEFAULT " + Default.Trim()); }
			if(!string.IsNullOrWhiteSpace(OnUpdate)) { rval += (" ON UPDATE " + OnUpdate.Trim()); }
			if(IsAutoIncrement) { rval += " AUTO_INCREMENT"; }
		}

		if(IsInvisible) { rval += " INVISIBLE"; }
		if(Comment is not null) { rval += (" COMMENT " + MySqlBaseCatalog._Literal(Comment)); }
		if(!string.IsNullOrWhiteSpace(Check)) { rval += (" CHECK (" + Check.Trim() + ")"); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the position in the database, starting with 1; 0 for a new column.</summary>
	internal int _Number
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the data type as it is written in SQL.</summary>
	public string Type
	{
		get; set;
	}


	/// <summary>Gets or sets if the column is NOT NULL.</summary>
	public bool IsNotNull
	{
		get; set;
	}


	/// <summary>Gets or sets the default as it is written in SQL, for example <c>'abc'</c>, <c>0</c> or
	///          <c>CURRENT_TIMESTAMP</c>; NULL for none.</summary>
	/// <remarks>Expressions other than the current time are written in parentheses, for example <c>(uuid())</c>.</remarks>
	public string? Default
	{
		get; set;
	}


	/// <summary>Gets or sets if the column is <c>AUTO_INCREMENT</c>.</summary>
	public bool IsAutoIncrement
	{
		get; set;
	}


	/// <summary>Gets or sets the expression of a generated column, NULL for none.</summary>
	public string? Generated
	{
		get; set;
	}


	/// <summary>Gets or sets if a generated column is stored; otherwise it is computed when it is read (<c>VIRTUAL</c>).</summary>
	public bool IsStored
	{
		get; set;
	}


	/// <summary>Gets or sets the expression of <c>ON UPDATE</c>, for example <c>CURRENT_TIMESTAMP</c>; NULL for none.</summary>
	public string? OnUpdate
	{
		get; set;
	}


	/// <summary>Gets or sets the collation, for example <c>utf8mb4_bin</c>; NULL for the collation of the table.</summary>
	public string? Collation
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets or sets if the column is invisible: <c>SELECT *</c> leaves it out.</summary>
	public bool IsInvisible
	{
		get; set;
	}


	/// <summary>Gets or sets the condition of the CHECK constraint of the column (MariaDB), NULL for none.</summary>
	/// <remarks>MariaDB keeps CHECK constraints that are written with a column as part of the column, for example the check
	///          <c>json_valid(…)</c> of JSON columns. MySQL makes them CHECK constraints of the table.</remarks>
	public string? Check
	{
		get; set;
	}


	/// <summary>Gets if the column has been read from the database.</summary>
	public bool IsExisting
	{
		get { return (_Number > 0); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the column.</summary>
	/// <returns>Returns the copy; it refers to the same column in the database.</returns>
	public MySqlBaseColumnDefinition Clone()
	{
		return (MySqlBaseColumnDefinition) MemberwiseClone();
	}
}
