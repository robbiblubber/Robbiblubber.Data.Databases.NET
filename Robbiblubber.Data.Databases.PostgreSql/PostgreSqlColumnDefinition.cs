namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class describes a column of a <see cref="PostgreSqlTableDefinition"/>.</summary>
/// <remarks>Columns that have been read from the database remember their column number, so the table editor tells renamed
///          columns from new ones.</remarks>
public sealed class PostgreSqlColumnDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="type">Data type as it is written in SQL, for example <c>numeric(10,2)</c>.</param>
	public PostgreSqlColumnDefinition(string name, string type)
	{
		Name = name;
		Type = type;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the column number in the database, 0 for a new column.</summary>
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


	/// <summary>Gets or sets the default expression, NULL for none.</summary>
	public string? Default
	{
		get; set;
	}


	/// <summary>Gets or sets the identity kind.</summary>
	public PostgreSqlIdentity Identity
	{
		get; set;
	}


	/// <summary>Gets or sets the expression of a generated (stored) column, NULL for none.</summary>
	public string? Generated
	{
		get; set;
	}


	/// <summary>Gets or sets the collation as it is written in SQL, for example <c>"C"</c>; NULL for the collation of the
	///          type.</summary>
	public string? Collation
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets or sets if the column belongs to the partitioned table of a partition; its name, type, identity, expression
	///          and collation are changed there.</summary>
	public bool IsInherited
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
	public PostgreSqlColumnDefinition Clone()
	{
		return (PostgreSqlColumnDefinition) MemberwiseClone();
	}


	/// <summary>Gets the column as it is written in CREATE TABLE and ADD COLUMN.</summary>
	/// <returns>Returns the SQL: name, type, collation, generation or default, NOT NULL.</returns>
	public string ToSql()
	{
		string rval = (PostgreSqlCatalog._Quote(Name) + " " + Type.Trim());
		if(Collation is not null) { rval += (" COLLATE " + Collation); }

		if(Generated is not null)
		{
			rval += (" GENERATED ALWAYS AS (" + Generated + ") STORED");
		}
		else if(Identity != PostgreSqlIdentity.NONE)
		{
			rval += (" " + _GetIdentityClause(Identity));
		}
		else if(Default is not null) { rval += (" DEFAULT " + Default); }

		if(IsNotNull && (Identity == PostgreSqlIdentity.NONE)) { rval += " NOT NULL"; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the clause of an identity kind.</summary>
	/// <param name="identity">Identity kind.</param>
	/// <returns>Returns <c>GENERATED ALWAYS AS IDENTITY</c> or <c>GENERATED BY DEFAULT AS IDENTITY</c>.</returns>
	internal static string _GetIdentityClause(PostgreSqlIdentity identity)
	{
		return ("GENERATED " + _GetIdentityKeyword(identity) + " AS IDENTITY");
	}


	/// <summary>Gets the keyword of an identity kind.</summary>
	/// <param name="identity">Identity kind.</param>
	/// <returns>Returns <c>ALWAYS</c> or <c>BY DEFAULT</c>.</returns>
	internal static string _GetIdentityKeyword(PostgreSqlIdentity identity)
	{
		return ((identity == PostgreSqlIdentity.ALWAYS) ? "ALWAYS" : "BY DEFAULT");
	}
}
