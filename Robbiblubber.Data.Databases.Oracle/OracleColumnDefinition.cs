namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes a column of an <see cref="OracleTableDefinition"/>.</summary>
/// <remarks>Columns that have been read from the database remember their position, so the table editor renames and changes them
///          instead of adding new ones.</remarks>
public sealed class OracleColumnDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Identity whose values are always generated.</summary>
	public const string ALWAYS = "ALWAYS";

	/// <summary>Identity whose values are generated if none is given.</summary>
	public const string BY_DEFAULT = "BY DEFAULT";

	/// <summary>Identity whose values are generated if none or NULL is given.</summary>
	public const string BY_DEFAULT_ON_NULL = "BY DEFAULT ON NULL";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <param name="type">Data type as it is written in SQL, for example <c>VARCHAR2(100 CHAR)</c>.</param>
	public OracleColumnDefinition(string name, string type)
	{
		Name = name;
		Type = type;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the position of the column in the database (<c>COLUMN_ID</c>), 0 for a new column.</summary>
	internal int _Number
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name as the data dictionary stores it.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the data type as it is written in SQL; it may be empty for virtual columns.</summary>
	public string Type
	{
		get; set;
	}


	/// <summary>Gets or sets if the column is <c>NOT NULL</c>.</summary>
	public bool NotNull
	{
		get; set;
	}


	/// <summary>Gets or sets the default as it is written in SQL, NULL for none.</summary>
	public string? Default
	{
		get; set;
	}


	/// <summary>Gets or sets the identity: <see cref="ALWAYS"/>, <see cref="BY_DEFAULT"/> or <see cref="BY_DEFAULT_ON_NULL"/>;
	///          NULL for none.</summary>
	public string? Identity
	{
		get; set;
	}


	/// <summary>Gets or sets the expression of a virtual column, NULL for a stored column.</summary>
	public string? Expression
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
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
	public OracleColumnDefinition Clone()
	{
		return (OracleColumnDefinition) MemberwiseClone();
	}


	/// <summary>Gets the column as it is written in CREATE TABLE and ADD.</summary>
	/// <returns>Returns the SQL.</returns>
	public string ToSql()
	{
		string rval = _OracleDefinitions._Quote(Name) + ((Type.Trim().Length == 0) ? string.Empty : (" " + Type.Trim()));
		if(Identity is not null) { return (rval + " GENERATED " + Identity + " AS IDENTITY"); }
		if(Expression is not null) { rval += (" GENERATED ALWAYS AS (" + Expression.Trim() + ") VIRTUAL"); }
		else if(Default is not null) { rval += (" DEFAULT " + Default.Trim()); }

		return (rval + (NotNull ? " NOT NULL" : string.Empty));
	}
}
