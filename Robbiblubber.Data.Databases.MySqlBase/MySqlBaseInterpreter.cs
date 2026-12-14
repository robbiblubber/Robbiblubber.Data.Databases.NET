namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Collections.Concurrent;
using System.Data.Common;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class provides a base implementation for the SQL interpreters of the MySQL family (MySQL and MariaDB).</summary>
/// <remarks><para>Warnings and notes of the server are returned as <see cref="SqlMessage"/> after the results of their statement.
///          A driver that reports them for statements without result sets (<see cref="_ObserveMessages"/>) saves a round trip;
///          after statements with result sets, and with other drivers after every statement, they are read with
///          <c>SHOW WARNINGS</c>.</para>
///          <para>Syntax errors report the position the server names (<c>near '…' at line n</c>).</para>
///          <para>Bind variables (<c>:name</c>, <c>$name</c>) are sent as named parameters <c>?name</c>, which keeps the positions
///          in the text and does not touch user variables (<c>@name</c>).</para>
///          <para>Statements are explained with <c>EXPLAIN FORMAT=JSON</c>, which does not execute them; the derived interpreters
///          build the plan from the format of their product (<see cref="_BuildPlan"/>). Statements without a plan, for
///          example <c>CREATE TABLE</c>, return an empty plan.</para>
///          <para>After an error, MySQL and MariaDB undo only the failed statement; an open transaction goes on.</para></remarks>
public abstract class MySqlBaseInterpreter: SqlInterpreter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of the position in the message of a syntax error.</summary>
	private static readonly Regex _NearPattern = new(@"near '(?<near>.*)' at line (?<line>\d+)\s*\z", RegexOptions.Singleline | RegexOptions.CultureInvariant);

	/// <summary>Verbs of the statements that have a plan.</summary>
	private static readonly HashSet<string> _ExplainVerbs = new(["SELECT", "WITH", "TABLE", "INSERT", "UPDATE", "DELETE", "REPLACE"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Verbs of the statements after which no warnings are read, because they would show or clear them.</summary>
	private static readonly HashSet<string> _NoWarningVerbs = new(["SHOW", "GET"], StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	/// <exception cref="ArgumentNullException">Thrown when the provider is NULL.</exception>
	protected MySqlBaseInterpreter(IDbProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the position of a syntax error from the message of the server.</summary>
	/// <param name="text">Text of the statement as it was sent.</param>
	/// <param name="message">Message, for example <c>… near 'FROM t' at line 2</c>.</param>
	/// <returns>Returns the position in the text, counted from 0; NULL if the message names no position or the position cannot
	///          be found in the text.</returns>
	/// <remarks>The server names the line and the text from the position on, cut to 80 characters. The position is the first
	///          place in the line where that text begins; an empty text is the end of the statement.</remarks>
	internal static int? _GetErrorPosition(string text, string message)
	{
		Match m = _NearPattern.Match(message);
		if(!m.Success) { return null; }

		string near = m.Groups["near"].Value;
		int line = int.Parse(m.Groups["line"].Value, CultureInfo.InvariantCulture);
		if(near.Length == 0) { return text.TrimEnd().Length; }

		int start = 0;
		for(int i = 1; i < line; i++)
		{
			int n = text.IndexOf('\n', start);
			if(n < 0) { return null; }
			start = n + 1;
		}

		int rval = text.IndexOf(near, start, StringComparison.Ordinal);
		if(rval < 0) { rval = text.IndexOf(near, StringComparison.Ordinal); }
		return ((rval < 0) ? null : rval);
	}


	/// <summary>Gets the severity of a server message.</summary>
	/// <param name="level">Level of the server, <c>Note</c>, <c>Warning</c> or <c>Error</c>.</param>
	/// <returns>Returns the severity.</returns>
	internal static SqlMessageSeverity _GetSeverity(string? level)
	{
		return (level?.ToUpperInvariant() switch
		{
			"WARNING" => SqlMessageSeverity.WARNING,
			"ERROR" => SqlMessageSeverity.WARNING,
			"NOTE" => SqlMessageSeverity.NOTICE,
			_ => SqlMessageSeverity.INFO
		});
	}


	/// <summary>Gets the text of a server message.</summary>
	/// <param name="code">Code.</param>
	/// <param name="message">Message.</param>
	/// <returns>Returns the text, for example <c>1264: Out of range value for column 'u' at row 1</c>.</returns>
	internal static string _GetMessageText(int code, string message)
	{
		return ((code > 0) ? (code.ToString(CultureInfo.InvariantCulture) + ": " + message) : message);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds the nodes of an element of an array.</summary>
	/// <param name="element">Element.</param>
	/// <param name="depth">Depth of the array.</param>
	/// <param name="children">Child nodes.</param>
	/// <param name="properties">Properties of the array node.</param>
	/// <param name="name">Key of the array.</param>
	private static void _AddChildren(JsonElement element, int depth, List<SqlPlanNode> children, List<KeyValuePair<string, object?>> properties, string name)
	{
		if(element.ValueKind != JsonValueKind.Object)
		{
			properties.Add(new(name, _GetValue(element)));
			return;
		}

		List<JsonProperty> props = element.EnumerateObject().ToList();
		if((props.Count == 1) && _IsNode(props[0].Value)) { children.Add(_BuildPlanNode(props[0].Name, props[0].Value, depth + 1)); }
		else { children.Add(_BuildPlanNode(name, element, depth + 1)); }
	}


	/// <summary>Gets the text of a plan node.</summary>
	/// <param name="name">Key of the element.</param>
	/// <param name="element">Element.</param>
	/// <returns>Returns the text: for a table its name, access type and key, for example <c>a (ref, idx_name)</c>; for a query block
	///          its number; otherwise the key with spaces, for example <c>nested loop</c>.</returns>
	private static string _GetNodeText(string name, JsonElement element)
	{
		if((element.ValueKind == JsonValueKind.Object) && (_GetString(element, "table_name") is string table))
		{
			string rval = table;
			List<string> details = [];
			if(_GetString(element, "access_type") is string access) { details.Add(access); }
			if(_GetString(element, "key") is string key) { details.Add(key); }
			return ((details.Count > 0) ? (rval + " (" + string.Join(", ", details) + ")") : rval);
		}

		string text = name.Replace('_', ' ').Replace('-', ' ');
		if((element.ValueKind == JsonValueKind.Object) && (_GetString(element, "select_id") is string id)) { text += " #" + id; }
		return text;
	}


	/// <summary>Gets if a statement is a <c>DELIMITER</c> line of the script (<see cref="MySqlBaseLanguage.DELIMITER_VERB"/>).</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns TRUE for a <c>DELIMITER</c> line.</returns>
	private static bool _IsDelimiter(SqlStatement statement)
	{
		return ((statement.Kind == SqlStatementKind.OTHER) && (statement.Verb == MySqlBaseLanguage.DELIMITER_VERB));
	}


	/// <summary>Gets the message for a <c>DELIMITER</c> line.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the message.</returns>
	private static SqlMessage _GetDelimiterMessage(SqlStatement statement)
	{
		string arg = statement.Text[MySqlBaseLanguage.DELIMITER_VERB.Length..].Trim();
		int blank = arg.IndexOfAny([' ', '\t']);
		if(blank > 0) { arg = arg[..blank]; }

		return new SqlMessage(statement, SqlMessageSeverity.INFO,
							  "mysqlbase:delimiter.changed".LookUp("Delimiter: $delimiter, until the next DELIMITER line or the end of the executed script.", ("delimiter", arg)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected static methods                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a string property of a JSON object.</summary>
	/// <param name="element">Object.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the string, NULL if the object has no such property; numbers and booleans are returned as text.</returns>
	protected static string? _GetString(JsonElement element, string name)
	{
		if((element.ValueKind != JsonValueKind.Object) || (!element.TryGetProperty(name, out JsonElement rval))) { return null; }

		return rval.ValueKind switch
		{
			JsonValueKind.String => rval.GetString(),
			JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => rval.GetRawText(),
			_ => null
		};
	}


	/// <summary>Gets the value of a JSON element for a property of a plan node.</summary>
	/// <param name="element">Element.</param>
	/// <returns>Returns a string, number, boolean or NULL; arrays of values are joined with commas, objects and other arrays are
	///          returned as their JSON text.</returns>
	protected static object? _GetValue(JsonElement element)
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
				if(element.EnumerateArray().All(m => m.ValueKind is not (JsonValueKind.Object or JsonValueKind.Array)))
				{
					return string.Join(", ", element.EnumerateArray().Select(m => Convert.ToString(_GetValue(m), CultureInfo.InvariantCulture)));
				}
				break;
		}
		return element.GetRawText();
	}



	/// <summary>Gets if a JSON element becomes a plan node: an object that contains objects or arrays of objects.</summary>
	/// <param name="element">Element.</param>
	/// <returns>Returns TRUE if the element is a node, otherwise returns FALSE.</returns>
	protected static bool _IsNode(JsonElement element)
	{
		if(element.ValueKind == JsonValueKind.Array) { return element.EnumerateArray().Any(m => m.ValueKind == JsonValueKind.Object); }
		if(element.ValueKind != JsonValueKind.Object) { return false; }

		foreach(JsonProperty i in element.EnumerateObject())
		{
			if((i.Value.ValueKind == JsonValueKind.Object) && (i.Name != "cost_info")) { return true; }
			if((i.Value.ValueKind == JsonValueKind.Array) && i.Value.EnumerateArray().Any(m => m.ValueKind == JsonValueKind.Object)) { return true; }
		}
		return (element.TryGetProperty("table_name", out _));
	}


	/// <summary>Builds a plan node from an element of <c>EXPLAIN FORMAT=JSON</c>.</summary>
	/// <param name="name">Key of the element.</param>
	/// <param name="element">Element.</param>
	/// <param name="depth">Depth of the node.</param>
	/// <returns>Returns the node.</returns>
	protected static SqlPlanNode _BuildPlanNode(string name, JsonElement element, int depth)
	{
		List<SqlPlanNode> children = [];
		List<KeyValuePair<string, object?>> properties = [];

		if(element.ValueKind == JsonValueKind.Array)
		{
			foreach(JsonElement i in element.EnumerateArray()) { _AddChildren(i, depth, children, properties, name); }
			return new SqlPlanNode(_GetNodeText(name, element), children, properties);
		}

		foreach(JsonProperty i in element.EnumerateObject())
		{
			if(_IsNode(i.Value) && (depth < 64))
			{
				children.Add(_BuildPlanNode(i.Name, i.Value, depth + 1));
			}
			else if(i.Value.ValueKind == JsonValueKind.Object)
			{
				foreach(JsonProperty j in i.Value.EnumerateObject()) { properties.Add(new(i.Name + "." + j.Name, _GetValue(j.Value))); }
			}
			else { properties.Add(new(i.Name, _GetValue(i.Value))); }
		}
		return new SqlPlanNode(_GetNodeText(name, element), children, properties);
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the warnings of the last statement with <c>SHOW WARNINGS</c>.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the messages; errors are left out, because the error of the statement is reported already.</returns>
	private async Task<List<SqlMessage>> _ReadWarningsAsync(SqlStatement statement, CancellationToken cancellationToken)
	{
		List<SqlMessage> rval = [];

		await using DbCommand cmd = Provider.Connection.CreateCommand();
		cmd.CommandText = "SHOW WARNINGS";
		cmd.Transaction = Provider.Transaction;

		await using DbDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		while(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			string level = Convert.ToString(re.GetValue(0), CultureInfo.InvariantCulture) ?? string.Empty;
			if(level.Equals("Error", StringComparison.OrdinalIgnoreCase)) { continue; }

			int code = (re.IsDBNull(1) ? 0 : Convert.ToInt32(re.GetValue(1), CultureInfo.InvariantCulture));
			rval.Add(new SqlMessage(statement, _GetSeverity(level), _GetMessageText(code, Convert.ToString(re.GetValue(2), CultureInfo.InvariantCulture) ?? string.Empty)));
		}
		return rval;
	}


	/// <summary>Clears the warnings of the last statement with the statement of <see cref="_GetClearWarningsStatement"/>, so that
	///          the next statement does not report them again.</summary>
	/// <remarks>Errors are ignored.</remarks>
	/// <param name="cancellationToken">Cancellation token.</param>
	private async Task _ClearWarningsAsync(CancellationToken cancellationToken)
	{
		string? sql = _GetClearWarningsStatement();
		if(sql is null) { return; }

		try
		{
			await using DbCommand cmd = Provider.Connection.CreateCommand();
			cmd.CommandText = sql;
			cmd.Transaction = Provider.Transaction;
			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}
		catch(Exception ex) when (ex is not OperationCanceledException) {}
	}


	/// <summary>Explains a statement.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the output of <see cref="_GetExplainStatement"/>, the JSON document of the plan.</returns>
	private async Task<string> _ExplainAsync(SqlStatement statement, CancellationToken cancellationToken)
	{
		await using DbCommand cmd = _CreateCommand(statement);
		cmd.CommandText = _GetExplainStatement(statement);
		_BindVariables(cmd);

		using CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { _CancelCommand(cmd); } catch(Exception) {}
		});
		object? rval = await Task.Run(() => cmd.ExecuteScalarAsync(cancellationToken), cancellationToken).ConfigureAwait(false);
		return (Convert.ToString(rval, CultureInfo.InvariantCulture) ?? "{}");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Observes the messages that the driver reports for a statement on a connection.</summary>
	/// <remarks>The default implementation returns NULL: the driver reports no messages, and the warnings are read with
	///          <c>SHOW WARNINGS</c> after every statement. Implementations subscribe to the messages of their driver for as long
	///          as the result is not disposed; they need not report the warnings of result sets, which are read anyway.</remarks>
	/// <param name="connection">Connection.</param>
	/// <param name="add">Function that adds a message with severity, code and text; it can be called on any thread.</param>
	/// <returns>Returns an object that ends the observation when it is disposed; NULL if the driver reports no messages.</returns>
	protected virtual IDisposable? _ObserveMessages(DbConnection connection, Action<SqlMessageSeverity, int, string> add)
	{
		return null;
	}


	/// <summary>Gets a statement that clears the warnings of the last statement.</summary>
	/// <remarks><para>The server keeps the warnings until a statement that uses a table runs; a statement without tables, for
	///          example <c>SELECT 1</c>, would report the warnings of an earlier statement again. After a statement that reported
	///          messages or failed, the interpreter runs this statement to clear them.</para>
	///          <para>The default implementation returns NULL, for servers that clear the warnings for every statement.</para></remarks>
	/// <returns>Returns the statement; NULL if none is needed.</returns>
	protected virtual string? _GetClearWarningsStatement()
	{
		return null;
	}


	/// <summary>Gets the statement that explains a statement.</summary>
	/// <remarks>The default implementation returns <c>EXPLAIN FORMAT=JSON</c> followed by the statement.</remarks>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the statement; it returns one row with one column, the JSON document of the plan.</returns>
	protected virtual string _GetExplainStatement(SqlStatement statement)
	{
		return ("EXPLAIN FORMAT=JSON " + statement.Text);
	}


	/// <summary>Builds the plan from the output of <c>EXPLAIN FORMAT=JSON</c>.</summary>
	/// <remarks>The default implementation reads the formats of MySQL and MariaDB alike: every object that contains further
	///          objects becomes a node named after its key (<c>query_block</c>, <c>nested_loop</c>, <c>ordering_operation</c>,
	///          <c>filesort</c> and so on), a <c>table</c> object becomes a node with table, access type and key; values and
	///          objects of values (<c>cost_info</c>) become properties.</remarks>
	/// <param name="json">JSON document.</param>
	/// <returns>Returns the nodes at the top level.</returns>
	protected virtual IReadOnlyList<SqlPlanNode> _BuildPlan(string json)
	{
		using JsonDocument doc = JsonDocument.Parse(json);
		if(doc.RootElement.ValueKind != JsonValueKind.Object) { return []; }

		List<SqlPlanNode> rval = [];
		foreach(JsonProperty i in doc.RootElement.EnumerateObject())
		{
			if(_IsNode(i.Value)) { rval.Add(_BuildPlanNode(i.Name, i.Value, 0)); }
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlInterpreter                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Adds a parameter <c>?name</c> for every distinct reference and changes the prefix of the references in the
	///          text to <c>?</c>, so the positions in the text stay the same.</remarks>
	protected override void _BindVariables(DbCommand command)
	{
		string text = command.CommandText;
		IReadOnlyList<SqlBindReference> refs = Language.GetBindReferences(text, BindVariables.GetPrefixes(Language));
		if(refs.Count == 0) { return; }

		char[] chars = text.ToCharArray();
		HashSet<string> names = new(StringComparer.Ordinal);
		List<string> missing = [];

		foreach(SqlBindReference i in refs)
		{
			chars[i.Start] = '?';
			string name = i.Text[1..];
			if(!names.Add(name)) { continue; }

			SqlBindVariable? v = BindVariables[name];
			if(v is null)
			{
				if(!missing.Contains(name, StringComparer.OrdinalIgnoreCase)) { missing.Add(name); }
				continue;
			}

			DbParameter p = command.CreateParameter();
			p.ParameterName = "?" + name;
			p.Value = (v.Value ?? DBNull.Value);
			command.Parameters.Add(p);
		}

		if(missing.Count > 0)
		{
			throw new InvalidOperationException("databases:error.bind.undefined".LookUp("Undefined bind variables: $names", ("names", string.Join(", ", missing))));
		}
		command.CommandText = new string(chars);
	}


	/// <inheritdoc/>
	/// <remarks>References with the prefixes <c>:</c> and <c>$</c> become parameters <c>?name</c>, as MySqlConnector expects
	///          them; the positions in the text stay the same.</remarks>
	protected override DbCommand _CreateCommand(string sql, IReadOnlyList<KeyValuePair<string, object?>> parameters)
	{
		if(!parameters.Any(m => m.Key.StartsWith(':') || m.Key.StartsWith('$'))) { return base._CreateCommand(sql, parameters); }

		HashSet<string> names = parameters.Select(m => m.Key).ToHashSet(StringComparer.Ordinal);
		char[] chars = sql.ToCharArray();
		foreach(SqlBindReference i in Language.GetBindReferences(sql, ":$"))
		{
			if(names.Contains(i.Text)) { chars[i.Start] = '?'; }
		}
		return base._CreateCommand(new string(chars), parameters.Select(m => new KeyValuePair<string, object?>((m.Key.StartsWith(':') || m.Key.StartsWith('$')) ? ("?" + m.Key[1..]) : m.Key, m.Value))
																	  .ToList());
	}


	/// <inheritdoc/>
	/// <remarks>Returns a <see cref="MySqlBaseBulkInsert"/>, which inserts batches with <c>INSERT</c> statements of many rows.</remarks>
	protected override SqlBulkInsert _CreateBulkInsert(string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction)
	{
		return new MySqlBaseBulkInsert(this, table, columns, options, ownsTransaction);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>LAST_INSERT_ID()</c> if the key is one column with <c>AUTO_INCREMENT</c>.</remarks>
	protected override async ValueTask<string?> _GetInsertedKeyExpressionAsync(ITableItem table, IReadOnlyList<string> keys, CancellationToken cancellationToken)
	{
		if(keys.Count != 1) { return null; }

		IReadOnlyList<IColumnItem> columns = await table.GetColumnsAsync(cancellationToken).ConfigureAwait(false);
		return ((columns.OfType<MySqlBaseColumnItem>().FirstOrDefault(m => string.Equals(m.Name, keys[0], StringComparison.OrdinalIgnoreCase))?.IsAutoIncrement ?? false) ?
				"LAST_INSERT_ID()" : null);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>LIMIT 1</c> for tables: MySQL and MariaDB limit <c>UPDATE</c> and <c>DELETE</c> of one table as well as
	///          queries.</remarks>
	protected override string? _GetRowLimitClause(ITableItem table)
	{
		return ((table is MySqlBaseTableItem) ? "LIMIT 1" : null);
	}


	/// <inheritdoc/>
	/// <remarks>Returns the warnings of the server after the results of the statement.</remarks>
	protected override async IAsyncEnumerable<SqlResult> _ExecuteStatementAsync(SqlStatement statement, SqlExecutionOptions options,
																				[EnumeratorCancellation] CancellationToken cancellationToken)
	{
		if(_IsDelimiter(statement))
		{
			yield return _GetDelimiterMessage(statement);
			yield break;
		}

		ConcurrentQueue<SqlMessage> messages = new();
		IDisposable? observer = _ObserveMessages(Provider.Connection, (severity, code, text) => messages.Enqueue(new SqlMessage(statement, severity, _GetMessageText(code, text))));
		ExceptionDispatchInfo? thrown = null;
		bool failed = false, sets = false, reported = false;

		try
		{
			await using IAsyncEnumerator<SqlResult> e = base._ExecuteStatementAsync(statement, options, cancellationToken).GetAsyncEnumerator(cancellationToken);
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

				if(e.Current is SqlError) { failed = true; }
				if(e.Current is SqlResultSet) { sets = true; }
				while(messages.TryDequeue(out SqlMessage? m)) { reported = true; yield return m; }
				yield return e.Current;
			}
		}
		finally { observer?.Dispose(); }

		while(messages.TryDequeue(out SqlMessage? m)) { reported = true; yield return m; }

		if((thrown is null) && (!failed) && (!cancellationToken.IsCancellationRequested) && ((observer is null) || sets) && (!_NoWarningVerbs.Contains(statement.Verb)))
		{
			List<SqlMessage> warnings;
			try { warnings = await _ReadWarningsAsync(statement, cancellationToken).ConfigureAwait(false); }
			catch(Exception ex) when (ex is not OperationCanceledException) { warnings = []; }

			foreach(SqlMessage i in warnings) { reported = true; yield return i; }
		}

		if((reported || failed || (thrown is not null)) && (!cancellationToken.IsCancellationRequested)) { await _ClearWarningsAsync(cancellationToken).ConfigureAwait(false); }
		thrown?.Throw();
	}


	/// <inheritdoc/>
	protected override async IAsyncEnumerable<SqlResult> _ExplainStatementAsync(SqlStatement statement, [EnumeratorCancellation] CancellationToken cancellationToken)
	{
		if(_IsDelimiter(statement))
		{
			yield return _GetDelimiterMessage(statement);
			yield break;
		}
		if(!_ExplainVerbs.Contains(statement.Verb))
		{
			yield return new SqlPlan(statement, []);
			yield break;
		}

		string json = await _ExplainAsync(statement, cancellationToken).ConfigureAwait(false);
		yield return new SqlPlan(statement, _BuildPlan(json));
	}


	/// <inheritdoc/>
	/// <remarks><para>Generated columns (<c>GENERATED ALWAYS AS …</c>) cannot be edited (<see cref="SqlEditRestriction.GENERATED"/>);
	///          the server computes their values, which are read back after the change. Columns with <c>AUTO_INCREMENT</c> can be
	///          edited; left empty in a new row, the server sets them.</para>
	///          <para>Tables without primary key and without unique key of columns that are not NULL are edited by the values of
	///          their rows, if the result contains all their columns: the statements compare all columns except floating point,
	///          binary, JSON and spatial columns, and end with <c>LIMIT 1</c> (<see cref="SqlEditTarget.Note"/>).</para></remarks>
	public override async Task<SqlEditTarget> GetEditTargetAsync(SqlTable table, SqlCatalogCache catalog, CancellationToken cancellationToken = default)
	{
		SqlEditTarget rval = await base.GetEditTargetAsync(table, catalog, cancellationToken).ConfigureAwait(false);
		SqlEditColumn[]? columns = null;

		foreach(SqlEditTable i in rval.Tables)
		{
			HashSet<string> generated = (await i.Item.GetColumnsAsync(cancellationToken).ConfigureAwait(false)).OfType<MySqlBaseColumnItem>()
										.Where(m => m.Generated.Length > 0).Select(m => m.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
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
	public override bool CanExplain
	{
		get { return true; }
	}


	/// <inheritdoc/>
	/// <remarks>Reads the position from the message of a syntax error.</remarks>
	protected override int? _GetErrorPosition(Exception exception, SqlStatement statement)
	{
		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			if(_GetErrorPosition(statement.Text, i.Message) is int rval) { return rval; }
		}
		return null;
	}
}
