namespace Robbiblubber.Data.Databases.Oracle;

using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Robbiblubber.Localization;



/// <summary>This class explains statements with <c>EXPLAIN PLAN</c> and builds plans (<see cref="SqlPlan"/>) from the rows of a
///          plan table or, for actual plans, of <c>V$SQL_PLAN_STATISTICS_ALL</c>.</summary>
/// <remarks><para>The nodes are the operations of the plan table, for example <c>TABLE ACCESS FULL on CAT_EMP</c>, with their
///          cost, rows, bytes, time, predicates, alias and partitions as properties; the top node also has the optimizer, the plan
///          hash value and the notes of the plan.</para>
///          <para>Adaptive plans contain the operations of all their variants. As <c>DBMS_XPLAN.DISPLAY</c>, the plan shows only
///          the operations of the default plan, by the display map of the plan (<c>OTHER_XML</c>): its rows name the operations
///          by their ID (<c>op</c>), their parents by the display number (<c>par</c>, 0 for the statement) and the operations that
///          are left out (<c>skp</c>).</para>
///          <para>Actual plans also show, for each step, how often it was started, the actual rows, the actual time and the
///          buffers of the last execution; steps whose estimated rows (per start, times the starts) differ by a factor of
///          <see cref="_DEVIATION_FACTOR"/> or more and by at least <see cref="_DEVIATION_ROWS"/> rows from the actual rows have a
///          warning (<see cref="SqlPlanNode.Warning"/>). The top node also has the SQL ID of the cursor.</para></remarks>
internal static class _OraclePlan
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default plan table.</summary>
	internal const string PLAN_TABLE = "PLAN_TABLE";

	/// <summary>Columns of the plan table that are read, in this order.</summary>
	internal const string COLUMNS = "ID, PARENT_ID, OPERATION, OPTIONS, OBJECT_OWNER, OBJECT_NAME, OBJECT_ALIAS, OPTIMIZER, COST, CARDINALITY, BYTES, TIME, " +
									"PARTITION_START, PARTITION_STOP, ACCESS_PREDICATES, FILTER_PREDICATES, OTHER_XML";

	/// <summary>Columns of <c>V$SQL_PLAN_STATISTICS_ALL</c> that are read for actual plans, in this order: the columns
	///          <see cref="COLUMNS"/>, followed by the starts, rows, elapsed time (microseconds), buffer gets and disk reads of
	///          the last execution.</summary>
	internal const string ACTUAL_COLUMNS = COLUMNS + ", LAST_STARTS, LAST_OUTPUT_ROWS, LAST_ELAPSED_TIME, (LAST_CR_BUFFER_GETS + LAST_CU_BUFFER_GETS), LAST_DISK_READS";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum depth of the plan.</summary>
	private const int _MAX_DEPTH = 64;

	/// <summary>Factor by which the estimated and the actual rows of a step must differ for a warning.</summary>
	private const double _DEVIATION_FACTOR = 10;

	/// <summary>Number of rows by which the estimated and the actual rows of a step must differ for a warning.</summary>
	private const long _DEVIATION_ROWS = 100;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Verbs of the statements that have a plan.</summary>
	private static readonly HashSet<string> _Verbs = new(["SELECT", "WITH", "INSERT", "UPDATE", "DELETE", "MERGE"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Pattern of the DDL statements that have a plan: <c>CREATE TABLE … AS</c>, <c>CREATE INDEX</c> and
	///          <c>ALTER INDEX … REBUILD</c>.</summary>
	private static readonly Regex _DdlPattern = new(@"\A(?:CREATE\s+(?:GLOBAL\s+TEMPORARY\s+|PRIVATE\s+TEMPORARY\s+)?TABLE\b.*\bAS\b|" +
													@"CREATE\s+(?:UNIQUE\s+|BITMAP\s+|MULTIVALUE\s+)?INDEX\b|ALTER\s+INDEX\b.*\bREBUILD\b)",
													RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

	/// <summary>Pattern of a typed <c>EXPLAIN PLAN</c>.</summary>
	private static readonly Regex _ExplainPattern = new(@"\AEXPLAIN\s+PLAN\s+(?:SET\s+STATEMENT_ID\s*=\s*'(?<id>(?:[^']|'')*)'\s*)?" +
														@"(?:INTO\s+(?<into>(?:""[^""]+""|[\w$#]+)(?:\s*\.\s*(?:""[^""]+""|[\w$#]+))?(?:@[\w$#.]+)?)\s*)?" +
														@"FOR\s+(?<query>\S.*)\z",
														RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if a statement has a plan.</summary>
	/// <param name="text">Text of the statement.</param>
	/// <returns>Returns TRUE for queries, DML, <c>CREATE TABLE … AS</c>, <c>CREATE INDEX</c> and <c>ALTER INDEX … REBUILD</c>,
	///          otherwise returns FALSE.</returns>
	internal static bool _HasPlan(string text)
	{
		string t = text.TrimStart();
		int n = 0;
		while((n < t.Length) && char.IsLetter(t[n])) { n++; }
		return (_Verbs.Contains(t[..n]) || _DdlPattern.IsMatch(t));
	}


	/// <summary>Parses a typed <c>EXPLAIN PLAN</c>.</summary>
	/// <param name="text">Text of the statement.</param>
	/// <returns>Returns the statement ID (NULL if it is not set), the plan table and the explained statement; NULL if the text is
	///          no <c>EXPLAIN PLAN</c>.</returns>
	internal static (string? Id, string Table, string Query)? _ParseExplain(string text)
	{
		Match m = _ExplainPattern.Match(text.Trim());
		if(!m.Success) { return null; }

		string? id = (m.Groups["id"].Success ? m.Groups["id"].Value.Replace("''", "'", StringComparison.Ordinal) : null);
		return (id, (m.Groups["into"].Success ? m.Groups["into"].Value : PLAN_TABLE), m.Groups["query"].Value.TrimEnd());
	}


	/// <summary>Gets the query of the rows of a plan.</summary>
	/// <param name="table">Plan table.</param>
	/// <param name="id">Statement ID, NULL for plans without one.</param>
	/// <returns>Returns the query of the columns <see cref="COLUMNS"/> of the latest plan with the ID, ordered by ID.</returns>
	internal static string _GetQuery(string table, string? id)
	{
		string condition = ((id is null) ? "STATEMENT_ID IS NULL" : ("STATEMENT_ID = " + _Literal(id)));
		return ("SELECT " + COLUMNS + " FROM " + table + " WHERE " + condition + " AND PLAN_ID = (SELECT MAX(PLAN_ID) FROM " + table + " WHERE " + condition + ") " +
				"ORDER BY ID");
	}


	/// <summary>Gets the query of the rows of an actual plan.</summary>
	/// <param name="sqlId">SQL ID of the cursor.</param>
	/// <param name="child">Child number of the cursor.</param>
	/// <returns>Returns the query of the columns <see cref="ACTUAL_COLUMNS"/> of the cursor in <c>V$SQL_PLAN_STATISTICS_ALL</c>,
	///          ordered by ID.</returns>
	internal static string _GetActualQuery(string sqlId, long child)
	{
		return ("SELECT " + ACTUAL_COLUMNS + " FROM V$SQL_PLAN_STATISTICS_ALL WHERE SQL_ID = " + _Literal(sqlId) + " AND CHILD_NUMBER = " +
				child.ToString(CultureInfo.InvariantCulture) + " ORDER BY ID");
	}


	/// <summary>Gets the warning of a step whose estimated rows differ much from its actual rows.</summary>
	/// <param name="estimated">Estimated rows per start.</param>
	/// <param name="starts">Number of starts.</param>
	/// <param name="actual">Actual rows of all starts.</param>
	/// <returns>Returns the warning, NULL if the rows do not differ much or a value is missing.</returns>
	internal static string? _GetDeviation(long? estimated, long? starts, long? actual)
	{
		if((estimated is not long e) || (starts is not long n) || (actual is not long a) || (n <= 0)) { return null; }

		double total = ((double) e * n);
		double low = Math.Max(Math.Min(total, a), 1), high = Math.Max(total, a);
		if(((high / low) < _DEVIATION_FACTOR) || ((high - Math.Min(total, a)) < _DEVIATION_ROWS)) { return null; }

		return "oracle:plan.deviation".LookUp("The estimated rows differ much from the actual rows: $estimated estimated, $actual actual.",
											  ("estimated", total.ToString("N0", CultureInfo.CurrentCulture)), ("actual", a.ToString("N0", CultureInfo.CurrentCulture)));
	}


	/// <summary>Gets the statement that deletes the rows of a plan.</summary>
	/// <param name="id">Statement ID.</param>
	/// <returns>Returns the statement.</returns>
	internal static string _GetDelete(string id)
	{
		return ("DELETE FROM " + PLAN_TABLE + " WHERE STATEMENT_ID = " + _Literal(id));
	}


	/// <summary>Gets the statement that explains a statement into the plan table.</summary>
	/// <param name="id">Statement ID.</param>
	/// <param name="text">Text of the statement.</param>
	/// <returns>Returns the statement.</returns>
	internal static string _GetExplain(string id, string text)
	{
		return ("EXPLAIN PLAN SET STATEMENT_ID = " + _Literal(id) + " INTO " + PLAN_TABLE + " FOR " + text);
	}


	/// <summary>Builds a plan from the rows of a plan table.</summary>
	/// <param name="rows">Rows of the columns <see cref="COLUMNS"/>, ordered by ID; for actual plans, of the columns
	///                    <see cref="ACTUAL_COLUMNS"/>.</param>
	/// <param name="schema">Current schema; the names of its objects are not qualified. NULL to qualify all names.</param>
	/// <param name="sqlId">SQL ID of the cursor for actual plans, NULL for plans from a plan table.</param>
	/// <returns>Returns the top nodes; usually one.</returns>
	internal static List<SqlPlanNode> _Build(IReadOnlyList<object?[]> rows, string? schema, string? sqlId = null)
	{
		Dictionary<int, object?[]> byId = [];
		foreach(object?[] i in rows)
		{
			if(_Int(i[0]) is int id) { byId[id] = i; }
		}

		XElement? xml = null;
		foreach(object?[] i in rows)
		{
			if((i[16] is string text) && (text.Length > 0))
			{
				try { xml = XElement.Parse(text); } catch(Exception) {}
				if(xml is not null) { break; }
			}
		}

		Dictionary<int, int?> parents = byId.ToDictionary(m => m.Key, m => _Int(m.Value[1]));
		if(xml?.Element("display_map") is XElement map)
		{
			Dictionary<int, int> displayed = new() { [0] = 0 };
			HashSet<int> skipped = [];
			foreach(XElement i in map.Elements("row"))
			{
				if((_Attribute(i, "op") is not int op) || (_Attribute(i, "dis") is not int dis)) { continue; }
				if(_Attribute(i, "skp") == 1) { skipped.Add(op); } else { displayed[dis] = op; }
			}
			foreach(XElement i in map.Elements("row"))
			{
				if((_Attribute(i, "op") is not int op) || skipped.Contains(op) || (!parents.ContainsKey(op))) { continue; }
				parents[op] = ((op == 0) ? null : ((_Attribute(i, "par") is int par) && displayed.TryGetValue(par, out int p)) ? p : 0);
			}
			foreach(int i in skipped) { parents.Remove(i); }
		}

		Dictionary<int, List<int>> children = [];
		List<int> top = [];
		foreach(int i in byId.Keys.Order())
		{
			if(!parents.TryGetValue(i, out int? parent)) { continue; }
			if((parent is int p) && parents.ContainsKey(p) && (p != i)) { (children.TryGetValue(p, out List<int>? list) ? list : (children[p] = [])).Add(i); }
			else { top.Add(i); }
		}

		return top.Select(m => _Node(m, byId, children, schema, ((m == top[0]) ? xml : null), ((m == top[0]) ? sqlId : null), 0)).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a text as SQL literal.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the literal.</returns>
	private static string _Literal(string text)
	{
		return ("'" + text.Replace("'", "''", StringComparison.Ordinal) + "'");
	}


	/// <summary>Gets a value as integer.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the integer, NULL for NULL.</returns>
	private static int? _Int(object? value)
	{
		return ((value is null) ? null : Convert.ToInt32(value, CultureInfo.InvariantCulture));
	}


	/// <summary>Gets a value as long integer.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the integer, NULL for NULL.</returns>
	private static long? _Long(object? value)
	{
		return ((value is null) ? null : Convert.ToInt64(value, CultureInfo.InvariantCulture));
	}


	/// <summary>Gets an integer attribute of an element.</summary>
	/// <param name="element">Element.</param>
	/// <param name="name">Name of the attribute.</param>
	/// <returns>Returns the integer, NULL if the element has no such attribute.</returns>
	private static int? _Attribute(XElement element, string name)
	{
		return (int.TryParse(element.Attribute(name)?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rval) ? rval : null);
	}


	/// <summary>Gets the properties of the plan from <c>OTHER_XML</c>.</summary>
	/// <param name="xml">Content of <c>OTHER_XML</c>.</param>
	/// <returns>Returns the plan hash value, the dynamic sampling and if the plan is adaptive.</returns>
	private static IEnumerable<KeyValuePair<string, object?>> _GetPlanProperties(XElement xml)
	{
		foreach(XElement i in xml.Elements("info"))
		{
			string value = i.Value;
			switch(i.Attribute("type")?.Value)
			{
				case "plan_hash":
					yield return new("Plan hash value", (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long hash) ? hash : value));
					break;
				case "adaptive_plan":
					yield return new("Adaptive plan", (value == "yes"));
					break;
				case "dynamic_sampling":
					yield return new("Dynamic sampling", (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int level) ? level : value));
					break;
				case "sql_profile":
					yield return new("SQL profile", value);
					break;
				case "sql_patch":
					yield return new("SQL patch", value);
					break;
				case "baseline":
					yield return new("SQL plan baseline", value);
					break;
			}
		}
	}


	/// <summary>Builds a node.</summary>
	/// <param name="id">ID of the operation.</param>
	/// <param name="rows">Rows by ID.</param>
	/// <param name="children">IDs of the children by ID.</param>
	/// <param name="schema">Current schema.</param>
	/// <param name="xml">Content of <c>OTHER_XML</c> for the top node, otherwise NULL.</param>
	/// <param name="sqlId">SQL ID of the cursor for the top node of actual plans, otherwise NULL.</param>
	/// <param name="depth">Depth of the node.</param>
	/// <returns>Returns the node.</returns>
	private static SqlPlanNode _Node(int id, Dictionary<int, object?[]> rows, Dictionary<int, List<int>> children, string? schema, XElement? xml, string? sqlId, int depth)
	{
		object?[] row = rows[id];
		string text = string.Join(' ', new[] { row[2] as string, row[3] as string }.Where(m => !string.IsNullOrWhiteSpace(m)));
		if(row[5] is string name && (name.Length > 0))
		{
			string owner = ((row[4] as string) ?? string.Empty);
			text += " on " + (((owner.Length == 0) || string.Equals(owner, schema, StringComparison.Ordinal)) ? name : (owner + "." + name));
		}

		List<KeyValuePair<string, object?>> properties = [];
		void add(string key, object? value)
		{
			if((value is not null) && (value is not string { Length: 0 })) { properties.Add(new(key, value)); }
		}

		add("Id", id);
		if(xml is not null) { add("Optimizer", row[7]); }
		add("Cost", _Long(row[8]));
		add("Rows", _Long(row[9]));

		string? warning = null;
		if(row.Length > 21)
		{
			long? starts = _Long(row[17]), actual = _Long(row[18]);
			add("Starts", starts);
			add("Actual rows", actual);
			add("Actual time (ms)", ((_Long(row[19]) is long us) ? Math.Round(us / 1000m, 3) : null));
			add("Buffers", _Long(row[20]));
			add("Reads", _Long(row[21]));
			warning = _GetDeviation(_Long(row[9]), starts, actual);
		}
		add("Bytes", _Long(row[10]));
		add("Time", _Long(row[11]));
		add("Partition start", row[12]);
		add("Partition stop", row[13]);
		add("Access", row[14]);
		add("Filter", row[15]);
		add("Alias", row[6]);
		if(xml is not null) { properties.AddRange(_GetPlanProperties(xml)); }
		add("SQL ID", sqlId);

		IEnumerable<SqlPlanNode> nodes = (((depth < _MAX_DEPTH) && children.TryGetValue(id, out List<int>? list)) ? list.Select(m => _Node(m, rows, children, schema, null, null, depth + 1)).ToList() : []);
		return new SqlPlanNode(text, nodes, properties, warning);
	}
}
