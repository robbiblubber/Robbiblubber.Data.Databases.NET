namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using Robbiblubber.Localization;



/// <summary>This class builds plans (<see cref="SqlPlan"/>) from the XML plans of SQL Server (<c>SET SHOWPLAN_XML</c> for
///          estimated plans, <c>SET STATISTICS XML</c> for actual plans).</summary>
/// <remarks><para>The top nodes are the statements that have a plan, for example <c>SELECT</c>, with their estimated cost and rows,
///          the optimization level, the degree of parallelism, the memory grant and the hashes of the query and the plan; if a
///          batch has more than one, they also show their text. Their children are the operators of the plan, for example
///          <c>Clustered Index Seek on dbo.orders.PK_orders</c>, with their estimated cost (also as share of the statement), rows,
///          executions, seek predicates and predicates. Procedures that a statement calls and the branches of <c>IF</c> are
///          children of their statement.</para>
///          <para>Actual plans also show, for each operator, the executions, the actual rows, the elapsed and CPU time and the
///          logical and physical reads; the statements show their elapsed and CPU time and the memory they have used.</para>
///          <para>Warnings of the plan (for example a missing join predicate, columns without statistics, a spill to tempdb, a
///          type conversion that affects the plan, a missing index) and operators whose estimated rows (per execution, times
///          the executions) differ by a factor of <see cref="_DEVIATION_FACTOR"/> or more and by at least
///          <see cref="_DEVIATION_ROWS"/> rows from the actual rows are shown as warnings of their node
///          (<see cref="SqlPlanNode.Warning"/>).</para></remarks>
internal static class _SqlServerPlan
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Statement that switches estimated plans on: statements are compiled, not executed.</summary>
	internal const string SHOWPLAN_ON = "SET SHOWPLAN_XML ON";

	/// <summary>Statement that switches estimated plans off.</summary>
	internal const string SHOWPLAN_OFF = "SET SHOWPLAN_XML OFF";

	/// <summary>Statement that switches actual plans on: each executed statement returns its plan after its results.</summary>
	internal const string STATISTICS_ON = "SET STATISTICS XML ON";

	/// <summary>Statement that switches actual plans off.</summary>
	internal const string STATISTICS_OFF = "SET STATISTICS XML OFF";

	/// <summary>Name of the column of the results that hold plans.</summary>
	internal const string PLAN_COLUMN = "Microsoft SQL Server 2005 XML Showplan";

	/// <summary>File extension of plans that SQL Server Management Studio opens.</summary>
	internal const string EXTENSION = ".sqlplan";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum depth of the plan.</summary>
	private const int _MAX_DEPTH = 128;

	/// <summary>Factor by which the estimated and the actual rows of an operator must differ for a warning.</summary>
	private const double _DEVIATION_FACTOR = 10;

	/// <summary>Number of rows by which the estimated and the actual rows of an operator must differ for a warning.</summary>
	private const double _DEVIATION_ROWS = 100;

	/// <summary>Maximum length of the text of a statement in its node.</summary>
	private const int _STATEMENT_LENGTH = 200;

	/// <summary>Elements of operators that are no operators of their own and hold no object.</summary>
	private static readonly HashSet<string> _OperatorData = ["OutputList", "RunTimeInformation", "Warnings", "MemoryFractions", "RunTimePartitionSummary", "InternalInfo"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Namespace of the XML plans.</summary>
	private static readonly XNamespace _Ns = "http://schemas.microsoft.com/sqlserver/2004/07/showplan";

	/// <summary>Column with three or four parts and an alias, for example <c>[db].[dbo].[t].[c] as [x].[c]</c>.</summary>
	private static readonly Regex _AliasedColumn = new(@"(?:\[(?:[^\]]|\]\])*\]\.){2,3}\[(?:[^\]]|\]\])*\] as (\[(?:[^\]]|\]\])*\]\.\[(?:[^\]]|\]\])*\])", RegexOptions.CultureInvariant);

	/// <summary>Column with four parts, for example <c>[db].[dbo].[t].[c]</c>.</summary>
	private static readonly Regex _QualifiedColumn = new(@"(?<![\].])(?:\[(?:[^\]]|\]\])*\]\.){2}(\[(?:[^\]]|\]\])*\]\.\[(?:[^\]]|\]\])*\])(?![.\[])", RegexOptions.CultureInvariant);

	/// <summary>Runs of white space.</summary>
	private static readonly Regex _Space = new(@"\s+", RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if a result holds plans.</summary>
	/// <param name="fieldCount">Number of columns.</param>
	/// <param name="firstName">Name of the first column.</param>
	/// <returns>Returns TRUE if the result is a plan, otherwise returns FALSE.</returns>
	internal static bool _IsPlanResult(int fieldCount, string? firstName)
	{
		return ((fieldCount == 1) && (firstName == PLAN_COLUMN));
	}


	/// <summary>Builds the nodes of a plan.</summary>
	/// <param name="documents">XML plans, in the order the server has returned them.</param>
	/// <param name="database">Database of the connection; objects of other databases are named with their database. NULL to
	///                        name every object with its database.</param>
	/// <returns>Returns the statements that have a plan, with their operators.</returns>
	/// <exception cref="System.Xml.XmlException">Thrown when a document is no XML.</exception>
	internal static IReadOnlyList<SqlPlanNode> _Build(IEnumerable<string> documents, string? database)
	{
		List<XElement> statements = [];
		foreach(string i in documents)
		{
			XDocument doc = XDocument.Parse(i);
			foreach(XElement j in doc.Descendants(_Ns + "Batch").Elements(_Ns + "Statements")) { statements.AddRange(j.Elements().Where(_HasPlan)); }
		}

		bool text = (statements.Count > 1);
		return statements.Select(m => _Statement(m, database, text, 0)).OfType<SqlPlanNode>().ToList();
	}


	/// <summary>Merges XML plans into one document that SQL Server Management Studio opens.</summary>
	/// <param name="documents">XML plans.</param>
	/// <returns>Returns the first plan with the statements of the others added to its batch; NULL if there are none.</returns>
	/// <exception cref="System.Xml.XmlException">Thrown when a document is no XML.</exception>
	internal static string? _Merge(IReadOnlyList<string> documents)
	{
		if(documents.Count == 0) { return null; }

		XDocument rval = XDocument.Parse(documents[0]);
		XElement? target = rval.Descendants(_Ns + "Batch").Elements(_Ns + "Statements").LastOrDefault();
		foreach(string i in documents.Skip(1))
		{
			XDocument doc = XDocument.Parse(i);
			if(target is null)
			{
				rval = doc;
				target = rval.Descendants(_Ns + "Batch").Elements(_Ns + "Statements").LastOrDefault();
				continue;
			}
			foreach(XElement j in doc.Descendants(_Ns + "Batch").Elements(_Ns + "Statements")) { target.Add(j.Elements()); }
		}
		return rval.ToString();
	}


	/// <summary>Gets a name of a plan without brackets.</summary>
	/// <param name="name">Name, for example <c>[dbo]</c>.</param>
	/// <returns>Returns the name, for example <c>dbo</c>; NULL for NULL or empty names.</returns>
	internal static string? _Unquote(string? name)
	{
		if(string.IsNullOrEmpty(name)) { return null; }
		if((name.Length >= 2) && name.StartsWith('[') && name.EndsWith(']')) { return name[1..^1].Replace("]]", "]", StringComparison.Ordinal); }
		return name;
	}


	/// <summary>Gets an expression of a plan in a shorter form: columns are named by their table or alias only.</summary>
	/// <param name="expression">Expression, for example <c>[db].[dbo].[t].[c] as [x].[c]=(1)</c>.</param>
	/// <returns>Returns the expression, for example <c>[x].[c]=(1)</c>.</returns>
	internal static string _Simplify(string expression)
	{
		return _QualifiedColumn.Replace(_AliasedColumn.Replace(expression, "$1"), "$1");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if a statement of a plan has a plan of its own or contains statements that have one.</summary>
	/// <param name="statement">Element of the statement.</param>
	/// <returns>Returns TRUE if the statement has a plan, otherwise returns FALSE.</returns>
	private static bool _HasPlan(XElement statement)
	{
		return statement.Descendants(_Ns + "QueryPlan").Any();
	}


	/// <summary>Gets an attribute as text.</summary>
	/// <param name="element">Element, NULL for none.</param>
	/// <param name="name">Name of the attribute.</param>
	/// <returns>Returns the value, NULL if there is none or it is empty.</returns>
	private static string? _Text(XElement? element, string name)
	{
		string? rval = element?.Attribute(name)?.Value;
		return (string.IsNullOrEmpty(rval) ? null : rval);
	}


	/// <summary>Gets an attribute as number.</summary>
	/// <param name="element">Element, NULL for none.</param>
	/// <param name="name">Name of the attribute.</param>
	/// <returns>Returns the value, NULL if there is none or it is no number.</returns>
	private static double? _Number(XElement? element, string name)
	{
		return (double.TryParse(_Text(element, name), NumberStyles.Float, CultureInfo.InvariantCulture, out double rval) ? rval : null);
	}


	/// <summary>Gets an attribute as integer.</summary>
	/// <param name="element">Element, NULL for none.</param>
	/// <param name="name">Name of the attribute.</param>
	/// <returns>Returns the value, NULL if there is none or it is no integer.</returns>
	private static long? _Integer(XElement? element, string name)
	{
		return (long.TryParse(_Text(element, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out long rval) ? rval : null);
	}


	/// <summary>Rounds a cost to four significant digits.</summary>
	/// <param name="value">Cost.</param>
	/// <returns>Returns the rounded cost, NULL for NULL.</returns>
	private static double? _Cost(double? value)
	{
		if((value is not double v) || (v == 0) || (!double.IsFinite(v))) { return value; }

		int digits = Math.Clamp(3 - (int) Math.Floor(Math.Log10(Math.Abs(v))), 0, 15);
		return Math.Round(v, digits);
	}


	/// <summary>Gets a number of rows as it is shown.</summary>
	/// <param name="value">Number of rows.</param>
	/// <returns>Returns whole numbers as integer, others rounded to two decimals; NULL for NULL.</returns>
	private static object? _Rows(double? value)
	{
		if(value is not double v) { return null; }
		if((Math.Abs(v) < 1e15) && (v == Math.Floor(v))) { return (long) v; }
		return Math.Round(v, 2);
	}


	/// <summary>Gets the text of a statement on one line.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text, at most <see cref="_STATEMENT_LENGTH"/> characters.</returns>
	private static string _OneLine(string text)
	{
		string rval = _Space.Replace(text, " ").Trim();
		return ((rval.Length > _STATEMENT_LENGTH) ? (rval[.._STATEMENT_LENGTH] + "…") : rval);
	}


	/// <summary>Gets the name of an object of a plan.</summary>
	/// <param name="obj">Element of the object.</param>
	/// <param name="database">Database of the connection, NULL to name every object with its database.</param>
	/// <returns>Returns the name, for example <c>dbo.orders.PK_orders</c>; NULL if the object has no table.</returns>
	private static string? _ObjectName(XElement obj, string? database)
	{
		string? table = _Unquote(_Text(obj, "Table"));
		if(table is null) { return null; }

		List<string> parts = [];
		string? db = _Unquote(_Text(obj, "Database"));
		if((db is not null) && (!string.Equals(db, database, StringComparison.OrdinalIgnoreCase))) { parts.Add(db); }
		if(_Unquote(_Text(obj, "Schema")) is string schema) { parts.Add(schema); }
		parts.Add(table);
		if(_Unquote(_Text(obj, "Index")) is string index) { parts.Add(index); }
		return string.Join('.', parts);
	}


	/// <summary>Gets the name of a column of a plan.</summary>
	/// <param name="column">Element of the column (<c>ColumnReference</c>).</param>
	/// <returns>Returns the name with its alias or table, for example <c>o.id</c>.</returns>
	private static string _ColumnName(XElement column)
	{
		string name = (_Unquote(_Text(column, "Column")) ?? string.Empty);
		string? owner = (_Unquote(_Text(column, "Alias")) ?? _Unquote(_Text(column, "Table")));
		return ((owner is null) ? name : (owner + "." + name));
	}


	/// <summary>Gets the operator of a comparison of a seek.</summary>
	/// <param name="scanType">Scan type, for example <c>EQ</c>.</param>
	/// <returns>Returns the operator, for example <c>=</c>.</returns>
	private static string _CompareOperator(string? scanType)
	{
		return scanType switch
		{
			"EQ" => "=",
			"NE" => "<>",
			"LT" => "<",
			"LE" => "<=",
			"GT" => ">",
			"GE" => ">=",
			"IS" => "IS",
			"IS NOT" => "IS NOT",
			_ => (scanType ?? "=")
		};
	}


	/// <summary>Gets the seek predicates of an operator.</summary>
	/// <param name="op">Element of the operator, for example <c>IndexScan</c>.</param>
	/// <returns>Returns the predicates joined by <c>AND</c>, for example <c>o.id = (5)</c>; NULL if there are none.</returns>
	private static string? _SeekPredicates(XElement op)
	{
		List<string> rval = [];
		foreach(XElement i in op.Elements(_Ns + "SeekPredicates").Descendants().Where(m => m.Name.LocalName is "Prefix" or "StartRange" or "EndRange"))
		{
			List<XElement> columns = i.Elements(_Ns + "RangeColumns").Elements(_Ns + "ColumnReference").ToList();
			List<XElement> values = i.Elements(_Ns + "RangeExpressions").Elements(_Ns + "ScalarOperator").ToList();
			string compare = _CompareOperator(_Text(i, "ScanType"));
			for(int j = 0; j < columns.Count; j++)
			{
				string value = ((j < values.Count) ? _Simplify(_Text(values[j], "ScalarString") ?? "?") : "?");
				rval.Add(_ColumnName(columns[j]) + " " + compare + " " + value);
			}
		}
		return ((rval.Count == 0) ? null : string.Join(" AND ", rval));
	}


	/// <summary>Gets the predicates of an operator that are not seeks: filters, residual predicates of joins.</summary>
	/// <param name="op">Element of the operator.</param>
	/// <returns>Returns the predicates joined by <c>AND</c>; NULL if there are none.</returns>
	private static string? _Predicates(XElement op)
	{
		List<string> rval = op.Elements().Where(m => m.Name.LocalName is "Predicate" or "ProbeResidual" or "Residual" or "PassThru")
							  .Select(m => _Text(m.Element(_Ns + "ScalarOperator"), "ScalarString")).OfType<string>().Select(_Simplify).ToList();
		return ((rval.Count == 0) ? null : string.Join(" AND ", rval));
	}


	/// <summary>Gets the warnings of a plan or an operator.</summary>
	/// <param name="warnings">Element of the warnings, NULL for none.</param>
	/// <returns>Returns the texts of the warnings.</returns>
	private static IEnumerable<string> _Warnings(XElement? warnings)
	{
		if(warnings is null) { yield break; }

		if(string.Equals(_Text(warnings, "NoJoinPredicate"), "true", StringComparison.OrdinalIgnoreCase) || (_Text(warnings, "NoJoinPredicate") == "1"))
		{
			yield return "sqlserver:plan.warning.nojoin".LookUp("No join predicate.");
		}
		if(string.Equals(_Text(warnings, "UnmatchedIndexes"), "true", StringComparison.OrdinalIgnoreCase) || (_Text(warnings, "UnmatchedIndexes") == "1"))
		{
			yield return "sqlserver:plan.warning.unmatched".LookUp("A filtered index cannot be used because of parameters.");
		}
		foreach(XElement i in warnings.Elements())
		{
			switch(i.Name.LocalName)
			{
				case "ColumnsWithNoStatistics":
					yield return "sqlserver:plan.warning.nostatistics".LookUp("Columns without statistics: $columns.",
																			  ("columns", string.Join(", ", i.Elements(_Ns + "ColumnReference").Select(_ColumnName))));
					break;
				case "SpillToTempDb":
					yield return "sqlserver:plan.warning.spill".LookUp("Spill to tempdb (level $level).", ("level", (_Text(i, "SpillLevel") ?? "?")));
					break;
				case "SortSpillDetails":
				case "HashSpillDetails":
				case "ExchangeSpillDetails":
					yield return "sqlserver:plan.warning.spilldetails".LookUp("Spill to tempdb: $pages pages written.", ("pages", (_Text(i, "WritesToTempDb") ?? "?")));
					break;
				case "PlanAffectingConvert":
					yield return "sqlserver:plan.warning.convert".LookUp("The conversion $expression may affect the plan ($issue).",
																		 ("expression", _Simplify(_Text(i, "Expression") ?? "?")), ("issue", (_Text(i, "ConvertIssue") ?? "?")));
					break;
				case "MemoryGrantWarning":
					yield return "sqlserver:plan.warning.memory".LookUp("Memory grant: $kind (requested $requested KB, granted $granted KB, used $used KB).",
																		("kind", (_Text(i, "GrantWarningKind") ?? "?")), ("requested", (_Text(i, "RequestedMemory") ?? "?")),
																		("granted", (_Text(i, "GrantedMemory") ?? "?")), ("used", (_Text(i, "MaxUsedMemory") ?? "?")));
					break;
				case "Wait":
					break;
				default:
					yield return "sqlserver:plan.warning.other".LookUp("Warning of the plan: $name.", ("name", i.Name.LocalName));
					break;
			}
		}
	}


	/// <summary>Gets the missing indexes the optimizer has reported for a statement.</summary>
	/// <param name="plan">Element of the query plan.</param>
	/// <returns>Returns the texts, for example <c>Missing index (impact 87%): dbo.orders (customer_id) INCLUDE (total).</c></returns>
	private static IEnumerable<string> _MissingIndexes(XElement plan)
	{
		foreach(XElement i in plan.Elements(_Ns + "MissingIndexes").Elements(_Ns + "MissingIndexGroup"))
		{
			string impact = (_Number(i, "Impact") is double d) ? Math.Round(d).ToString(CultureInfo.InvariantCulture) : "?";
			foreach(XElement j in i.Elements(_Ns + "MissingIndex"))
			{
				string table = string.Join('.', new[] { _Unquote(_Text(j, "Schema")), _Unquote(_Text(j, "Table")) }.OfType<string>());
				List<string> keys = [], include = [];
				foreach(XElement k in j.Elements(_Ns + "ColumnGroup"))
				{
					List<string> names = k.Elements(_Ns + "Column").Select(m => (_Unquote(_Text(m, "Name")) ?? "?")).ToList();
					if(_Text(k, "Usage") == "INCLUDE") { include.AddRange(names); } else { keys.AddRange(names); }
				}
				yield return "sqlserver:plan.warning.missingindex".LookUp("Missing index (impact $impact%): $table ($keys)$include.", ("impact", impact), ("table", table),
																		  ("keys", string.Join(", ", keys)),
																		  ("include", ((include.Count == 0) ? string.Empty : (" INCLUDE (" + string.Join(", ", include) + ")"))));
			}
		}
	}


	/// <summary>Joins warnings.</summary>
	/// <param name="warnings">Warnings.</param>
	/// <returns>Returns the warnings separated by spaces, NULL if there are none.</returns>
	private static string? _Join(IEnumerable<string?> warnings)
	{
		List<string> list = warnings.OfType<string>().Where(m => m.Length > 0).ToList();
		return ((list.Count == 0) ? null : string.Join(" ", list));
	}


	/// <summary>Builds the node of a statement.</summary>
	/// <param name="statement">Element of the statement.</param>
	/// <param name="database">Database of the connection.</param>
	/// <param name="showText">Determines if the node shows the text of the statement.</param>
	/// <param name="depth">Depth of the node.</param>
	/// <returns>Returns the node, NULL if the statement has no plan.</returns>
	private static SqlPlanNode? _Statement(XElement statement, string? database, bool showText, int depth)
	{
		if((depth > _MAX_DEPTH) || (!_HasPlan(statement))) { return null; }

		string type = (_Text(statement, "StatementType") ?? statement.Name.LocalName);
		if(type == "COND") { type = "IF"; }

		List<SqlPlanNode> children = [];
		List<string?> warnings = [];
		List<KeyValuePair<string, object?>> properties = [];
		void add(string key, object? value)
		{
			if((value is not null) && (value is not string { Length: 0 })) { properties.Add(new(key, value)); }
		}

		if(showText && (_Text(statement, "StatementText") is string text)) { add("Statement", _OneLine(text)); }
		add("Cost", _Cost(_Number(statement, "StatementSubTreeCost")));
		add("Rows", _Rows(_Number(statement, "StatementEstRows")));
		add("Optimization", _Text(statement, "StatementOptmLevel"));
		add("Early abort", _Text(statement, "StatementOptmEarlyAbortReason"));

		double cost = (_Number(statement, "StatementSubTreeCost") ?? 0);
		foreach(XElement i in statement.Elements(_Ns + "QueryPlan").Concat(statement.Elements(_Ns + "CursorPlan").Descendants(_Ns + "QueryPlan"))
									   .Concat(statement.Elements(_Ns + "Condition").Elements(_Ns + "QueryPlan")))
		{
			add("Degree of parallelism", _Integer(i, "DegreeOfParallelism"));
			add("Non-parallel plan", _Text(i, "NonParallelPlanReason"));
			add("Compile time (ms)", _Integer(i, "CompileTime"));
			XElement? memory = i.Element(_Ns + "MemoryGrantInfo");
			if((_Integer(memory, "GrantedMemory") ?? 0) > 0)
			{
				add("Memory grant (KB)", _Integer(memory, "GrantedMemory"));
				add("Memory used (KB)", _Integer(memory, "MaxUsedMemory"));
			}
			XElement? time = i.Element(_Ns + "QueryTimeStats");
			add("Elapsed time (ms)", _Integer(time, "ElapsedTime"));
			add("CPU time (ms)", _Integer(time, "CpuTime"));
			warnings.AddRange(_Warnings(i.Element(_Ns + "Warnings")));
			warnings.AddRange(_MissingIndexes(i));

			foreach(XElement j in i.Elements(_Ns + "RelOp")) { children.Add(_Operator(j, database, cost, depth + 1)); }
		}

		foreach(XElement i in statement.Elements(_Ns + "StoredProc").Elements(_Ns + "Statements").Elements())
		{
			if(_Statement(i, database, true, depth + 1) is SqlPlanNode node) { children.Add(node); }
		}
		foreach(XElement i in statement.Elements().Where(m => m.Name.LocalName is "Then" or "Else"))
		{
			List<SqlPlanNode> branch = i.Elements(_Ns + "Statements").Elements().Select(m => _Statement(m, database, true, depth + 2)).OfType<SqlPlanNode>().ToList();
			if(branch.Count > 0) { children.Add(new SqlPlanNode(i.Name.LocalName.ToUpperInvariant(), branch)); }
		}

		add("Cardinality model", _Integer(statement, "CardinalityEstimationModelVersion"));
		add("Query hash", _Text(statement, "QueryHash"));
		add("Plan hash", _Text(statement, "QueryPlanHash"));
		return new SqlPlanNode(type, children, properties, _Join(warnings));
	}


	/// <summary>Gets the operators directly below an operator.</summary>
	/// <param name="element">Element of the operator or one of its elements.</param>
	/// <returns>Returns the elements of the operators, in document order.</returns>
	private static IEnumerable<XElement> _ChildOperators(XElement element)
	{
		foreach(XElement i in element.Elements())
		{
			if(i.Name == (_Ns + "RelOp")) { yield return i; }
			else
			{
				foreach(XElement j in _ChildOperators(i)) { yield return j; }
			}
		}
	}


	/// <summary>Builds the node of an operator.</summary>
	/// <param name="relOp">Element of the operator (<c>RelOp</c>).</param>
	/// <param name="database">Database of the connection.</param>
	/// <param name="statementCost">Estimated cost of the statement, 0 if not known.</param>
	/// <param name="depth">Depth of the node.</param>
	/// <returns>Returns the node.</returns>
	private static SqlPlanNode _Operator(XElement relOp, string? database, double statementCost, int depth)
	{
		string physical = (_Text(relOp, "PhysicalOp") ?? "?"), logical = (_Text(relOp, "LogicalOp") ?? physical);
		string text = (((logical == physical) || (logical.Length == 0)) ? physical : (physical + " (" + logical + ")"));

		XElement? op = relOp.Elements().FirstOrDefault(m => (m.Name != (_Ns + "RelOp")) && (!_OperatorData.Contains(m.Name.LocalName)));
		XElement? obj = op?.Elements(_Ns + "Object").FirstOrDefault();
		if((obj is not null) && (_ObjectName(obj, database) is string name)) { text += " on " + name; }

		List<XElement> operators = ((depth < _MAX_DEPTH) ? _ChildOperators(relOp).ToList() : []);
		List<KeyValuePair<string, object?>> properties = [];
		void add(string key, object? value)
		{
			if((value is not null) && (value is not string { Length: 0 })) { properties.Add(new(key, value)); }
		}

		double? subtree = _Number(relOp, "EstimatedTotalSubtreeCost");
		add("Id", _Integer(relOp, "NodeId"));
		add("Cost", _Cost(subtree));
		if((subtree is double total) && (statementCost > 0))
		{
			double own = Math.Max(0, total - operators.Sum(m => (_Number(m, "EstimatedTotalSubtreeCost") ?? 0)));
			add("Cost %", (int) Math.Round(Math.Min(100, own * 100 / statementCost)));
		}
		double? rows = _Number(relOp, "EstimateRows");
		add("Rows", _Rows(rows));
		double executions = (1 + (_Number(relOp, "EstimateRebinds") ?? 0) + (_Number(relOp, "EstimateRewinds") ?? 0));
		if(executions > 1) { add("Estimated executions", _Rows(executions)); }

		string? deviation = null;
		List<XElement> threads = relOp.Elements(_Ns + "RunTimeInformation").Elements(_Ns + "RunTimeCountersPerThread").ToList();
		if(threads.Count > 0)
		{
			long sum(string attribute) { return threads.Sum(m => (_Integer(m, attribute) ?? 0)); }
			bool has(string attribute) { return threads.Any(m => m.Attribute(attribute) is not null); }

			long actualExecutions = sum("ActualExecutions"), actualRows = sum("ActualRows");
			add("Executions", actualExecutions);
			add("Actual rows", actualRows);
			if(has("ActualElapsedms")) { add("Actual time (ms)", threads.Max(m => (_Integer(m, "ActualElapsedms") ?? 0))); }
			if(has("ActualCPUms")) { add("CPU time (ms)", sum("ActualCPUms")); }
			if(has("ActualLogicalReads")) { add("Logical reads", sum("ActualLogicalReads")); }
			if(has("ActualPhysicalReads")) { add("Physical reads", sum("ActualPhysicalReads")); }

			if((rows is double estimate) && (actualExecutions > 0))
			{
				double expected = (estimate * actualExecutions);
				double low = Math.Max(1, Math.Min(expected, actualRows)), high = Math.Max(expected, actualRows);
				if(((high / low) >= _DEVIATION_FACTOR) && ((high - low) >= _DEVIATION_ROWS))
				{
					deviation = "sqlserver:plan.deviation".LookUp("The estimated rows differ much from the actual rows: $estimated estimated, $actual actual.",
																  ("estimated", Math.Round(expected).ToString(CultureInfo.InvariantCulture)),
																  ("actual", actualRows.ToString(CultureInfo.InvariantCulture)));
				}
			}
		}

		if(op is not null)
		{
			add("Seek", _SeekPredicates(op));
			add("Predicate", _Predicates(op));
		}
		if((obj is not null) && (_Unquote(_Text(obj, "Alias")) is string alias) && (alias != _Unquote(_Text(obj, "Table")))) { add("Alias", alias); }
		if(_Text(relOp, "EstimatedExecutionMode") == "Batch") { add("Execution mode", "Batch"); }
		if((_Text(relOp, "Parallel") is "1" or "true")) { add("Parallel", true); }

		List<SqlPlanNode> children = operators.Select(m => _Operator(m, database, statementCost, depth + 1)).ToList();
		return new SqlPlanNode(text, children, properties, _Join(_Warnings(relOp.Element(_Ns + "Warnings")).Append(deviation)));
	}
}
