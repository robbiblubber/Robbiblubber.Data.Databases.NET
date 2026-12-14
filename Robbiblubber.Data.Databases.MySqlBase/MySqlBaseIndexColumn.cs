namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Globalization;



/// <summary>This class describes a part of the key of a <see cref="MySqlBaseIndexDefinition"/>: a column, optionally with a
///          prefix length, or an expression (MySQL), with its order.</summary>
public sealed class MySqlBaseIndexColumn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name of the column, unquoted, or the expression.</param>
	/// <param name="isExpression">Determines if the part is an expression.</param>
	public MySqlBaseIndexColumn(string name, bool isExpression = false)
	{
		Name = name;
		IsExpression = isExpression;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the part as it is written in CREATE INDEX.</summary>
	/// <param name="quote">Function that quotes names.</param>
	/// <returns>Returns the SQL; an expression is enclosed in parentheses.</returns>
	internal string _ToSql(Func<string, string> quote)
	{
		string rval = (IsExpression ? ("(" + Name.Trim() + ")") : quote(Name.Trim()));
		if((!IsExpression) && (Length is int n)) { rval += ("(" + n.ToString(CultureInfo.InvariantCulture) + ")"); }
		if(IsDescending) { rval += " DESC"; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name of the column, unquoted, or the expression.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets if the part is an expression (functional index, MySQL).</summary>
	public bool IsExpression
	{
		get; set;
	}


	/// <summary>Gets or sets the number of characters or bytes of the column that are indexed (prefix), NULL for the whole
	///          column.</summary>
	public int? Length
	{
		get; set;
	}


	/// <summary>Gets or sets if the order is descending.</summary>
	public bool IsDescending
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the part.</summary>
	/// <returns>Returns the copy.</returns>
	public MySqlBaseIndexColumn Clone()
	{
		return (MySqlBaseIndexColumn) MemberwiseClone();
	}
}
