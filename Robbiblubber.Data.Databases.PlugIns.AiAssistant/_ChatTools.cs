namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.ComponentModel;
using System.Globalization;
using System.Text;

using Microsoft.Extensions.AI;

using Robbiblubber.Localization;



/// <summary>This class provides the tools that the model can call while it answers a question: it looks up objects, columns and
///          definitions in the catalog, runs read-only queries and lists, searches and reads the files of the sources of the
///          connection.</summary>
/// <remarks><para>The tools of the catalog are offered only when the structure may be sent (<see cref="_AiOptions.SchemaAccess"/>);
///          the tools of the sources only when there are sources (<see cref="_Sources"/>), and the user is asked once per question
///          before the first of them is used (<see cref="_AllowSources"/>). The query
///          tool is offered only when <see cref="_AiOptions.AllowQueries"/> is set and the window can run a query; the user
///          confirms every query, or allows them for the chat, and they run on a separate connection
///          (<see cref="_QueryHandler"/>).</para>
///          <para>A query must be a single statement that only reads (<see cref="_CheckQuery"/>); at most
///          <see cref="_MAX_ROWS"/> rows of its result are returned. Queries with bind variables are refused, so that their values
///          are not sent.</para>
///          <para>The tools can be called on any thread; they report what they do with <see cref="_Status"/> and keep a log of the
///          calls and their results for "Sent…" (<see cref="_Log"/>). Errors are returned to the model as text.</para></remarks>
internal sealed class _ChatTools: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of rows of a query result that are returned to the model.</summary>
	internal const int _MAX_ROWS = 50;

	/// <summary>Maximum length of a value in a query result.</summary>
	internal const int _MAX_VALUE_LENGTH = 200;

	/// <summary>Maximum length of the result of a tool.</summary>
	internal const int _MAX_RESULT_LENGTH = 12000;

	/// <summary>Maximum number of objects that a search returns.</summary>
	internal const int _MAX_FOUND = 100;

	/// <summary>Maximum number of tables that are described at once.</summary>
	internal const int _MAX_TABLES = 10;

	/// <summary>Name of the tool that finds objects.</summary>
	internal const string _FIND_OBJECTS = "find_objects";

	/// <summary>Name of the tool that describes tables and views.</summary>
	internal const string _DESCRIBE_TABLES = "describe_tables";

	/// <summary>Name of the tool that gets the definition of an object.</summary>
	internal const string _GET_DEFINITION = "get_definition";

	/// <summary>Name of the tool that runs a read-only query.</summary>
	internal const string _RUN_QUERY = "run_query";

	/// <summary>Name of the tool that lists the files of the sources.</summary>
	internal const string _LIST_FILES = "list_files";

	/// <summary>Name of the tool that searches the files of the sources.</summary>
	internal const string _SEARCH_FILES = "search_files";

	/// <summary>Name of the tool that reads a file of the sources.</summary>
	internal const string _READ_FILE = "read_file";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Result of a tool of the catalog when the structure may not be sent.</summary>
	private const string _NO_SCHEMA = "The structure of the database is not available.";

	/// <summary>Words that a read-only query must not contain, outside of strings and quoted identifiers.</summary>
	/// <remarks>In doubt a query is not read-only: a column named like one of these words cannot be queried by Joey.</remarks>
	private static readonly HashSet<string> _WRITING_WORDS = new(StringComparer.OrdinalIgnoreCase)
	{
		"INSERT", "UPDATE", "DELETE", "MERGE", "UPSERT", "INTO", "CREATE", "ALTER", "DROP", "TRUNCATE", "RENAME", "GRANT", "REVOKE",
		"CALL", "EXEC", "EXECUTE", "LOCK", "COPY", "COMMIT", "ROLLBACK", "SAVEPOINT", "BEGIN", "SET", "ATTACH", "DETACH", "PRAGMA",
		"VACUUM", "ANALYZE", "REINDEX", "LOAD", "OUTFILE", "DUMPFILE", "HANDLER", "DO", "NEXTVAL", "SETVAL"
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Structure of the database, NULL if it may not be sent.</summary>
	private readonly _SchemaContext? _Schema;

	/// <summary>Runs a query after the user has confirmed it, NULL if queries are not allowed.</summary>
	private readonly _QueryHandler? _Query;

	/// <summary>Lets one query or one question about the sources at a time ask the user.</summary>
	private readonly SemaphoreSlim _QueryLock = new(1, 1);

	/// <summary>Calls and results.</summary>
	private readonly StringBuilder _Calls = new();

	/// <summary>Determines if the sources may be read, NULL if the user has not been asked yet.</summary>
	private bool? _SourceAccess = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Structure of the database, NULL if it may not be sent; then the tools of the catalog are not offered.</param>
	/// <param name="query">Runs a query after the user has confirmed it, NULL if queries are not allowed.</param>
	internal _ChatTools(_SchemaContext? schema, _QueryHandler? query)
	{
		_Schema = schema;
		_Query = query;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal delegates                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Asks the user to confirm a query and runs it.</summary>
	/// <param name="sql">Query; it has been checked (<see cref="_CheckQuery"/>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result for the model (<see cref="_FormatAsync"/>), NULL if the user has refused the query.</returns>
	internal delegate Task<string?> _QueryHandler(string sql, CancellationToken cancellationToken);


	/// <summary>Asks the user if the sources may be read.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the user allows it, otherwise returns FALSE.</returns>
	internal delegate Task<bool> _SourceAccessHandler(CancellationToken cancellationToken);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the action that shows what a tool is doing, NULL for none; it is called on the thread of the tool.</summary>
	internal Action<string>? _Status
	{
		get; set;
	}


	/// <summary>Gets if the query tool is offered.</summary>
	internal bool _CanQuery
	{
		get { return ((_Query is not null) && (_Schema is not null)); }
	}


	/// <summary>Gets if the tools of the catalog are offered.</summary>
	internal bool _HasSchema
	{
		get { return (_Schema is not null); }
	}


	/// <summary>Gets if the tools of the sources are offered.</summary>
	internal bool _HasSources
	{
		get { return ((_Sources is not null) && (!_Sources._IsEmpty)); }
	}


	/// <summary>Gets or sets the files of the sources, NULL if there are none.</summary>
	internal _SourceFiles? _Sources
	{
		get; init;
	}


	/// <summary>Gets or sets the function that asks the user if the sources may be read, NULL to read them without asking.</summary>
	internal _SourceAccessHandler? _AllowSources
	{
		get; init;
	}


	/// <summary>Gets the calls of the tools and their results, an empty string if no tool has been called.</summary>
	internal string _Log
	{
		get
		{
			lock(_Calls)
			{
				return _Calls.ToString();
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks if a query only reads.</summary>
	/// <param name="language">SQL language.</param>
	/// <param name="sql">Query.</param>
	/// <returns>Returns NULL if the query only reads, otherwise returns why it is refused, for the model.</returns>
	/// <remarks>A query is a single statement of the kind <see cref="SqlStatementKind.QUERY"/> without bind variables and without
	///          words that write (<see cref="_WRITING_WORDS"/>). A function that changes data cannot be detected; that is why
	///          the user confirms the queries.</remarks>
	internal static string? _CheckQuery(ISqlLanguage language, string sql)
	{
		IReadOnlyList<SqlStatement> statements = language.Split(sql);
		if(statements.Count != 1) { return "Give exactly one statement."; }
		if(statements[0].Kind != SqlStatementKind.QUERY) { return "Only queries (SELECT or WITH) can be run."; }

		foreach(SqlToken i in language.Tokenize(sql))
		{
			if(i.Kind == SqlTokenKind.PARAMETER) { return "Queries with bind variables cannot be run."; }
			if(((i.Kind == SqlTokenKind.KEYWORD) || (i.Kind == SqlTokenKind.IDENTIFIER)) && _WRITING_WORDS.Contains(i.GetText(sql)))
			{
				return "The query contains " + i.GetText(sql).ToUpperInvariant() + "; only queries that read can be run.";
			}
		}
		return null;
	}


	/// <summary>Reads the result of a query for the model: a Markdown table of the columns and at most <see cref="_MAX_ROWS"/>
	///          rows, then the number of rows.</summary>
	/// <param name="reader">Reader; it is not disposed.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the text and the number of rows returned.</returns>
	internal static async Task<(string Text, int Rows)> _FormatAsync(ISqlRowReader reader, CancellationToken cancellationToken)
	{
		StringBuilder rval = new();
		_AppendHeader(rval, reader.Columns.Select(m => m.Name));

		int rows = 0;
		bool more = false;
		while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false) is object?[] row)
		{
			if((rows >= _MAX_ROWS) || (rval.Length > _MAX_RESULT_LENGTH))
			{
				more = true;
				break;
			}
			_AppendRow(rval, row.Select(_FormatValue));
			rows++;
		}

		_AppendCount(rval, rows, more);
		return (rval.ToString(), rows);
	}


	/// <summary>Formats a result table for the model like a query result (<see cref="_FormatAsync"/>).</summary>
	/// <param name="table">Result table.</param>
	/// <returns>Returns the text and the number of rows sent.</returns>
	internal static (string Text, int Rows) _FormatTable(SqlTable table)
	{
		StringBuilder rval = new();
		_AppendHeader(rval, table.Columns.Select(m => m.Name));

		int rows = 0;
		foreach(object?[] i in table.Rows)
		{
			if((rows >= _MAX_ROWS) || (rval.Length > _MAX_RESULT_LENGTH)) break;
			_AppendRow(rval, i.Select(_FormatValue));
			rows++;
		}

		_AppendCount(rval, rows, ((rows < table.Rows.Count) || table.HasMoreRows));
		return (rval.ToString(), rows);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats a value of a query result for the model.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text.</returns>
	private static string _FormatValue(object? value)
	{
		string rval = value switch
		{
			null or DBNull => "NULL",
			byte[] b => "<binary, " + b.Length.ToString(CultureInfo.InvariantCulture) + " bytes>",
			DateTime d => d.ToString(((d.TimeOfDay == TimeSpan.Zero) ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm:ss.FFFFFFF"), CultureInfo.InvariantCulture),
			DateTimeOffset d => d.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF zzz", CultureInfo.InvariantCulture),
			bool b => (b ? "true" : "false"),
			IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
			_ => (value.ToString() ?? string.Empty)
		};

		rval = rval.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ');
		if(rval.Length > _MAX_VALUE_LENGTH) { rval = rval[.._MAX_VALUE_LENGTH] + "…"; }
		return rval;
	}


	/// <summary>Appends the header of a Markdown table to a result: the names of the columns and the delimiter row.</summary>
	/// <param name="text">Result.</param>
	/// <param name="names">Names of the columns.</param>
	private static void _AppendHeader(StringBuilder text, IEnumerable<string> names)
	{
		string[] header = names.ToArray();
		_AppendRow(text, header);
		_AppendRow(text, header.Select(m => "---"));
	}


	/// <summary>Appends a row of a Markdown table to a result; pipes in the values are escaped.</summary>
	/// <param name="text">Result.</param>
	/// <param name="values">Values.</param>
	private static void _AppendRow(StringBuilder text, IEnumerable<string> values)
	{
		text.Append("| ").Append(string.Join(" | ", values.Select(m => m.Replace("|", "\\|")))).Append(" |\n");
	}


	/// <summary>Appends the number of rows to a result.</summary>
	/// <param name="text">Result.</param>
	/// <param name="rows">Number of rows in the result.</param>
	/// <param name="more">Determines if there are more rows.</param>
	private static void _AppendCount(StringBuilder text, int rows, bool more)
	{
		if(rows == 0)
		{
			text.Append("(no rows)\n");
		}
		else if(more) { text.Append("(").Append(rows).Append((rows == 1) ? " row shown; there are more)\n" : " rows shown; there are more)\n"); }
		else { text.Append("(").Append(rows).Append((rows == 1) ? " row)\n" : " rows)\n"); }
	}


	/// <summary>Cuts a result to <see cref="_MAX_RESULT_LENGTH"/>.</summary>
	/// <param name="text">Result.</param>
	/// <returns>Returns the result.</returns>
	private static string _Limit(string text)
	{
		return ((text.Length > _MAX_RESULT_LENGTH) ? (text[.._MAX_RESULT_LENGTH] + "\n(cut)") : text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the tools for the chat options.</summary>
	/// <returns>Returns the tools.</returns>
	internal IList<AITool> _Create()
	{
		List<AITool> rval = [];
		if(_HasSources)
		{
			rval.Add(AIFunctionFactory.Create(_ListFilesAsync, _LIST_FILES, "Lists the files of the sources that the user has added for this connection, for " +
																			"example source code of applications that use the database. Returns one file per line."));
			rval.Add(AIFunctionFactory.Create(_SearchFilesAsync, _SEARCH_FILES, "Searches the files of the sources for a text, for example a table or column " +
																				"name, and returns the lines that contain it with file name and line number."));
			rval.Add(AIFunctionFactory.Create(_ReadFileAsync, _READ_FILE, "Reads lines of a file of the sources, with line numbers; at most " +
																		  _SourceFiles._MAX_LINES.ToString(CultureInfo.InvariantCulture) + " lines at once."));
		}
		if(_Schema is null) { return rval; }

		rval.AddRange(
		[
			AIFunctionFactory.Create(_FindObjectsAsync, _FIND_OBJECTS, "Finds tables, views, functions, procedures and other objects of the connected database whose " +
																	   "qualified names contain a text. Returns one object per line with its kind."),
			AIFunctionFactory.Create(_DescribeTablesAsync, _DESCRIBE_TABLES, "Describes tables and views: their columns with data types, primary keys, " +
																			 "references and the indexes of tables."),
			AIFunctionFactory.Create(_GetDefinitionAsync, _GET_DEFINITION, "Gets the SQL definition of a view, function, procedure, trigger or other object.")
		]);
		if(_Query is not null)
		{
			rval.Add(AIFunctionFactory.Create(_RunQueryAsync, _RUN_QUERY, "Runs a read-only query (one SELECT or WITH statement) on the connected database after the user " +
																		  "has confirmed it, and returns at most " + _MAX_ROWS.ToString(CultureInfo.InvariantCulture) +
																		  " rows. Use it only when the answer needs data. Bind variables are not allowed."));
		}
		return rval;
	}


	/// <summary>Finds objects whose names contain a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects, one per line.</returns>
	internal async Task<string> _FindObjectsAsync([Description("Part of the name, for example 'order' or 'sales.cust'; it is compared without regard to case.")] string text,
												  CancellationToken cancellationToken)
	{
		_Status?.Invoke("dbai:tool.find".LookUp("Joey is looking for \"$TEXT\"…", ("TEXT", text)));
		return await _CallAsync(_FIND_OBJECTS, text, async () =>
		{
			if(_Schema is null) { return _NO_SCHEMA; }
			IReadOnlyList<ICatalogItem> found = await _Schema._FindObjectsAsync(text, cancellationToken).ConfigureAwait(false);
			if(found.Count == 0) { return "No object found."; }

			StringBuilder rval = new();
			foreach(ICatalogItem i in found.Take(_MAX_FOUND)) { rval.Append(i.Kind.Key.ToUpperInvariant()).Append(' ').Append(i.QualifiedName).Append('\n'); }
			if(found.Count > _MAX_FOUND) { rval.Append("(").Append(found.Count - _MAX_FOUND).Append(" more; search with a longer text)\n"); }
			return rval.ToString();
		}).ConfigureAwait(false);
	}


	/// <summary>Describes tables and views.</summary>
	/// <param name="names">Names of the tables and views.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the description.</returns>
	internal async Task<string> _DescribeTablesAsync([Description("Names of the tables and views, qualified where needed, for example 'sales.customer'.")] string[] names,
													 CancellationToken cancellationToken)
	{
		string list = string.Join(", ", names);
		_Status?.Invoke("dbai:tool.describe".LookUp("Joey is looking at $NAMES…", ("NAMES", list)));
		return await _CallAsync(_DESCRIBE_TABLES, list, async () =>
		{
			if(_Schema is null) { return _NO_SCHEMA; }
			List<ICatalogItem> items = [];
			List<string> missing = [];
			foreach(string i in names.Where(m => !string.IsNullOrWhiteSpace(m)).Distinct(StringComparer.OrdinalIgnoreCase).Take(_MAX_TABLES))
			{
				ICatalogItem? item = await _Schema._FindObjectAsync(i, SqlCatalogCache.IsRelation, cancellationToken).ConfigureAwait(false);
				if(item is null)
				{
					missing.Add(i);
				}
				else if(!items.Contains(item)) { items.Add(item); }
			}

			StringBuilder rval = new(await _Schema._DescribeItemsAsync(items, true, cancellationToken).ConfigureAwait(false));
			if(missing.Count > 0) { rval.Append("Not found: ").Append(string.Join(", ", missing)).Append('\n'); }
			if(names.Length > _MAX_TABLES) { rval.Append("(only the first ").Append(_MAX_TABLES).Append(" names are described)\n"); }
			return rval.ToString();
		}).ConfigureAwait(false);
	}


	/// <summary>Gets the definition of an object.</summary>
	/// <param name="name">Name of the object.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition.</returns>
	internal async Task<string> _GetDefinitionAsync([Description("Name of the object, qualified where needed.")] string name, CancellationToken cancellationToken)
	{
		_Status?.Invoke("dbai:tool.definition".LookUp("Joey is reading the definition of $NAME…", ("NAME", name)));
		return await _CallAsync(_GET_DEFINITION, name, async () =>
		{
			if(_Schema is null) { return _NO_SCHEMA; }
			ICatalogItem? item = await _Schema._FindObjectAsync(name, null, cancellationToken).ConfigureAwait(false);
			if(item is null) { return "Not found: " + name; }

			string? definition = await item.GetDefinitionAsync(cancellationToken).ConfigureAwait(false);
			return (string.IsNullOrWhiteSpace(definition) ? ("There is no definition of " + item.QualifiedName + ".") : definition.Trim());
		}).ConfigureAwait(false);
	}


	/// <summary>Runs a read-only query after the user has confirmed it.</summary>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result, or why the query has not been run.</returns>
	internal async Task<string> _RunQueryAsync([Description("One SELECT or WITH statement in the dialect of the database; limit the rows where possible.")] string sql,
											   CancellationToken cancellationToken)
	{
		return await _CallAsync(_RUN_QUERY, sql, async () =>
		{
			if((_Query is null) || (_Schema is null)) { return "Queries are not allowed."; }
			if(_CheckQuery(_Schema._Language, sql) is string refused)
			{
				_Status?.Invoke("dbai:tool.refused".LookUp("Joey wanted to run a statement that does not only read. It has not been run."));
				return "Not run. " + refused;
			}

			await _QueryLock.WaitAsync(cancellationToken).ConfigureAwait(false);
			try
			{
				_Status?.Invoke("dbai:tool.query".LookUp("Joey would like to run a query…"));
				return (await _Query(sql.Trim(), cancellationToken).ConfigureAwait(false) ?? "Not run: the user has refused the query. Do not ask for it again.");
			}
			finally { _QueryLock.Release(); }
		}).ConfigureAwait(false);
	}


	/// <summary>Lists the files of the sources.</summary>
	/// <param name="pattern">Pattern, NULL or empty for all files.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the files, one per line.</returns>
	internal async Task<string> _ListFilesAsync([Description("Optional: a pattern such as '*.cs' or 'OrderService/src/*', or a part of the path; empty for all files.")] string? pattern = null,
												CancellationToken cancellationToken = default)
	{
		_Status?.Invoke("dbai:tool.listfiles".LookUp("Joey is looking at the files of the sources…"));
		return await _CallAsync(_LIST_FILES, (pattern ?? string.Empty), async () =>
		{
			if(await _CheckSourcesAsync(cancellationToken).ConfigureAwait(false) is string refused) { return refused; }
			return await Task.Run(() => _Sources!._List(pattern, cancellationToken), cancellationToken).ConfigureAwait(false);
		}).ConfigureAwait(false);
	}


	/// <summary>Searches the files of the sources for a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="pattern">Pattern of the files, NULL or empty for all files.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the lines that contain the text.</returns>
	internal async Task<string> _SearchFilesAsync([Description("Text to search for, compared without regard to case, for example 'customer_id'.")] string text,
												  [Description("Optional: a pattern of the files such as '*.cs', or a part of the path; empty for all files.")] string? pattern = null,
												  CancellationToken cancellationToken = default)
	{
		_Status?.Invoke("dbai:tool.searchfiles".LookUp("Joey is searching the sources for \"$TEXT\"…", ("TEXT", text)));
		return await _CallAsync(_SEARCH_FILES, (string.IsNullOrWhiteSpace(pattern) ? text : (text + ", " + pattern)), async () =>
		{
			if(await _CheckSourcesAsync(cancellationToken).ConfigureAwait(false) is string refused) { return refused; }
			return await Task.Run(() => _Sources!._Search(text, pattern, cancellationToken), cancellationToken).ConfigureAwait(false);
		}).ConfigureAwait(false);
	}


	/// <summary>Reads lines of a file of the sources.</summary>
	/// <param name="name">Name of the file.</param>
	/// <param name="start">Number of the first line.</param>
	/// <param name="count">Number of lines.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the lines.</returns>
	internal async Task<string> _ReadFileAsync([Description("Name of the file as list_files or search_files return it.")] string name,
											   [Description("Number of the first line, from 1.")] int start = 1,
											   [Description("Number of lines; 0 for the default of 200.")] int count = 0,
											   CancellationToken cancellationToken = default)
	{
		_Status?.Invoke("dbai:tool.readfile".LookUp("Joey is reading $NAME…", ("NAME", name)));
		return await _CallAsync(_READ_FILE, name + ", " + start.ToString(CultureInfo.InvariantCulture) + ", " + count.ToString(CultureInfo.InvariantCulture), async () =>
		{
			if(await _CheckSourcesAsync(cancellationToken).ConfigureAwait(false) is string refused) { return refused; }
			return await Task.Run(() => _Sources!._Read(name, start, count), cancellationToken).ConfigureAwait(false);
		}).ConfigureAwait(false);
	}


	/// <summary>Checks if the sources may be read; the user is asked once.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns NULL if they may be read, otherwise returns why not, for the model.</returns>
	private async Task<string?> _CheckSourcesAsync(CancellationToken cancellationToken)
	{
		if(!_HasSources) { return "There are no sources."; }

		await _QueryLock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			_SourceAccess ??= ((_AllowSources is null) || await _AllowSources(cancellationToken).ConfigureAwait(false));
			return (_SourceAccess.Value ? null : "Not allowed: the user has not allowed reading the sources for this question. Do not try again; answer without them.");
		}
		finally { _QueryLock.Release(); }
	}


	/// <summary>Calls a tool: its result is cut and logged; an error is returned as text.</summary>
	/// <param name="name">Name of the tool.</param>
	/// <param name="arguments">Arguments for the log.</param>
	/// <param name="call">Call.</param>
	/// <returns>Returns the result.</returns>
	private async Task<string> _CallAsync(string name, string arguments, Func<Task<string>> call)
	{
		string rval;
		try
		{
			rval = _Limit(await call().ConfigureAwait(false));
		}
		catch(OperationCanceledException) { throw; }
		catch(Exception ex) { rval = "Error: " + ex.Message; }

		lock(_Calls)
		{
			_Calls.Append(name).Append('(').Append(arguments).Append(")\n").Append(rval.TrimEnd()).Append("\n\n");
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Dispose()
	{
		_QueryLock.Dispose();
	}
}
