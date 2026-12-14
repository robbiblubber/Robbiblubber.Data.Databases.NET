namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Text.RegularExpressions;



/// <summary>This class describes a key column of a <see cref="PostgreSqlIndexDefinition"/>: a column or an expression with its
///          collation, operator class and order.</summary>
public sealed partial class PostgreSqlIndexColumn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="expression">Column, as it is written in SQL, or expression.</param>
	public PostgreSqlIndexColumn(string expression)
	{
		Expression = expression;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the column, as it is written in SQL, or the expression.</summary>
	public string Expression
	{
		get; set;
	}


	/// <summary>Gets or sets the collation as it is written in SQL, NULL for the collation of the column or expression.</summary>
	public string? Collation
	{
		get; set;
	}


	/// <summary>Gets or sets the operator class as it is written in SQL, NULL for the default one.</summary>
	public string? OperatorClass
	{
		get; set;
	}


	/// <summary>Gets or sets if the order is descending.</summary>
	public bool IsDescending
	{
		get; set;
	}


	/// <summary>Gets or sets if NULL values are sorted first, NULL for the default (last for ascending, first for descending
	///          order).</summary>
	public bool? NullsFirst
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a column for a column of the table.</summary>
	/// <param name="name">Name, unquoted.</param>
	/// <returns>Returns the index column.</returns>
	public static PostgreSqlIndexColumn FromColumn(string name)
	{
		return new(PostgreSqlCatalog._Quote(name));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a regular expression that matches a plain or quoted identifier.</summary>
	/// <returns>Returns the regular expression.</returns>
	[GeneratedRegex("^([A-Za-z_][A-Za-z0-9_$]*|\"([^\"]|\"\")+\")$")]
	private static partial Regex _Identifier();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the column.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlIndexColumn Clone()
	{
		return (PostgreSqlIndexColumn) MemberwiseClone();
	}


	/// <summary>Gets the column as it is written in CREATE INDEX.</summary>
	/// <returns>Returns the SQL; an expression is enclosed in parentheses, NULLS FIRST or LAST is written only if it is not the
	///          default of the order.</returns>
	public string ToSql()
	{
		string expression = Expression.Trim();
		string rval = (_Identifier().IsMatch(expression) ? expression : ("(" + expression + ")"));

		if(!string.IsNullOrWhiteSpace(Collation)) { rval += (" COLLATE " + Collation.Trim()); }
		if(!string.IsNullOrWhiteSpace(OperatorClass)) { rval += (" " + OperatorClass.Trim()); }
		if(IsDescending) { rval += " DESC"; }
		if((NullsFirst is bool first) && (first != IsDescending)) { rval += (first ? " NULLS FIRST" : " NULLS LAST"); }

		return rval;
	}
}
