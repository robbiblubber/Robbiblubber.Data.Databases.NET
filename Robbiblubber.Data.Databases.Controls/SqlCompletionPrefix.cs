namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class provides the prefixes that fields for parts of statements give the auto completion
///          (<see cref="SqlEditor.CompletionPrefix"/>), so it suggests what fits there.</summary>
/// <remarks>A prefix is the part of a statement before the field: for example <see cref="Condition"/> gives
///          <c>SELECT * FROM t WHERE </c>, so the columns of <c>t</c> and functions are suggested. <see cref="Columns"/> describes
///          the columns with a common table expression, so columns of a table that is being edited are suggested before they
///          exist.</remarks>
/// <example><code>
/// field.CompletionPrefix = SqlCompletionPrefix.Condition("HR.EMP");
/// column.CompletionPrefix = m => SqlCompletionPrefix.Columns(language, "EMP", names);
/// </code></example>
[SupportedOSPlatform("windows")]
public static class SqlCompletionPrefix
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Prefix of data types.</summary>
	public const string DATA_TYPE = "CREATE TABLE T (C ";

	/// <summary>Prefix of expressions without columns, for example defaults: functions and keywords.</summary>
	public const string EXPRESSION = "SELECT ";

	/// <summary>Prefix of tables and views.</summary>
	public const string TABLE = "SELECT * FROM ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the prefix of a condition or an expression on a table: its columns and functions.</summary>
	/// <param name="table">Table as it is written in SQL, for example <c>HR.EMP</c>; a list of tables with aliases is allowed.</param>
	/// <returns>Returns the prefix.</returns>
	public static string Condition(string table)
	{
		ArgumentNullException.ThrowIfNull(table);
		return ("SELECT * FROM " + table + " WHERE ");
	}


	/// <summary>Gets the prefix of a condition on the rows of a row trigger: the columns after the names of the rows.</summary>
	/// <param name="table">Table as it is written in SQL.</param>
	/// <param name="newRow">Name of the new row, for example <c>NEW</c>.</param>
	/// <param name="oldRow">Name of the old row, for example <c>OLD</c>.</param>
	/// <returns>Returns the prefix.</returns>
	public static string Rows(string table, string newRow, string oldRow)
	{
		ArgumentNullException.ThrowIfNull(table);
		return Condition(table + " " + newRow + ", " + table + " " + oldRow);
	}


	/// <summary>Gets the prefix of an expression on columns that may not exist yet, for example in a table editor.</summary>
	/// <param name="language">Language that quotes the names.</param>
	/// <param name="table">Name of the table as the database stores it; empty for a placeholder.</param>
	/// <param name="columns">Names of the columns as the database stores them.</param>
	/// <param name="dual">Table that a query without table needs, for example <c>DUAL</c> for Oracle; NULL for none.</param>
	/// <returns>Returns a query on a common table expression with the columns, or <see cref="EXPRESSION"/> if there are no
	///          columns.</returns>
	public static string Columns(ISqlLanguage language, string table, IEnumerable<string> columns, string? dual = null)
	{
		ArgumentNullException.ThrowIfNull(language);
		ArgumentNullException.ThrowIfNull(columns);

		List<string> list = columns.Where(m => !string.IsNullOrWhiteSpace(m)).Select(m => "NULL AS " + language.QuoteIdentifier(m)).ToList();
		if(list.Count == 0) { return EXPRESSION; }

		string name = language.QuoteIdentifier(string.IsNullOrWhiteSpace(table) ? "T" : table);
		return ("WITH " + name + " AS (SELECT " + string.Join(", ", list) + ((dual is null) ? string.Empty : (" FROM " + dual)) + ") " + Condition(name));
	}
}
