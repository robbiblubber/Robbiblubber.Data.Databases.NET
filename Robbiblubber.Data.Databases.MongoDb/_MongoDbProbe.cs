namespace Robbiblubber.Data.Databases.MongoDb;

using System.Text.Json;
using System.Text.RegularExpressions;



/// <summary>This class recognizes the queries that ask for the columns of a table without rows,
///          <c>SELECT &lt;columns&gt; FROM &lt;table&gt; WHERE 1 = 0</c>, which bulk inserts and plug-ins use.</summary>
/// <remarks><para>MongoDB has no SQL, so the interpreter reads a sample of the documents of the collection instead
///          (<see cref="GetQuery"/>); the columns are the fields of the sample, or exactly the columns of the query. The reader of
///          such a query returns no rows.</para>
///          <para>The table is the expression of a collection, for example <c>db.people</c> or
///          <c>db.getSiblingDB("shop").orders</c> (see <see cref="MongoDbCollectionItem.QualifiedName"/>). Columns are names,
///          optionally in double quotes (with the escapes of JavaScript), brackets or backticks.</para></remarks>
internal static class _MongoDbProbe
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of the query.</summary>
	private static readonly Regex _Pattern = new(@"^\s*SELECT\s+(?<columns>.+?)\s+FROM\s+(?<table>db\b.+?)\s+WHERE\s+1\s*=\s*0\s*;?\s*$",
												 RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

	/// <summary>Pattern of a column.</summary>
	private static readonly Regex _ColumnPattern = new(@"\G\s*(?:(?<q>""(?:[^""\\]|\\.)*"")|\[(?<b>[^\]]*)\]|`(?<t>[^`]*)`|(?<n>[^\s,""\[\]`]+))\s*(?:,|$)",
													   RegexOptions.Singleline | RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Parses a query.</summary>
	/// <param name="sql">Query.</param>
	/// <param name="database">Current database of the connection.</param>
	/// <returns>Returns the table expression, the database, the collection and the columns (NULL for <c>*</c>); NULL if the
	///          query is no such query or the table is no collection.</returns>
	internal static (string Table, string Database, string Collection, IReadOnlyList<string>? Columns)? Parse(string sql, string database)
	{
		ArgumentNullException.ThrowIfNull(sql);

		Match m = _Pattern.Match(sql);
		if(!m.Success) { return null; }

		string table = m.Groups["table"].Value.Trim();
		if(GetTarget(table, database) is not (string Database, string Collection) target) { return null; }

		string columns = m.Groups["columns"].Value.Trim();
		if(columns == "*") { return (table, target.Database, target.Collection, null); }

		List<string> names = [];
		int pos = 0;
		while(pos < columns.Length)
		{
			Match c = _ColumnPattern.Match(columns, pos);
			if((!c.Success) || (c.Length == 0)) { return null; }

			string name;
			if(c.Groups["q"].Success)
			{
				try { name = (JsonSerializer.Deserialize<string>(c.Groups["q"].Value) ?? string.Empty); }
				catch(JsonException) { return null; }
			}
			else if(c.Groups["b"].Success) { name = c.Groups["b"].Value; }
			else if(c.Groups["t"].Success) { name = c.Groups["t"].Value; }
			else { name = c.Groups["n"].Value; }

			if(name.Length == 0) { return null; }
			names.Add(name);
			pos = c.Index + c.Length;
		}
		return ((names.Count == 0) ? null : (table, target.Database, target.Collection, names));
	}


	/// <summary>Gets the database and the collection of a collection expression.</summary>
	/// <param name="table">Expression, for example <c>db.people</c>.</param>
	/// <param name="database">Current database of the connection.</param>
	/// <returns>Returns the database and the collection, NULL if the expression is no collection.</returns>
	internal static (string Database, string Collection)? GetTarget(string table, string database)
	{
		ArgumentNullException.ThrowIfNull(table);
		return _MongoDbEditing.GetFindTarget(MongoDbLanguage.Instance, table.Trim() + ".find()", database);
	}


	/// <summary>Gets the statement that reads the sample of a collection.</summary>
	/// <param name="table">Expression of the collection.</param>
	/// <param name="size">Number of documents.</param>
	/// <returns>Returns the statement.</returns>
	internal static string GetQuery(string table, int size)
	{
		return (table.Trim() + ".find({}).limit(" + Math.Max(size, 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + ")");
	}
}
