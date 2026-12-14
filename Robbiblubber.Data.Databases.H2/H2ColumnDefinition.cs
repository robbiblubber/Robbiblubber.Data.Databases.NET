namespace Robbiblubber.Data.Databases.H2;

using System.Text;



/// <summary>This class describes a column of an H2 table, for the table editor.</summary>
/// <remarks>Columns read from the database (<see cref="IsExisting"/>) are recognized by their position when the table was read, so
///          renamed columns are renamed and not dropped and added again.</remarks>
public sealed class H2ColumnDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="type">Data type or domain, for example <c>INTEGER</c> or <c>CHARACTER VARYING(50)</c>.</param>
	public H2ColumnDefinition(string name, string type)
	{
		Name = name;
		Type = type;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the position of the column when the table was read, 0 for a new column.</summary>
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


	/// <summary>Gets or sets the data type or domain.</summary>
	public string Type
	{
		get; set;
	}


	/// <summary>Gets or sets if the column does not allow NULL.</summary>
	public bool IsNotNull
	{
		get; set;
	}


	/// <summary>Gets or sets the default expression, NULL for none.</summary>
	public string? Default
	{
		get; set;
	}


	/// <summary>Gets or sets how the column generates its values as identity column.</summary>
	public H2Identity Identity
	{
		get; set;
	}


	/// <summary>Gets or sets the expression of a generated column, NULL for none.</summary>
	public string? Generated
	{
		get; set;
	}


	/// <summary>Gets or sets the expression that is set when the row is updated without a value for the column, NULL for
	///          none.</summary>
	public string? OnUpdate
	{
		get; set;
	}


	/// <summary>Gets or sets if the column is invisible: <c>SELECT *</c> does not return it.</summary>
	public bool IsInvisible
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets if the column exists in the database.</summary>
	public bool IsExisting
	{
		get { return (_Number > 0); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the column.</summary>
	/// <returns>Returns the copy; it refers to the same column in the database.</returns>
	public H2ColumnDefinition Clone()
	{
		return (H2ColumnDefinition) MemberwiseClone();
	}


	/// <summary>Gets the column as SQL, as in <c>CREATE TABLE</c> or <c>ADD COLUMN</c>.</summary>
	/// <returns>Returns the definition, for example <c>NAME CHARACTER VARYING(50) DEFAULT 'x' NOT NULL</c>.</returns>
	public string ToSql()
	{
		StringBuilder rval = new(H2Language.Instance.QuoteIdentifier(Name.Trim()) + " " + Type.Trim());
		if(IsInvisible) { rval.Append(" INVISIBLE"); }
		if(Generated is not null) { rval.Append(" GENERATED ALWAYS AS (" + Generated.Trim() + ")"); }
		else if(Identity != H2Identity.NONE) { rval.Append(" " + _GetIdentityKeyword(Identity) + " AS IDENTITY"); }
		else if(Default is not null) { rval.Append(" DEFAULT " + Default.Trim()); }
		if(OnUpdate is not null) { rval.Append(" ON UPDATE " + OnUpdate.Trim()); }
		if(Comment is not null) { rval.Append(" COMMENT " + H2Catalog._Literal(Comment)); }
		if(IsNotNull) { rval.Append(" NOT NULL"); }
		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the keyword of an identity: <c>GENERATED ALWAYS</c> or <c>GENERATED BY DEFAULT</c>.</summary>
	/// <param name="identity">Identity, not <see cref="H2Identity.NONE"/>.</param>
	/// <returns>Returns the keyword.</returns>
	internal static string _GetIdentityKeyword(H2Identity identity)
	{
		return ((identity == H2Identity.ALWAYS) ? "GENERATED ALWAYS" : "GENERATED BY DEFAULT");
	}
}
