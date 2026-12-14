namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Collections.Concurrent;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.RegularExpressions;

using Npgsql;
using NpgsqlTypes;

using Robbiblubber.Localization;



/// <summary>This class implements the SQL interpreter for PostgreSQL.</summary>
/// <remarks><para>Server messages (<c>RAISE NOTICE</c>, warnings) are returned as <see cref="SqlMessage"/> as soon as they arrive,
///          between the results of their statement. Errors report the position the server names, and their hint and context
///          follow as messages.</para>
///          <para>In an open transaction, the interpreter sets a savepoint before each statement and rolls back to it if the
///          statement fails (<see cref="StatementSavepoints"/>), so the transaction can go on after an error; the client command
///          <c>/savepoints [on|off]</c> shows or switches this.</para>
///          <para>Statements are explained with <c>EXPLAIN (FORMAT JSON)</c>, which does not execute them; statements without a plan,
///          for example <c>CREATE TABLE</c>, return an empty plan.</para>
///          <para>A typed <c>EXPLAIN</c> of a query (<c>SELECT</c>, <c>VALUES</c>, <c>TABLE</c> or <c>WITH</c> without data changes)
///          returns the data of the query and its plan: the query is executed, then explained with <c>FORMAT JSON</c> and the
///          options typed, for example <c>ANALYZE</c>. With <c>FORMAT</c>, and for other statements, the output of the server is
///          returned as rows.</para></remarks>
public class PostgreSqlInterpreter: SqlInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the savepoint before a statement.</summary>
	private const string _STATEMENT_SAVEPOINT = "databases_statement";

	/// <summary>Name of the savepoint that protects explained statements.</summary>
	private const string _EXPLAIN_SAVEPOINT = "databases_explain";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Verbs of the statements that have a plan.</summary>
	private static readonly HashSet<string> _ExplainVerbs = new(["SELECT", "WITH", "VALUES", "TABLE", "INSERT", "UPDATE", "DELETE", "MERGE", "EXECUTE", "DECLARE"],
																 StringComparer.OrdinalIgnoreCase);

	/// <summary>Names of the system columns by their attribute numbers.</summary>
	private static readonly Dictionary<int, string> _SystemColumns = new() { [-1] = "ctid", [-2] = "xmin", [-3] = "cmin", [-4] = "xmax", [-5] = "cmax", [-6] = "tableoid" };

	/// <summary>Pattern of a typed <c>EXPLAIN</c>.</summary>
	private static readonly Regex _ExplainPattern = new(@"\AEXPLAIN\b\s*(?:\((?<options>[^()]*)\)|(?<keywords>(?:\s*\b(?:ANALYZE|ANALYSE|VERBOSE)\b)*))\s*" +
														@"(?<query>(?<verb>[A-Za-z]+)\b.*)\z", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);

	/// <summary>Pattern of the <c>ANALYZE</c> option of <c>EXPLAIN</c>, unless it is switched off.</summary>
	private static readonly Regex _AnalyzePattern = new(@"\bANALY[SZ]E\b(?!\s+(?:FALSE|OFF|0)\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>Pattern of the keywords that change data.</summary>
	private static readonly Regex _ChangePattern = new(@"\b(?:INSERT|UPDATE|DELETE|MERGE)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>Pattern of the CSV format in the options of <c>COPY</c>.</summary>
	private static readonly Regex _CsvPattern = new(@"\bCSV\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>Pattern of the semicolons between server messages in a message of psqlODBC.</summary>
	private static readonly Regex _MessageSplitPattern = new(@";(?=(?:DEBUG|LOG|INFO|NOTICE|WARNING):)", RegexOptions.CultureInvariant);

	/// <summary>Pattern of the severity at the start of a server message in a message of psqlODBC.</summary>
	private static readonly Regex _MessageSeverityPattern = new(@"\A(DEBUG|LOG|INFO|NOTICE|WARNING):\s*", RegexOptions.CultureInvariant);

	/// <summary>Verbs of the queries whose typed <c>EXPLAIN</c> returns their data and their plan.</summary>
	private static readonly HashSet<string> _QueryVerbs = new(["SELECT", "WITH", "VALUES", "TABLE"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Properties of plan nodes that are shown in the text of the node and not as properties.</summary>
	private static readonly HashSet<string> _TextProperties = new(["Node Type", "Plans", "Parent Relationship", "Relation Name", "Schema", "Alias",
																   "Index Name", "Join Type", "Strategy", "Partial Mode", "Operation",
																   "Function Name", "CTE Name", "Subplan Name"], StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if statements in an open transaction are protected by a savepoint.</summary>
	private volatile bool _StatementSavepoints;

	/// <summary>Statement of a typed <c>EXPLAIN</c> whose query is executed instead, with the query and its position in the text;
	///          NULL for none.</summary>
	private (SqlStatement Statement, string Query, int Offset)? _Substitute = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	/// <remarks><see cref="StatementSavepoints"/> is taken from <see cref="PostgreSqlProvider.StatementSavepoints"/>; it is TRUE
	///          for other providers.</remarks>
	/// <exception cref="ArgumentNullException">Thrown when the provider is NULL.</exception>
	public PostgreSqlInterpreter(IDbProvider provider): base(provider)
	{
		_StatementSavepoints = ((provider as PostgreSqlProvider)?.StatementSavepoints ?? true);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of a notification of <c>LISTEN</c>.</summary>
	/// <param name="channel">Channel.</param>
	/// <param name="payload">Payload, empty for none.</param>
	/// <param name="pid">Process ID of the session that sent the notification.</param>
	/// <returns>Returns the text, for example <c>NOTIFY orders: "4711" (PID 12345)</c>.</returns>
	internal static string _GetNotificationText(string channel, string payload, int pid)
	{
		return (string.IsNullOrEmpty(payload) ? "postgresql:notification.empty".LookUp("NOTIFY $channel (PID $pid)", ("channel", channel), ("pid", pid))
											  : "postgresql:notification.text".LookUp("NOTIFY $channel: \"$payload\" (PID $pid)", ("channel", channel), ("payload", payload), ("pid", pid)));
	}


	/// <summary>Gets the severity of a server message.</summary>
	/// <param name="severity">Severity of the server, for example <c>NOTICE</c>.</param>
	/// <returns>Returns the severity.</returns>
	internal static SqlMessageSeverity _GetSeverity(string? severity)
	{
		return (severity?.ToUpperInvariant() switch
		{
			"WARNING" => SqlMessageSeverity.WARNING,
			"NOTICE" => SqlMessageSeverity.NOTICE,
			_ => SqlMessageSeverity.INFO
		});
	}


	/// <summary>Puts an <c>UPDATE</c> or <c>DELETE</c> with <c>RETURNING</c> into a query of a common table expression.</summary>
	/// <param name="sql">Text of the statement.</param>
	/// <returns>Returns <c>WITH rqoon_returning AS (…) SELECT * FROM rqoon_returning</c> for such a statement, otherwise the text as
	///          it is.</returns>
	/// <remarks>psqlODBC fails with <c>24000</c> (invalid cursor state) when an <c>UPDATE</c> or <c>DELETE</c> with <c>RETURNING</c>
	///          affects no row, so a changed row could not be told from an error. The query of the expression returns the same rows
	///          and no rows without error. Only used without Npgsql.</remarks>
	internal string _WrapReturning(string sql)
	{
		SqlToken[] tokens = Language.Tokenize(sql).Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).ToArray();
		if((tokens.Length == 0) || !(tokens[0].GetText(sql).ToUpperInvariant() is "UPDATE" or "DELETE")) { return sql; }

		int depth = 0;
		bool returning = false;
		foreach(SqlToken i in tokens)
		{
			string text = i.GetText(sql);
			if(i.Kind == SqlTokenKind.OPERATOR)
			{
				if(text == "(") { depth++; }
				else if(text == ")") { depth--; }
			}
			else if((depth == 0) && (i.Kind is SqlTokenKind.KEYWORD or SqlTokenKind.IDENTIFIER) && text.Equals("RETURNING", StringComparison.OrdinalIgnoreCase))
			{
				returning = true;
			}
		}
		if(!returning) { return sql; }

		return ("WITH rqoon_returning AS (" + sql.Trim().TrimEnd(';').TrimEnd() + ") SELECT * FROM rqoon_returning");
	}


	/// <summary>Reads the server messages from the text of a message of a driver that does not know them, such as psqlODBC.</summary>
	/// <param name="text">Text, for example <c>NOTICE: a;WARNING: b\nDETAIL: c</c>: psqlODBC joins the messages with semicolons
	///          and puts detail and hint on lines of their own.</param>
	/// <returns>Returns the severity and the text with detail and hint of each message; a text without severity is one message of
	///          the severity <see cref="SqlMessageSeverity.INFO"/>.</returns>
	internal static IEnumerable<(SqlMessageSeverity Severity, string Text)> _ParseMessages(string text)
	{
		foreach(string i in _MessageSplitPattern.Split(text))
		{
			string item = i.Trim();
			if(item.Length == 0) { continue; }

			Match m = _MessageSeverityPattern.Match(item);
			string severity = (m.Success ? m.Groups[1].Value : "INFO");
			string body = (m.Success ? item[m.Length..] : item);

			string? detail = null, hint = null;
			List<string> lines = [];
			foreach(string j in body.Split('\n'))
			{
				string line = j.TrimEnd('\r');
				if(line.StartsWith("DETAIL:", StringComparison.Ordinal)) { detail = line["DETAIL:".Length..].Trim(); }
				else if(line.StartsWith("HINT:", StringComparison.Ordinal)) { hint = line["HINT:".Length..].Trim(); }
				else { lines.Add(line); }
			}
			yield return (_GetSeverity(severity), _GetMessageText(string.Join(Environment.NewLine, lines).Trim(), detail, hint));
		}
	}


	/// <summary>Gets the text of a server message with its detail and hint.</summary>
	/// <param name="text">Text.</param>
	/// <param name="detail">Detail, NULL if there is none.</param>
	/// <param name="hint">Hint, NULL if there is none.</param>
	/// <returns>Returns the text.</returns>
	internal static string _GetMessageText(string text, string? detail, string? hint)
	{
		string rval = text;
		if(!string.IsNullOrWhiteSpace(detail)) { rval += Environment.NewLine + "postgresql:message.detail".LookUp("Detail: $text", ("text", detail)); }
		if(!string.IsNullOrWhiteSpace(hint)) { rval += Environment.NewLine + "postgresql:message.hint".LookUp("Hint: $text", ("text", hint)); }
		return rval;
	}


	/// <summary>Gets the position of an error in a statement.</summary>
	/// <param name="text">Text of the statement.</param>
	/// <param name="position">Position the server reports, counted from 1 in the text sent; 0 if there is none.</param>
	/// <param name="references">Bind variables of the statement, which have been sent as <c>$1</c>, <c>$2</c> and so on.</param>
	/// <returns>Returns the position in the text, counted from 0; NULL if the position is unknown or outside the text.</returns>
	/// <remarks>Npgsql replaces bind variables with positional parameters, numbered in the order of the first use of each name;
	///          the position is moved back by the difference of the lengths before it.</remarks>
	internal static int? _MapErrorPosition(string text, int position, IReadOnlyList<SqlBindReference> references)
	{
		if(position <= 0) { return null; }

		int rval = position - 1;
		Dictionary<string, int> numbers = new(StringComparer.Ordinal);
		int sent = 0;
		foreach(SqlBindReference i in references.OrderBy(m => m.Start))
		{
			if(!numbers.TryGetValue(i.Text, out int n)) { numbers[i.Text] = n = (numbers.Count + 1); }

			int replaced = ("$" + n.ToString(CultureInfo.InvariantCulture)).Length;
			int start = i.Start + sent;
			if(start >= rval) { break; }
			if(start + replaced > rval) { rval = start; break; }

			sent += (replaced - i.Text.Length);
		}
		rval -= sent;
		return (((rval >= 0) && (rval <= text.Length)) ? rval : null);
	}


	/// <summary>Gets the query of a typed <c>EXPLAIN</c> that returns its data and its plan.</summary>
	/// <param name="text">Text of the statement.</param>
	/// <returns>Returns the options for <c>EXPLAIN</c>, beginning with <c>FORMAT JSON</c>, the position of the query in the text
	///          and the query; NULL if the statement is not an <c>EXPLAIN</c> of a query, changes data or names a format.</returns>
	internal static (string Options, int Offset, string Query)? _GetExplainedQuery(string text)
	{
		Match m = _ExplainPattern.Match(text);
		if(!m.Success) { return null; }

		string query = m.Groups["query"].Value;
		string verb = m.Groups["verb"].Value;
		if(!_QueryVerbs.Contains(verb)) { return null; }
		if(verb.Equals("WITH", StringComparison.OrdinalIgnoreCase) && _ChangePattern.IsMatch(query)) { return null; }

		string options;
		if(m.Groups["options"].Success)
		{
			options = m.Groups["options"].Value.Trim();
			if(Regex.IsMatch(options, @"\bFORMAT\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) { return null; }
		}
		else
		{
			options = string.Join(", ", m.Groups["keywords"].Value.Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries)
															  .Select(k => (k.Equals("ANALYSE", StringComparison.OrdinalIgnoreCase) ? "ANALYZE" : k.ToUpperInvariant())));
		}

		return (((options.Length == 0) ? "FORMAT JSON" : ("FORMAT JSON, " + options)), m.Groups["query"].Index, query);
	}


	/// <summary>Builds a plan node from a node of <c>EXPLAIN (FORMAT JSON)</c>.</summary>
	/// <param name="node">Node.</param>
	/// <param name="depth">Depth of the node.</param>
	/// <param name="extra">Further properties, for example the planning and execution time of the statement; NULL for none.</param>
	/// <returns>Returns the plan node.</returns>
	internal static SqlPlanNode _BuildPlanNode(JsonElement node, int depth = 0, IEnumerable<KeyValuePair<string, object?>>? extra = null)
	{
		string text = _GetString(node, "Node Type") ?? "?";

		if(_GetString(node, "Strategy") is string strategy && (text == "Aggregate")) { text = strategy switch { "Hashed" => "HashAggregate", "Sorted" => "GroupAggregate", _ => text }; }
		if(_GetString(node, "Partial Mode") is string partial && (partial != "Simple")) { text = partial + " " + text; }
		if(_GetString(node, "Operation") is string operation && (text == "ModifyTable")) { text = operation; }
		if(_GetString(node, "Join Type") is string join && (join != "Inner")) { text += " (" + join + ")"; }
		if(_GetString(node, "Index Name") is string index) { text += " using " + index; }

		string? relation = (_GetString(node, "Relation Name") ?? _GetString(node, "Function Name") ?? _GetString(node, "CTE Name"));
		if(relation is not null)
		{
			if(_GetString(node, "Schema") is string schema) { relation = schema + "." + relation; }
			text += " on " + relation;
			if((_GetString(node, "Alias") is string alias) && (alias != _GetString(node, "Relation Name"))) { text += " " + alias; }
		}
		if(_GetString(node, "Subplan Name") is string subplan) { text = subplan + ": " + text; }

		List<KeyValuePair<string, object?>> properties = [];
		foreach(JsonProperty i in node.EnumerateObject())
		{
			if(_TextProperties.Contains(i.Name)) { continue; }
			properties.Add(new(i.Name, _GetValue(i.Value)));
		}
		if(extra is not null) { properties.AddRange(extra); }

		IEnumerable<SqlPlanNode> children = (((depth < 64) && node.TryGetProperty("Plans", out JsonElement plans) && (plans.ValueKind == JsonValueKind.Array))
											 ? plans.EnumerateArray().Select(m => _BuildPlanNode(m, depth + 1)).ToList() : []);
		return new SqlPlanNode(text, children, properties);
	}


	/// <summary>Builds the plan from the output of <c>EXPLAIN (FORMAT JSON)</c>.</summary>
	/// <param name="json">Output.</param>
	/// <returns>Returns the nodes at the top level; the values beside the plan, for example <c>Planning Time</c>,
	///          <c>Execution Time</c> and <c>Settings</c>, are properties of the top node.</returns>
	internal static List<SqlPlanNode> _BuildPlan(string json)
	{
		using JsonDocument doc = JsonDocument.Parse(json);
		List<SqlPlanNode> rval = [];

		foreach(JsonElement i in ((doc.RootElement.ValueKind == JsonValueKind.Array) ? doc.RootElement.EnumerateArray().ToArray() : [doc.RootElement]))
		{
			if(i.ValueKind != JsonValueKind.Object) { continue; }
			if(i.TryGetProperty("Plan", out JsonElement plan))
			{
				rval.Add(_BuildPlanNode(plan, 0, i.EnumerateObject().Where(m => m.Name != "Plan").Select(m => new KeyValuePair<string, object?>(m.Name, _GetValue(m.Value))).ToList()));
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a string property of a JSON object.</summary>
	/// <param name="element">Object.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the string, NULL if the object has no such string property.</returns>
	private static string? _GetString(JsonElement element, string name)
	{
		return ((element.TryGetProperty(name, out JsonElement rval) && (rval.ValueKind == JsonValueKind.String)) ? rval.GetString() : null);
	}


	/// <summary>Gets the value of a JSON element.</summary>
	/// <param name="element">Element.</param>
	/// <returns>Returns a string, number, boolean or NULL; arrays and objects are returned as their JSON text.</returns>
	private static object? _GetValue(JsonElement element)
	{
		switch(element.ValueKind)
		{
			case JsonValueKind.String:
				return element.GetString();
			case JsonValueKind.Number:
				return (element.TryGetInt64(out long l) ? l : element.GetDouble());
			case JsonValueKind.True:
				return true;
			case JsonValueKind.False:
				return false;
			case JsonValueKind.Null:
			case JsonValueKind.Undefined:
				return null;
			case JsonValueKind.Array:
				return string.Join(", ", element.EnumerateArray().Select(m => Convert.ToString(_GetValue(m), CultureInfo.InvariantCulture)));
		}
		return element.GetRawText();
	}


	/// <summary>Gets the messages for the hint and context of an error.</summary>
	/// <remarks>The detail is part of the message of the error already.</remarks>
	/// <param name="statement">Statement.</param>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns the messages.</returns>
	private static IEnumerable<SqlMessage> _GetErrorMessages(SqlStatement statement, Exception exception)
	{
		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			if(i is not PostgresException e) { continue; }

			if(!string.IsNullOrWhiteSpace(e.Hint)) { yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "postgresql:message.hint".LookUp("Hint: $text", ("text", e.Hint))); }
			if(!string.IsNullOrWhiteSpace(e.Where)) { yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "postgresql:message.where".LookUp("Context: $text", ("text", e.Where))); }
			yield break;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a statement without results in the open transaction.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statement has been executed.</returns>
	private async Task _ExecuteAsync(string sql, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = Provider.Connection.CreateCommand();
		cmd.CommandText = sql;
		cmd.Transaction = Provider.Transaction;
		await Task.Run(() => cmd.ExecuteNonQueryAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Executes a statement; a statement <c>COPY … FROM STDIN</c> sends its data to the server, without Npgsql as
	///          <c>INSERT</c> statements (<see cref="_PostgreSqlCopy"/>).</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _RunAsync(SqlStatement statement, SqlExecutionOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		if((Provider.Connection is not NpgsqlConnection) && statement.Verb.Equals("COPY", StringComparison.OrdinalIgnoreCase) &&
		   (PostgreSqlLanguage.Instance._GetCopy(statement.Text) is (string copyCommand, string copyData)))
		{
			(List<string> inserts, int count) = _PostgreSqlCopy._ToInserts(copyCommand, copyData);
			foreach(string i in inserts) { await _ExecuteAsync(i, cancellationToken).ConfigureAwait(false); }

			yield return new SqlRowsAffected(statement, count);
			yield break;
		}
		if((Provider.Connection is NpgsqlConnection connection) && statement.Verb.Equals("COPY", StringComparison.OrdinalIgnoreCase) &&
		   (PostgreSqlLanguage.Instance._GetCopy(statement.Text) is (string command, string data)))
		{
			int rows = await Task.Run(async () =>
			{
				await using(TextWriter writer = await connection.BeginTextImportAsync(command, cancellationToken).ConfigureAwait(false))
				{
					await writer.WriteAsync(data.AsMemory(), cancellationToken).ConfigureAwait(false);
				}
				return (_CsvPattern.IsMatch(command) ? -1 : data.Split('\n').Count(m => m.TrimEnd('\r').Length > 0));
			}, cancellationToken).ConfigureAwait(false);

			yield return new SqlRowsAffected(statement, rows);
			yield break;
		}

		await foreach(SqlResult i in base._ExecuteStatementAsync(statement, options, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			yield return i;
		}
	}


	/// <summary>Executes a statement with savepoint and server messages.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _ExecuteCoreAsync(SqlStatement statement, SqlExecutionOptions options, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		NpgsqlConnection? connection = (Provider.Connection as NpgsqlConnection);
		ConcurrentQueue<SqlMessage> messages = new();
		void collect(object? sender, NpgsqlNoticeEventArgs e)
		{
			messages.Enqueue(new SqlMessage(statement, _GetSeverity(e.Notice.InvariantSeverity), _GetMessageText(e.Notice.MessageText, e.Notice.Detail, e.Notice.Hint)));
		}
		void notify(object? sender, NpgsqlNotificationEventArgs e)
		{
			messages.Enqueue(new SqlMessage(statement, SqlMessageSeverity.INFO, _GetNotificationText(e.Channel, e.Payload, e.PID)));
		}
		IDbConnectionMessages? source = ((connection is null) ? (Provider.Connection as IDbConnectionMessages) : null);
		void received(object? sender, DbConnectionMessageEventArgs e)
		{
			foreach((SqlMessageSeverity Severity, string Text) i in _ParseMessages(e.Text)) { messages.Enqueue(new SqlMessage(statement, i.Severity, i.Text)); }
		}
		PostgreSqlProvider? provider = (Provider as PostgreSqlProvider);

		bool savepoint = (_StatementSavepoints && (Provider.Transaction is not null) && (statement.Kind != SqlStatementKind.TRANSACTION));
		if(savepoint) { await _ExecuteAsync("SAVEPOINT " + _STATEMENT_SAVEPOINT, cancellationToken).ConfigureAwait(false); }

		if(connection is not null)
		{
			connection.Notice += collect;
			connection.Notification += notify;
		}
		if(source is not null) { source.MessageReceived += received; }
		provider?._BeginCollecting();
		ExceptionDispatchInfo? thrown = null;
		bool failed = false;
		try
		{
			await using IAsyncEnumerator<SqlResult> e = _RunAsync(statement, options, cancellationToken).GetAsyncEnumerator(cancellationToken);
			while(true)
			{
				try
				{
					if(!await e.MoveNextAsync().ConfigureAwait(false)) { break; }
				}
				catch(Exception ex)
				{
					thrown = ExceptionDispatchInfo.Capture(ex);
					break;
				}

				while(messages.TryDequeue(out SqlMessage? m)) { yield return m; }
				if(e.Current is SqlError error)
				{
					failed = true;
					foreach(SqlMessage i in _GetErrorMessages(statement, error.Exception)) { yield return i; }
				}
				yield return e.Current;
			}
		}
		finally
		{
			provider?._EndCollecting();
			if(connection is not null)
			{
				connection.Notice -= collect;
				connection.Notification -= notify;
			}
			if(source is not null) { source.MessageReceived -= received; }
			if(savepoint && ((thrown is not null) || failed || cancellationToken.IsCancellationRequested))
			{
				try
				{
					await _ExecuteAsync("ROLLBACK TO SAVEPOINT " + _STATEMENT_SAVEPOINT, CancellationToken.None).ConfigureAwait(false);
					await _ExecuteAsync("RELEASE SAVEPOINT " + _STATEMENT_SAVEPOINT, CancellationToken.None).ConfigureAwait(false);
				}
				catch(Exception) {}
				savepoint = false;
			}
		}

		while(messages.TryDequeue(out SqlMessage? m)) { yield return m; }
		if(thrown is not null)
		{
			foreach(SqlMessage i in _GetErrorMessages(statement, thrown.SourceException)) { yield return i; }
			thrown.Throw();
		}
		if(savepoint) { await _ExecuteAsync("RELEASE SAVEPOINT " + _STATEMENT_SAVEPOINT, cancellationToken).ConfigureAwait(false); }
	}


	/// <summary>Explains a statement with <c>EXPLAIN (FORMAT JSON)</c>.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="sql">Text of the <c>EXPLAIN</c> statement.</param>
	/// <param name="analyze">Determines if the statement is executed (<c>ANALYZE</c>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the plan.</returns>
	/// <remarks>In an open transaction, the statement is explained in a savepoint that is rolled back afterwards; with
	///          <c>ANALYZE</c> and without an open transaction, in a transaction of its own that is rolled back.</remarks>
	private async IAsyncEnumerable<SqlResult> _ExplainCoreAsync(SqlStatement statement, string sql, bool analyze, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		bool savepoint = (Provider.Transaction is not null);
		DbTransaction? own = null;
		string json;

		if(savepoint) { await _ExecuteAsync("SAVEPOINT " + _EXPLAIN_SAVEPOINT, cancellationToken).ConfigureAwait(false); }
		else if(analyze) { own = await Provider.Connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false); }
		try
		{
			await using DbCommand cmd = _CreateCommand(statement);
			cmd.CommandText = sql;
			if(own is not null) { cmd.Transaction = own; }
			_BindVariables(cmd);
			using CancellationTokenRegistration reg = cancellationToken.Register(() =>
			{
				try { _CancelCommand(cmd); } catch(Exception) {}
			});

			json = (string) (await Task.Run(() => cmd.ExecuteScalarAsync(cancellationToken), cancellationToken).ConfigureAwait(false) ?? "[]");
		}
		finally
		{
			if(savepoint)
			{
				try
				{
					await _ExecuteAsync("ROLLBACK TO SAVEPOINT " + _EXPLAIN_SAVEPOINT, CancellationToken.None).ConfigureAwait(false);
					await _ExecuteAsync("RELEASE SAVEPOINT " + _EXPLAIN_SAVEPOINT, CancellationToken.None).ConfigureAwait(false);
				}
				catch(Exception) {}
			}
			if(own is not null)
			{
				try { await own.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch(Exception) {}
				await own.DisposeAsync().ConfigureAwait(false);
			}
		}
		yield return new SqlPlan(statement, _BuildPlan(json));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if statements in an open transaction are protected by a savepoint.</summary>
	/// <remarks><para>After an error, PostgreSQL rejects all further statements of a transaction until it is rolled back. If this
	///          property is TRUE, the interpreter sets a savepoint before each statement in an open transaction, releases it when
	///          the statement has succeeded and rolls back to it when the statement has failed or been cancelled: only the failed
	///          statement is undone, the transaction goes on.</para>
	///          <para>Transaction control statements (including <c>SAVEPOINT</c> and <c>ROLLBACK TO</c>) are not protected.</para></remarks>
	public bool StatementSavepoints
	{
		get { return _StatementSavepoints; }
		set { _StatementSavepoints = value; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlInterpreter                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The columns of results name their base tables and columns, keys and nullability; values of types without a fitting
	///          .NET type, for example <c>numeric</c>, <c>interval</c> or arrays, are read as text (see <see cref="_PostgreSqlCommand"/>).
	///          For a typed <c>EXPLAIN</c> of a query, the command executes the query.</remarks>
	protected override DbCommand _CreateCommand(SqlStatement statement)
	{
		DbCommand rval = base._CreateCommand(statement);
		if((_Substitute is { } s) && ReferenceEquals(s.Statement, statement)) { rval.CommandText = s.Query; }
		if(rval is not NpgsqlCommand) { rval.CommandText = _WrapReturning(rval.CommandText); }

		return new _PostgreSqlCommand(rval);
	}


	/// <inheritdoc/>
	/// <remarks><para>The command reads values like the commands of statements (see <see cref="_PostgreSqlCommand"/>), so the rows
	///          written by an edit and read back with <c>RETURNING</c> have the same values as the result.</para>
	///          <para>Parameters other than byte arrays are sent as text of unknown type (<see cref="NpgsqlDbType.Unknown"/>), in the
	///          invariant culture and ISO format: the server converts them to the type of the column, as it does with a literal. So
	///          values that are read as text, for example <c>numeric</c>, intervals, arrays or <c>ctid</c>, can be written and
	///          compared as they are.</para>
	///          <para>Without Npgsql, arrays are sent as their text, the other values as they are.</para></remarks>
	protected override DbCommand _CreateCommand(string sql, IReadOnlyList<KeyValuePair<string, object?>> parameters)
	{
		DbCommand rval = base._CreateCommand(sql, parameters);
		if(rval is not NpgsqlCommand) { rval.CommandText = _WrapReturning(rval.CommandText); }
		foreach(DbParameter i in rval.Parameters)
		{
			if((i is NpgsqlParameter p) && (p.Value is not (null or DBNull or byte[])))
			{
				p.Value = _PostgreSqlValues._ToText(p.Value);
				p.NpgsqlDbType = NpgsqlDbType.Unknown;
			}
			else if((i is not NpgsqlParameter) && (i.Value is System.Collections.IEnumerable and not (string or byte[]))) { i.Value = _PostgreSqlValues._ToText(i.Value); }
		}
		return new _PostgreSqlCommand(rval);
	}


	/// <inheritdoc/>
	/// <remarks><para>Columns of partitioned tables name their base table and column, which Npgsql does not report (see
	///          <see cref="_PostgreSqlCommand"/>).</para>
	///          <para>System columns, for example <c>ctid</c> and <c>tableoid</c>, name their base table if the result has another
	///          column of that table; so the <c>ctid</c> can be the key of a table without primary key.</para>
	///          <para>Drivers such as psqlODBC name the base table of system columns, but not always the column; it is taken from
	///          the name of the result column.</para></remarks>
	protected override IReadOnlyList<SqlColumn> _GetColumns(DbDataReader reader, string commandText)
	{
		IReadOnlyList<SqlColumn> rval = base._GetColumns(reader, commandText);
		if(rval.Any(m => (m.BaseTableName is not null) && (m.BaseColumn is null) && _SystemColumns.ContainsValue(m.Name)))
		{
			rval = rval.Select(m => ((m.BaseTableName is not null) && (m.BaseColumn is null) && _SystemColumns.ContainsValue(m.Name))
									? new SqlColumn(m.Ordinal, m.Name, m.DataTypeName, m.Type, m.BaseTable, m.Name, m.BaseSchemaName, m.BaseTableName, false, false, false)
									: m).ToArray();
		}
		if((!rval.Any(m => m.BaseTableName is null)) || (_PostgreSqlCommand._GetFields(reader) is not IReadOnlyList<_PostgreSqlCommand._Field> fields)) { return rval; }

		SqlColumn[] columns = [.. rval];
		for(int i = 0; i < columns.Length; i++)
		{
			SqlColumn c = columns[i];
			if((c.BaseTableName is not null) || (fields[i].Table is not string table)) { continue; }
			columns[i] = new SqlColumn(c.Ordinal, c.Name, c.DataTypeName, c.Type, Language.QuoteQualifiedName(fields[i].Schema!, table), fields[i].Column, fields[i].Schema, table,
									   false, null, null);
		}
		for(int i = 0; i < columns.Length; i++)
		{
			SqlColumn c = columns[i];
			if((c.BaseTableName is not null) || (fields[i].TableOid == 0) || (!_SystemColumns.TryGetValue(fields[i].AttributeNumber, out string? name))) { continue; }

			int j = Enumerable.Range(0, columns.Length).FirstOrDefault(m => (fields[m].TableOid == fields[i].TableOid) && (columns[m].BaseTableName is not null), -1);
			if(j < 0) { continue; }
			columns[i] = new SqlColumn(c.Ordinal, c.Name, c.DataTypeName, c.Type, columns[j].BaseTable, name, columns[j].BaseSchemaName, columns[j].BaseTableName, false, false, false);
		}
		return columns;
	}


	/// <inheritdoc/>
	/// <remarks>Identities that are always generated (<c>GENERATED ALWAYS AS IDENTITY</c>) and generated columns cannot be edited
	///          (<see cref="SqlEditRestriction.GENERATED"/>); the server sets their values, which are read back with
	///          <c>RETURNING</c>.</remarks>
	public override async Task<SqlEditTarget> GetEditTargetAsync(SqlTable table, SqlCatalogCache catalog, CancellationToken cancellationToken = default)
	{
		SqlEditTarget rval = await base.GetEditTargetAsync(table, catalog, cancellationToken).ConfigureAwait(false);
		SqlEditColumn[]? columns = null;

		foreach(SqlEditTable i in rval.Tables)
		{
			HashSet<string> generated = (await i.Item.GetColumnsAsync(cancellationToken).ConfigureAwait(false)).OfType<PostgreSqlColumnItem>()
										.Where(m => (m.Identity == "a") || (m.Generated.Length > 0)).Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
			for(int j = 0; j < rval.Columns.Count; j++)
			{
				SqlEditColumn c = rval.Columns[j];
				if((!ReferenceEquals(c.Table, i)) || (c.Restriction != SqlEditRestriction.NONE) || (c.BaseColumn is null) || (!generated.Contains(c.BaseColumn))) { continue; }

				columns ??= [.. rval.Columns];
				columns[j] = new SqlEditColumn(c.Column, i, SqlEditRestriction.GENERATED);
			}
		}
		return ((columns is null) ? rval : new SqlEditTarget(table, columns));
	}


	/// <inheritdoc/>
	/// <remarks>Returns a <see cref="PostgreSqlBulkInsert"/>, which sends the rows with <c>COPY</c>.</remarks>
	protected override SqlBulkInsert _CreateBulkInsert(string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction)
	{
		return new PostgreSqlBulkInsert(this, table, columns, options, ownsTransaction);
	}


	/// <inheritdoc/>
	/// <remarks>Adds <c>/savepoints [on|off]</c>.</remarks>
	protected override IReadOnlyList<ISqlClientCommand> _CreateClientCommands()
	{
		return [.. base._CreateClientCommands(), new _SavepointsCommand(Language.ClientCommandPrefix)];
	}


	/// <inheritdoc/>
	/// <remarks><para>Server messages are returned as <see cref="SqlMessage"/> after the result during which they arrived;
	///          messages that arrive while the rows of a result are read follow the result.</para>
	///          <para>In an open transaction, the statement is protected by a savepoint (<see cref="StatementSavepoints"/>).</para>
	///          <para>The hint and context of an error follow as messages, before the error.</para>
	///          <para>After a statement that may have changed the current schema, the provider reads it again
	///          (<see cref="PostgreSqlProvider.CurrentSchema"/>).</para>
	///          <para>A typed <c>EXPLAIN</c> of a query executes the query and returns its results, then its plan
	///          (<see cref="SqlPlan"/>) if the query has succeeded.</para></remarks>
	protected override async IAsyncEnumerable<SqlResult> _ExecuteStatementAsync(SqlStatement statement, SqlExecutionOptions options,
																				[EnumeratorCancellation] CancellationToken cancellationToken)
	{
		(string Options, int Offset, string Query)? explained = (statement.Verb.Equals("EXPLAIN", StringComparison.OrdinalIgnoreCase) ? _GetExplainedQuery(statement.Text) : null);
		_Substitute = ((explained is { } x) ? (statement, x.Query, x.Offset) : null);

		bool failed = false;
		await foreach(SqlResult i in _ExecuteCoreAsync(statement, options, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			if(i is SqlError) { failed = true; }
			yield return i;
		}
		if(Provider is PostgreSqlProvider provider) { await provider._TrackSchemaAsync(Provider.Connection, statement.Text, cancellationToken).ConfigureAwait(false); }
		if((explained is not { } q) || failed) { yield break; }

		await foreach(SqlResult i in _ExplainCoreAsync(statement, ("EXPLAIN (" + q.Options + ") " + q.Query), _AnalyzePattern.IsMatch(q.Options), cancellationToken)
									  .WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			yield return i;
		}
	}


	/// <inheritdoc/>
	/// <remarks><para>Executes <c>EXPLAIN (FORMAT JSON, VERBOSE)</c> with the statement and builds the tree from the nodes and their
	///          <c>Plans</c>; the properties of a node (costs, rows, conditions) are the properties of the plan node. The options of
	///          the provider (<see cref="PostgreSqlOptions"/>) add <c>ANALYZE</c>, <c>BUFFERS</c> and <c>SETTINGS</c>.</para>
	///          <para>In an open transaction, the statement is explained in a savepoint that is rolled back afterwards, so neither
	///          an error nor <c>ANALYZE</c> changes the transaction. With <c>ANALYZE</c> and without an open transaction, it is
	///          explained in a transaction of its own that is rolled back.</para>
	///          <para>A typed <c>EXPLAIN</c> of a query explains the query.</para></remarks>
	protected override async IAsyncEnumerable<SqlResult> _ExplainStatementAsync(SqlStatement statement, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		string verb = statement.Verb;
		(string Options, int Offset, string Query)? explained = (verb.Equals("EXPLAIN", StringComparison.OrdinalIgnoreCase) ? _GetExplainedQuery(statement.Text) : null);
		bool create = (verb.Equals("CREATE", StringComparison.OrdinalIgnoreCase) && statement.Text.Contains(" AS ", StringComparison.OrdinalIgnoreCase));
		if((!_ExplainVerbs.Contains(verb)) && (!create) && (explained is null))
		{
			yield return new SqlPlan(statement, []);
			yield break;
		}

		PostgreSqlOptions options = ((Provider.Descriptor.Options as PostgreSqlOptions) ?? new());
		string sql = ("EXPLAIN (" + options._GetExplainOptions() + ") " + (explained?.Query ?? statement.Text));
		await foreach(SqlResult i in _ExplainCoreAsync(statement, sql, options.ExplainAnalyze, cancellationToken).WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			yield return i;
		}
	}


	/// <inheritdoc/>
	/// <remarks>Returns TRUE: PostgreSQL explains statements with <c>EXPLAIN</c>.</remarks>
	public override bool CanExplain
	{
		get { return true; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns the position the server reports (<see cref="PostgresException.Position"/>), mapped back to the text of
	///          the statement; for a typed <c>EXPLAIN</c> of a query, from the query.</remarks>
	protected override int? _GetErrorPosition(Exception exception, SqlStatement statement)
	{
		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			if(i is PostgresException e)
			{
				if(e.Position <= 0) { return null; }
				if((_Substitute is { } s) && ReferenceEquals(s.Statement, statement))
				{
					return (_MapErrorPosition(s.Query, e.Position, Language.GetBindReferences(s.Query, BindVariables.GetPrefixes(Language))) + s.Offset);
				}
				return _MapErrorPosition(statement.Text, e.Position, Language.GetBindReferences(statement.Text, BindVariables.GetPrefixes(Language)));
			}
		}
		return null;
	}
}
