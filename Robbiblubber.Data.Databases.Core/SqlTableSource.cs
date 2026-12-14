namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines where the rows of an <see cref="SqlTableReference"/> come from.</summary>
public enum SqlTableSource: int
{
	/// <summary>A table or view of the database.</summary>
	TABLE = 0,

	/// <summary>A common table expression (<c>WITH name AS (...)</c>).</summary>
	CTE = 1,

	/// <summary>A subquery in the FROM clause (<c>(SELECT ...) alias</c>).</summary>
	SUBQUERY = 2,

	/// <summary>A table-valued function (<c>json_each(...)</c>); its columns are unknown.</summary>
	FUNCTION = 3
}
