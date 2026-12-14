namespace Robbiblubber.Data.Databases.UnitTests;

using Microsoft.Extensions.AI;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Data.Databases.PlugIns.AiAssistant;
using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the plug-in AI Assistant (Joey): answers, prompts, the help, the data per connection, the structure
///          sent to the model and the initialization.</summary>
[TestFixture]
public class AiAssistantTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Schema of the test database.</summary>
	private const string _SCHEMA = """
		CREATE TABLE customer (id INTEGER PRIMARY KEY, name TEXT NOT NULL);
		CREATE TABLE "order" (id INTEGER PRIMARY KEY, customer_id INTEGER REFERENCES customer (id), total NUMERIC);
		CREATE TABLE product (id INTEGER PRIMARY KEY, title TEXT);
		CREATE VIEW v_customer AS SELECT id, name FROM customer;
		CREATE INDEX ix_order_customer ON "order" (customer_id);
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers SQLite.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqliteProviderDescriptor());
	}


	/// <summary>Creates the temporary directory.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);
	}


	/// <summary>Deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Answers are split into text and code blocks, also while they are received.</summary>
	[Test]
	public void Markdown_Split()
	{
		IReadOnlyList<_Markdown._Block> blocks = _Markdown._Split("Here it is:\n\n```sql\nSELECT *\n  FROM customer;\n```\n\nDone.\n");
		Assert.Multiple(() =>
		{
			Assert.That(blocks, Has.Count.EqualTo(3));
			Assert.That(blocks[0], Is.EqualTo(new _Markdown._Block(false, "Here it is:", string.Empty, true)));
			Assert.That(blocks[1], Is.EqualTo(new _Markdown._Block(true, "SELECT *\n  FROM customer;", "sql", true)));
			Assert.That(blocks[2]._Text, Is.EqualTo("Done."));
		});

		IReadOnlyList<_Markdown._Block> partial = _Markdown._Split("Try:\r\n~~~\r\nSELECT 1");
		Assert.Multiple(() =>
		{
			Assert.That(partial, Has.Count.EqualTo(2));
			Assert.That(partial[1], Is.EqualTo(new _Markdown._Block(true, "SELECT 1", string.Empty, false)), "An unclosed block is not complete.");
			Assert.That(_Markdown._Split("````\n```sql\nx\n```\n````")[0]._Text, Is.EqualTo("```sql\nx\n```"), "A longer fence contains shorter ones.");
			Assert.That(_Markdown._Split(" \n\n "), Is.Empty);
		});
	}


	/// <summary>Code blocks in list items are recognized with their indentation, which is removed from the code.</summary>
	[Test]
	public void Markdown_IndentedFence()
	{
		IReadOnlyList<_Markdown._Block> blocks = _Markdown._Split("- Typical usage:\n\n    ```sql\n    SELECT *\n      FROM ix2.assets;\n    ```\n\n- Next\n");
		Assert.Multiple(() =>
		{
			Assert.That(blocks, Has.Count.EqualTo(3));
			Assert.That(blocks[1], Is.EqualTo(new _Markdown._Block(true, "SELECT *\n  FROM ix2.assets;", "sql", true)));
			Assert.That(blocks[2]._Text, Is.EqualTo("- Next"));
			Assert.That(_Markdown._Split("\t```\n\tSELECT 1\n\t```")[0], Is.EqualTo(new _Markdown._Block(true, "SELECT 1", string.Empty, true)));
			Assert.That(_Markdown._Split("  ```\nSELECT 1\n```")[0]._Text, Is.EqualTo("SELECT 1"), "Lines with less indentation are kept.");
		});
	}


	/// <summary>Tables are blocks of their own; their cells are read without inline formatting.</summary>
	[Test]
	public void Markdown_Table()
	{
		string text = "## Columns\n\n| Column | Type | Meaning |\n|--------|:----:|---------|\n| `id` | varchar(48) | **Primary** key |\n| a\\|b | int |\n\nDone.\n\n---\n";
		IReadOnlyList<_Markdown._Block> blocks = _Markdown._Split(text);
		Assert.That(blocks.Select(m => m._IsTable), Is.EqualTo(new[] { false, true, false }));

		(string[] header, string[][] rows) = _Markdown._GetTable(blocks[1]._Text);
		Assert.Multiple(() =>
		{
			Assert.That(blocks[0]._Text, Is.EqualTo("## Columns"));
			Assert.That(header, Is.EqualTo(new[] { "Column", "Type", "Meaning" }));
			Assert.That(rows, Has.Length.EqualTo(2));
			Assert.That(rows[0], Is.EqualTo(new[] { "id", "varchar(48)", "Primary key" }));
			Assert.That(rows[1], Is.EqualTo(new[] { "a|b", "int", string.Empty }), "An escaped pipe is part of the cell; missing cells are empty.");
			Assert.That(string.Concat(_Markdown._Format(blocks[2]._Text).Select(m => m._Text)), Is.EqualTo("Done.\n\n"), "A horizontal rule is left out.");
			Assert.That(_Markdown._Split("| a | b |\n")[0]._IsTable, Is.False, "Without the delimiter row it is no table yet.");
			Assert.That(_Markdown._Split("a | b\n--|--\n1 | 2")[0]._IsTable, Is.True, "The outer pipes are optional.");
			Assert.That(_Markdown._Split("Text\n---\n")[0]._IsTable, Is.False);
		});
	}


	/// <summary>Text blocks have headings, list items, bold text and inline code.</summary>
	[Test]
	public void Markdown_Format()
	{
		IReadOnlyList<_Markdown._Run> runs = _Markdown._Format("## The **Plan**\n- use `id`\nok");
		Assert.That(runs, Is.EqualTo(new[]
		{
			new _Markdown._Run("The Plan\n", _Markdown._RunStyle.HEADING),
			new _Markdown._Run("• use ", _Markdown._RunStyle.NORMAL),
			new _Markdown._Run("id", _Markdown._RunStyle.CODE),
			new _Markdown._Run("\n", _Markdown._RunStyle.NORMAL),
			new _Markdown._Run("ok", _Markdown._RunStyle.NORMAL)
		}));

		Assert.Multiple(() =>
		{
			Assert.That(_Markdown._IsSql(new _Markdown._Block(true, "x", "sql", true)), Is.True);
			Assert.That(_Markdown._IsSql(new _Markdown._Block(true, "x", string.Empty, true)), Is.True);
			Assert.That(_Markdown._IsSql(new _Markdown._Block(true, "x", "pgsql", true)), Is.True);
			Assert.That(_Markdown._IsSql(new _Markdown._Block(true, "x", "csharp", true)), Is.False);
		});
	}


	/// <summary>The instructions name the database and the notes; the context leaves out what has been sent before.</summary>
	[Test]
	public void Prompts()
	{
		string instructions = _Prompts._GetInstructions("SQLite", "3.45", "sqlite", "Amounts are in cents.");
		Assert.Multiple(() =>
		{
			Assert.That(instructions, Does.Contain("Connected database: SQLite, server version 3.45"));
			Assert.That(instructions, Does.Contain("SQL dialect: sqlite"));
			Assert.That(instructions, Does.Contain("Amounts are in cents."));
			Assert.That(_Prompts._GetInstructions(null, null, null, string.Empty), Does.Contain("not connected"));
			Assert.That(instructions, Does.Contain("You cannot execute SQL").And.Not.Contain("find_objects").And.Not.Contain("run_query").And.Not.Contain("not allowed"));
			Assert.That(_Prompts._GetInstructions("SQLite", null, null, string.Empty, false), Does.Contain("not allowed you to see the structure"));
			Assert.That(_Prompts._GetInstructions(null, null, null, string.Empty, false), Does.Not.Contain("not allowed"), "Not connected, the structure does not matter.");
			Assert.That(_Prompts._GetInstructions("SQLite", null, null, string.Empty, true, true, false), Does.Contain("find_objects").And.Contain("You cannot execute SQL"));
			Assert.That(_Prompts._GetInstructions("SQLite", null, null, string.Empty, true, true, true), Does.Contain("run_query").And.Not.Contain("You cannot execute SQL"));
		});

		string first = _Prompts._GetContext("SELECT 1", "TABLE a (id INTEGER)\nTABLE b (id INTEGER)\n", "Help: text", []);
		_ChatEntry question = new(_ChatEntry._USER, "Why?") { _Context = first };
		string second = _Prompts._GetContext("SELECT 1", "TABLE b (id INTEGER)\nTABLE c (id INTEGER)\n", "Help: text", [question]);
		Assert.Multiple(() =>
		{
			Assert.That(first, Does.Contain("```sql\nSELECT 1\n```").And.Contain("TABLE a").And.Contain("Help: text"));
			Assert.That(second, Is.EqualTo("Structure of the database:\nTABLE c (id INTEGER)\n"));
			Assert.That(question._SentText, Does.StartWith("<context>\n").And.EndWith("</context>\n\nWhy?"));
			Assert.That(new _ChatEntry(_ChatEntry._USER, "Hi")._SentText, Is.EqualTo("Hi"));
			Assert.That(_Prompts._GetActionText(_ChatAction.EXPLAIN, " SELECT 1 "), Does.EndWith("\n\n```sql\nSELECT 1\n```"));
		});
	}


	/// <summary>Questions about errors name the statement, the message and the position; questions about plans contain the
	///          plan.</summary>
	[Test]
	public void Prompts_ErrorAndPlan()
	{
		string one = _Prompts._GetErrorText([ new _RunRecord._Error("SELECT x\nFROM t", "no such column: x ```", 14) ]);
		string two = _Prompts._GetErrorText([ new _RunRecord._Error("SELECT x FROM t", "a", null), new _RunRecord._Error("SELECT x FROM t", "b", null),
											  new _RunRecord._Error(null, "Connection lost", null) ]);
		string plan = _Prompts._GetPlanText([ new _RunRecord._Plan("SELECT * FROM t", "SCAN t\n") ]);
		string longPlan = _Prompts._GetPlanText([ new _RunRecord._Plan(string.Empty, new string('a', (_Prompts._MAX_PLAN_LENGTH + 100))) ]);
		string instructions = _Prompts._GetInstructions("SQLite", null, null, string.Empty);

		Assert.Multiple(() =>
		{
			Assert.That(one, Does.StartWith("Explain this error and how to fix it.\n\n```sql\nSELECT x\nFROM t\n```\n\n"));
			Assert.That(one, Does.EndWith("Error message (line 2, column 6):\n```text\nno such column: x '''\n```"), "Backticks cannot end the block.");
			Assert.That(two, Does.StartWith("Explain these errors and how to fix them."));
			Assert.That(two.Split("```sql").Length, Is.EqualTo(2), "The same statement is sent once.");
			Assert.That(two, Does.EndWith("Error message:\n```text\nConnection lost\n```"));
			Assert.That(plan, Does.Contain("```sql\nSELECT * FROM t\n```\n\nExecution plan:\n```text\nSCAN t\n```"));
			Assert.That(longPlan, Does.Not.Contain("```sql").And.EndWith("a\n...\n```"));
			Assert.That(longPlan.Length, Is.LessThan(_Prompts._MAX_PLAN_LENGTH + 400));
			Assert.That(instructions, Does.Contain("To explain an error").And.Contain("To analyze an execution plan"));
		});
	}


	/// <summary>A run keeps its errors and, if it has explained statements, its plans; statements are found in the editor.</summary>
	[Test]
	public async Task RunRecord()
	{
		SqlStatement statement = new("SELECT x FROM t", 0, 15, SqlStatementKind.QUERY, "SELECT");
		SqlRun run = await _RunAsync("SELECT x FROM t", new SqlError(statement, new InvalidOperationException("no such column: x"), 7),
									 new SqlPlan(statement, [ new SqlPlanNode("SCAN t", [ new SqlPlanNode("USE INDEX ix") ]) ]));

		_RunRecord executed = _RunRecord._Create(new PlugInRunEventArgs(run, false));
		_RunRecord explained = _RunRecord._Create(new PlugInRunEventArgs(run, true, new InvalidOperationException("Connection lost")));
		Assert.Multiple(() =>
		{
			Assert.That(executed._HasErrors && (!executed._HasPlans), Is.True, "Plans are only kept for explained runs.");
			Assert.That(executed._Errors.Single(), Is.EqualTo(new _RunRecord._Error("SELECT x FROM t", "no such column: x", 7)));
			Assert.That(explained._Errors.Select(m => m._Message), Is.EqualTo(new[] { "no such column: x", "Connection lost" }));
			Assert.That(explained._Errors[1]._Statement, Is.Null);
			Assert.That(explained._Plans.Single(), Is.EqualTo(new _RunRecord._Plan("SELECT x FROM t", "SCAN t\n  USE INDEX ix\n")), "Line breaks are LF.");

			Assert.That(_RunRecord._GetLineColumn("ab\ncd", 0), Is.EqualTo((1, 1)));
			Assert.That(_RunRecord._GetLineColumn("ab\ncd", 4), Is.EqualTo((2, 2)));
			Assert.That(_RunRecord._GetLineColumn("ab\ncd", 99), Is.EqualTo((2, 3)));

			Assert.That(_RunRecord._FindStatement("SELECT 1;\nSELECT x FROM t;\n", " SELECT x FROM t "), Is.EqualTo((10, 15, "SELECT x FROM t")));
			Assert.That(_RunRecord._FindStatement("SELECT 1; SELECT 1;", "SELECT 1"), Is.Null, "A statement that is there twice is not replaced.");
			Assert.That(_RunRecord._FindStatement("SELECT 2", "SELECT 1"), Is.Null);
			Assert.That(_RunRecord._FindStatement("SELECT 2", " "), Is.Null);
		});
	}


	/// <summary>Sections of the help are found by the words of a question.</summary>
	[Test]
	public void HelpIndex()
	{
		string folder = Path.Combine(_Dir, "help", "en");
		Directory.CreateDirectory(folder);
		File.WriteAllText(Path.Combine(folder, "variables.html"), "<html><style>h2 { color: red; }</style><body><h1>Bind Variables</h1>" +
																   "<p>Use /set to define bind &amp; other variables.</p><h2>Prefixes</h2><p>Each database has prefixes.</p></body></html>");

		IReadOnlyList<_HelpIndex._Section> sections = _HelpIndex._Parse(File.ReadAllText(Path.Combine(folder, "variables.html")));
		_HelpIndex index = new(Path.Combine(_Dir, "help"));
		Assert.Multiple(() =>
		{
			Assert.That(sections.Select(m => m._Title), Is.EqualTo(new[] { "Bind Variables", "Prefixes" }));
			Assert.That(sections[0]._Text, Is.EqualTo("Use /set to define bind & other variables."));
			Assert.That(index._Find("How do I set bind variables?", ["de", "en"]), Does.StartWith("Bind Variables: Use /set"));
			Assert.That(index._Find("Something else entirely", ["en"]), Is.Null);
			Assert.That(new _HelpIndex(null)._Find("bind variables", ["en"]), Is.Null);
		});
	}


	/// <summary>Messages that do not fit any more are summarized; the summary takes their place in the instructions.</summary>
	[Test]
	public void History_Summary()
	{
		List<_ChatEntry> messages = [];
		for(int i = 0; i < 10; i++)
		{
			messages.Add(new _ChatEntry(_ChatEntry._USER, "Question " + i + " " + new string('q', 90)));
			messages.Add(new _ChatEntry(_ChatEntry._ASSISTANT, "Answer " + i + " " + new string('a', 90)));
		}
		_ChatEntry question = new(_ChatEntry._USER, "Next?");
		messages.Add(question);
		messages[0]._Summarized = true;
		messages[1]._Summarized = true;

		List<_ChatEntry> open = _History._GetOpen(messages, question);
		string text = _Prompts._GetSummaryText("Earlier: table ix2.calloffs.", [ messages[2], messages[3] ]);
		Assert.Multiple(() =>
		{
			Assert.That(open, Has.Count.EqualTo(18), "Summarized messages and the question are left out.");
			Assert.That(_History._GetStart(open, 100000, 40), Is.Zero);
			Assert.That(_History._GetStart(open, 999, 40), Is.EqualTo(10), "The messages sent start with a question.");
			Assert.That(_History._GetStart(open, 100000, 5), Is.EqualTo(14));
			Assert.That(_History._GetStart(open, 10, 40), Is.EqualTo(18));
			Assert.That(_History._GetStart([], 10, 40), Is.Zero);
			Assert.That(text, Does.StartWith("Summary of the conversation before:\nEarlier: table ix2.calloffs.\n\n"));
			Assert.That(text, Does.Contain("User: Question 1 ").And.Contain("Joey: Answer 1 ").And.Not.Contain("Question 2"));
			Assert.That(_Prompts._GetSummaryText(string.Empty, [ new _ChatEntry(_ChatEntry._USER, new string('x', 7000)) ]), Has.Length.LessThan(6100));
			Assert.That(_Prompts._AddSummary("Rules.", " "), Is.EqualTo("Rules."));
			Assert.That(_Prompts._AddSummary("Rules.\n", "Notes"), Does.StartWith("Rules.\n\nSummary of the earlier part").And.EndWith(":\nNotes"));
			Assert.That(_Prompts._SUMMARY_INSTRUCTIONS, Does.Contain("sql blocks"));
		});
	}


	/// <summary>The chat, the notes and the permission are kept per connection.</summary>
	[Test]
	public void ConnectionStore()
	{
		_ConnectionStore store = new(Path.Combine(_Dir, "aiassistant"));
		_ConnectionData data = new() { _Notes = "Amounts in cents; ids are UUIDs", _SchemaAllowed = true };
		data._Messages.Add(new _ChatEntry(_ChatEntry._USER, "Hi, {there}") { _Context = "TABLE a (id)" });
		data._Messages.Add(new _ChatEntry(_ChatEntry._ASSISTANT, "```sql\nSELECT 1;\n```"));
		data._Messages.Add(new _ChatEntry(_ChatEntry._ASSISTANT, "# ix2.assets") { _Document = "ix2.assets", _Summarized = true });
		data._Summary = "The user works on ix2.assets.";
		store._Save("conn/1:a", data);

		_ConnectionData read = store._Load("conn/1:a");
		Assert.Multiple(() =>
		{
			Assert.That(Path.GetFileName(store._GetFileName("conn/1:a")), Does.Not.Contain("/").And.Not.Contain(":").And.EndWith(".chat"));
			Assert.That(read._Notes, Is.EqualTo(data._Notes));
			Assert.That(read._SchemaAllowed, Is.True);
			Assert.That(read._Messages.Select(m => (m._Role, m._Text, m._Context, m._Document)), Is.EqualTo(data._Messages.Select(m => (m._Role, m._Text, m._Context, m._Document))));
			Assert.That(read._Messages.Select(m => m._IsDocument), Is.EqualTo(new[] { false, false, true }));
			Assert.That(read._Messages.Select(m => m._Summarized), Is.EqualTo(new[] { false, false, true }));
			Assert.That(read._Summary, Is.EqualTo("The user works on ix2.assets."));
			Assert.That(store._Load("other")._Messages, Is.Empty);
		});

		for(int i = 0; i < (_ConnectionStore._MAX_MESSAGES + 10); i++) { data._Messages.Add(new _ChatEntry(_ChatEntry._USER, "m" + i)); }
		store._Save("conn/1:a", data);
		Assert.That(store._Load("conn/1:a")._Messages, Has.Count.EqualTo(_ConnectionStore._MAX_MESSAGES));

		_ConnectionData windows = new() { _Notes = "a\r\nb" };
		windows._Messages.Add(new _ChatEntry(_ChatEntry._USER, "x\r\ny") { _Context = "c\r\nd" });
		store._Save("crlf", windows);
		_ConnectionData normalized = store._Load("crlf");
		Assert.That((normalized._Notes, normalized._Messages[0]._Text, normalized._Messages[0]._Context), Is.EqualTo(("a\nb", "x\ny", "c\nd")),
					"Line breaks are read as LF, also where the file has CR LF.");

		store._Delete("conn/1:a");
		Assert.That(store._Load("conn/1:a")._Notes, Is.Empty);
	}


	/// <summary>"Document Tables…" finds the tables and views of a container and asks about each with its structure; a fence
	///          around the whole answer is removed.</summary>
	[Test]
	public async Task Documenter()
	{
		SqliteProvider provider = new() { File = Path.Combine(_Dir, "document.db"), CreateIfMissing = true };
		await provider.OpenAsync();
		try
		{
			SqlRun run = new(_SCHEMA);
			await run.CollectAsync(provider.Descriptor.CreateInterpreter(provider).ExecuteAsync(_SCHEMA));

			SqlCatalogCache cache = new(provider.Catalog);
			ICatalogItem container = (await cache.GetContainersAsync()).First();
			IReadOnlyList<ICatalogItem> items = await _Documenter._GetRelationsAsync(cache, container, default);
			ICatalogItem order = items.Single(m => m.Name == "order");

			_TestChatClient client = new("```markdown\n# order\n\n| Column | Type |\n|---|---|\n| id | INTEGER |\n```");
			string text = await _Documenter._DocumentAsync(client, new _SchemaContext(provider.Catalog, SqliteLanguage.Instance), order, "Rules.", false, default);

			Assert.Multiple(() =>
			{
				Assert.That(items.Select(m => m.Name), Is.EquivalentTo(new[] { "customer", "order", "product", "v_customer" }));
				Assert.That(text, Is.EqualTo("# order\n\n| Column | Type |\n|---|---|\n| id | INTEGER |"));
				Assert.That(client.Instructions, Is.EqualTo("Rules."));
				Assert.That(client.Question, Does.Contain("documentation of the table").And.Contain("customer_id").And.Contain("ix_order_customer"));
				Assert.That(client.Tools, Is.Null.Or.Empty);
				Assert.That(Path.GetFileName(_Documenter._GetPath(_Dir, order)), Does.EndWith(".md").And.Contain("order"));
				Assert.That(_Documenter._Unwrap("```\nx\n```"), Is.EqualTo("x"));
				Assert.That(_Documenter._Unwrap("```sql\nSELECT 1\n```"), Is.EqualTo("```sql\nSELECT 1\n```"), "SQL blocks are kept.");
				Assert.That(_Documenter._Unwrap(" # T\n\nText "), Is.EqualTo("# T\n\nText"));
				Assert.That(_Documenter._IsToolError(new InvalidOperationException("This model does not support tools")), Is.True);
			});

			Assert.That(async () => await _Documenter._DocumentAsync(new _TestChatClient(" "), new _SchemaContext(provider.Catalog, SqliteLanguage.Instance), order, "Rules.", false, default),
						Throws.InstanceOf<InvalidOperationException>());
		}
		finally { await provider.DisposeAsync(); }
	}


	/// <summary>The names of a statement are found in the catalog and described with columns and keys.</summary>
	[Test]
	public async Task SchemaContext()
	{
		IReadOnlyList<string[]> names = _SchemaContext._GetNames(SqliteLanguage.Instance, "SELECT * FROM main.\"order\" o JOIN customer c ON c.id = o.customer_id");
		Assert.That(names.Select(m => string.Join("|", m)), Does.Contain("main|order").And.Contain("customer").And.Contain("c|id"));

		SqliteProvider provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true };
		await provider.OpenAsync();
		try
		{
			SqlRun run = new(_SCHEMA);
			await run.CollectAsync(provider.Descriptor.CreateInterpreter(provider).ExecuteAsync(_SCHEMA));
			Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);

			_SchemaContext context = new(provider.Catalog, SqliteLanguage.Instance);
			IReadOnlyList<ICatalogItem> items = await context._FindAsync(["SELECT * FROM \"order\" JOIN customer ON 1 = 1", "unknown_table"], default);
			string text = await context._DescribeAsync(items, false, default);
			string indexes = await context._DescribeAsync(items, true, default);

			Assert.Multiple(() =>
			{
				Assert.That(items.Select(m => m.Name), Is.EquivalentTo(new[] { "order", "customer" }));
				Assert.That(text, Does.Contain("customer_id INTEGER REFERENCES customer(id)"));
				Assert.That(text, Does.Contain("id INTEGER PRIMARY KEY"));
				Assert.That(text, Does.Contain("Other tables and views: ").And.Contain("product").And.Contain("v_customer"));
				Assert.That(text, Does.Not.Contain("INDEX ON"));
				Assert.That(indexes.Split('\n').Where(m => m.StartsWith("INDEX ON ", StringComparison.Ordinal)),
							Has.One.Contains("order").And.Contains("CREATE INDEX ix_order_customer ON \"order\" (customer_id)"));
			});
		}
		finally { await provider.DisposeAsync(); }
	}


	/// <summary>Questions about tables, views and results name the object; a result is sent with its rows only if they may be
	///          sent, at most 50 of them.</summary>
	[Test]
	public void Prompts_CatalogAndResult()
	{
		SqlStatement statement = new("SELECT id, name FROM customer", 0, 29, SqlStatementKind.QUERY, "SELECT");
		SqlColumn[] columns = [ new(0, "id", "INTEGER", typeof(long)), new(1, "name", "TEXT", typeof(string)) ];
		SqlTable small = new(statement, columns, [ [ 1L, "Alice" ], [ 2L, null ] ], false);
		SqlTable large = new(statement, columns, Enumerable.Range(1, 60).Select(m => new object?[] { (long) m, "n" + m }).ToArray(), false);
		SqlTable more = new(statement, columns, [ [ 1L, "Alice" ] ], true);

		(string text, int rows) = _ChatTools._FormatTable(small);
		string withRows = _Prompts._GetResultText(small, text);
		string withoutRows = _Prompts._GetResultText(small, null);
		Assert.Multiple(() =>
		{
			Assert.That(_Prompts._GetCatalogText(_CatalogAction.DESCRIBE, "ix2.suppliers", false), Does.Contain("table ix2.suppliers"));
			Assert.That(_Prompts._GetCatalogText(_CatalogAction.DESCRIBE, "ix2.v_sup", true), Does.Contain("view ix2.v_sup"));
			Assert.That(_Prompts._GetCatalogText(_CatalogAction.QUERIES, "ix2.suppliers", false), Does.Contain("example queries for ix2.suppliers"));
			Assert.That(_Prompts._GetCatalogText(_CatalogAction.DOCUMENT, "ix2.suppliers", false), Does.Contain("Markdown").And.Contain("indexes").And.Contain("only with the document"));
			Assert.That(_Prompts._GetCatalogText(_CatalogAction.DOCUMENT, "ix2.v_sup", true), Does.Contain("only with the document"));
			Assert.That(_Prompts._GetFileName("ix2.assets"), Is.EqualTo("ix2.assets.md"));
			Assert.That(_Prompts._GetFileName("[dbo].\"a/b\":c?"), Is.EqualTo("[dbo]._a_b__c_.md"));
			Assert.That(_Prompts._GetFileName(" "), Is.EqualTo("joey.md"));
			Assert.That(_Prompts._ToFileText("\n# T\n\n| a |\r\n"), Is.EqualTo("# T\r\n\r\n| a |\r\n"));
			Assert.That((text, rows), Is.EqualTo(("| id | name |\n| --- | --- |\n| 1 | Alice |\n| 2 | NULL |\n(2 rows)\n", 2)));
			Assert.That(withRows, Does.Contain("```sql\nSELECT id, name FROM customer\n```").And.Contain("Columns: id INTEGER, name TEXT").And.EndWith("Rows:\n| id | name |\n| --- | --- |\n| 1 | Alice |\n| 2 | NULL |\n(2 rows)"));
			Assert.That(withoutRows, Does.Contain("have not been sent").And.Not.Contain("Alice"));
			Assert.That(_ChatTools._FormatTable(large), Is.EqualTo((string.Join("", new[] { "| id | name |\n| --- | --- |\n" }.Concat(Enumerable.Range(1, 50).Select(m => "| " + m + " | n" + m + " |\n"))) +
																	 "(50 rows shown; there are more)\n", 50)));
			Assert.That(_ChatTools._FormatTable(more).Text, Does.EndWith("(1 row shown; there are more)\n"));
			SqlTable pipes = new(statement, columns, [ [ 1L, "a|b" ] ], false);
			Assert.That(_Markdown._GetTable(_Markdown._Split(_ChatTools._FormatTable(pipes).Text)[0]._Text).Rows[0], Is.EqualTo(new[] { "1", "a|b" }),
						"Results are Markdown tables; pipes in values are escaped.");
		});
	}


	/// <summary>Columns without a declared reference whose names point to a table are marked for the model.</summary>
	[Test]
	public async Task SchemaContext_GuessReference()
	{
		const string schema = """
			CREATE TABLE suppliers (id INTEGER PRIMARY KEY, shortname TEXT, name TEXT);
			CREATE TABLE contracts (id INTEGER PRIMARY KEY, ksupplier INTEGER, category_id INTEGER);
			CREATE TABLE categories (id INTEGER PRIMARY KEY, title TEXT);
			CREATE TABLE calloffs (id INTEGER PRIMARY KEY, kcontract INTEGER, contact TEXT, kind TEXT);
			""";

		SqliteProvider provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true };
		await provider.OpenAsync();
		try
		{
			await new SqlRun(schema).CollectAsync(provider.Descriptor.CreateInterpreter(provider).ExecuteAsync(schema));

			_SchemaContext context = new(provider.Catalog, SqliteLanguage.Instance);
			IReadOnlyList<ICatalogItem> items = await context._FindAsync(["SELECT * FROM calloffs, contracts"], default);
			string text = await context._DescribeItemsAsync(items, false, default);
			string[] lines = text.Split('\n');
			string calloffs = lines.Single(m => m.Contains("calloffs ("));
			string contracts = lines.Single(m => m.Contains("contracts ("));

			Assert.Multiple(() =>
			{
				Assert.That(calloffs, Does.Match(@"kcontract INTEGER \(name suggests a reference to (main\.)?contracts\)"));
				Assert.That(contracts, Does.Match(@"ksupplier INTEGER \(name suggests a reference to (main\.)?suppliers\)"));
				Assert.That(contracts, Does.Match(@"category_id INTEGER \(name suggests a reference to (main\.)?categories\)"));
				Assert.That(calloffs, Does.Contain("contact TEXT,").And.Contain("kind TEXT)"), "Names that do not point to a table are not marked.");
				Assert.That(calloffs, Does.Contain("id INTEGER PRIMARY KEY,"));
			});
		}
		finally { await provider.DisposeAsync(); }
	}


	/// <summary>Only single statements that read are allowed as queries of Joey.</summary>
	/// <param name="sql">Query.</param>
	/// <param name="allowed">Determines if the query is allowed.</param>
	[TestCase("SELECT * FROM customer", true)]
	[TestCase("WITH x AS (SELECT 1 AS a) SELECT a FROM x", true)]
	[TestCase("select name from customer where name = 'delete me' -- update", true)]
	[TestCase("SELECT \"customer\".name FROM customer", true)]
	[TestCase("DELETE FROM customer", false)]
	[TestCase("SELECT 1; SELECT 2", false)]
	[TestCase("SELECT * INTO copy FROM customer", false)]
	[TestCase("WITH d AS (DELETE FROM customer RETURNING *) SELECT * FROM d", false)]
	[TestCase("SELECT * FROM customer WHERE id = :id", false)]
	[TestCase("SELECT * FROM customer FOR UPDATE", false)]
	[TestCase("PRAGMA table_info(customer)", false)]
	[TestCase("", false)]
	public void ChatTools_CheckQuery(string sql, bool allowed)
	{
		string? refused = _ChatTools._CheckQuery(SqliteLanguage.Instance, sql);
		Assert.That((refused is null), Is.EqualTo(allowed), refused);
	}


	/// <summary>The tools find objects, describe tables and get definitions; every call is logged.</summary>
	[Test]
	public async Task ChatTools_Lookup()
	{
		SqliteProvider provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true };
		await provider.OpenAsync();
		try
		{
			await new SqlRun(_SCHEMA).CollectAsync(provider.Descriptor.CreateInterpreter(provider).ExecuteAsync(_SCHEMA));

			using _ChatTools tools = new(new _SchemaContext(provider.Catalog, SqliteLanguage.Instance), null);
			List<string> status = [];
			tools._Status = status.Add;

			string found = await tools._FindObjectsAsync("CUST", default);
			string described = await tools._DescribeTablesAsync(["order", "nothing"], default);
			string definition = await tools._GetDefinitionAsync("v_customer", default);
			string missing = await tools._GetDefinitionAsync("nothing", default);
			string unknown = await tools._FindObjectsAsync("xyz", default);
			string query = await tools._RunQueryAsync("SELECT 1", default);
			Assert.Multiple(() =>
			{
				Assert.That(tools._CanQuery, Is.False);
				Assert.That(tools._Create().Select(m => m.Name), Is.EqualTo(new[] { "find_objects", "describe_tables", "get_definition" }));
				Assert.That(found.Split('\n', StringSplitOptions.RemoveEmptyEntries), Has.Some.Match("^TABLE .*customer$").And.Some.Match("^VIEW .*v_customer$"));
				Assert.That(found, Does.Not.Contain("product"));
				Assert.That(described, Does.Contain("customer_id INTEGER REFERENCES customer(id)").And.Contain("INDEX ON").And.Contain("Not found: nothing"));
				Assert.That(described, Does.Not.Contain("Other tables"));
				Assert.That(definition, Does.Contain("SELECT id, name FROM customer"));
				Assert.That(missing, Is.EqualTo("Not found: nothing"));
				Assert.That(unknown, Is.EqualTo("No object found."));
				Assert.That(status, Has.Count.EqualTo(5));
				Assert.That(tools._Log, Does.StartWith("find_objects(CUST)\n").And.Contain("describe_tables(order, nothing)\n").And.Contain("get_definition(v_customer)\n"));
				Assert.That(query, Is.EqualTo("Queries are not allowed."));
			});
		}
		finally { await provider.DisposeAsync(); }
	}


	/// <summary>A query runs only if it reads and the user confirms it; at most 50 rows are returned.</summary>
	[Test]
	public async Task ChatTools_Query()
	{
		SqliteProvider provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true };
		await provider.OpenAsync();
		try
		{
			ISqlInterpreter interpreter = provider.Descriptor.CreateInterpreter(provider);
			await new SqlRun(_SCHEMA).CollectAsync(interpreter.ExecuteAsync(_SCHEMA + "INSERT INTO customer VALUES (1, 'Alice'), (2, 'Bob');"));

			List<string> asked = [];
			bool confirm = true;
			async Task<string?> handler(string sql, CancellationToken cancellationToken)
			{
				asked.Add(sql);
				if(!confirm) { return null; }

				await using ISqlRowReader reader = await interpreter.OpenReaderAsync(sql, cancellationToken);
				return (await _ChatTools._FormatAsync(reader, cancellationToken)).Text;
			}

			using _ChatTools tools = new(new _SchemaContext(provider.Catalog, SqliteLanguage.Instance), handler);
			string customers = await tools._RunQueryAsync(" SELECT id, name FROM customer ORDER BY id ", default);
			string values = await tools._RunQueryAsync("SELECT NULL AS a, x'0102' AS b, 1.5 AS c, 'x' || char(10) || 'y' AS d", default);
			string many = await tools._RunQueryAsync("WITH RECURSIVE n(x) AS (SELECT 1 UNION ALL SELECT x + 1 FROM n WHERE x < 60) SELECT x FROM n", default);
			string none = await tools._RunQueryAsync("SELECT * FROM customer WHERE id = 0", default);
			string changed = await tools._RunQueryAsync("DELETE FROM customer", default);
			confirm = false;
			string refused = await tools._RunQueryAsync("SELECT * FROM product", default);

			Assert.Multiple(() =>
			{
				Assert.That(tools._CanQuery, Is.True);
				Assert.That(tools._Create().Select(m => m.Name), Does.Contain("run_query"));
				Assert.That(customers, Is.EqualTo("| id | name |\n| --- | --- |\n| 1 | Alice |\n| 2 | Bob |\n(2 rows)\n"));
				Assert.That(values, Is.EqualTo("| a | b | c | d |\n| --- | --- | --- | --- |\n| NULL | <binary, 2 bytes> | 1.5 | x y |\n(1 row)\n"));
				Assert.That(many.Split('\n'), Has.Length.EqualTo(_ChatTools._MAX_ROWS + 4));
				Assert.That(many, Does.EndWith("\n| 50 |\n(50 rows shown; there are more)\n"));
				Assert.That(none, Is.EqualTo("| id | name |\n| --- | --- |\n(no rows)\n"));
				Assert.That(changed, Does.StartWith("Not run."));
				Assert.That(refused, Does.StartWith("Not run: the user has refused"));
				Assert.That(asked, Has.Count.EqualTo(5), "The query that changes data is not shown to the user.");
				Assert.That(asked[0], Is.EqualTo("SELECT id, name FROM customer ORDER BY id"));
				Assert.That(tools._Log, Does.Contain("run_query(DELETE FROM customer)\nNot run."));
			});

			SqlRun count = new("SELECT COUNT(*) FROM customer");
			await count.CollectAsync(interpreter.ExecuteAsync(count.Script));
			Assert.That(count.Results.OfType<SqlTable>().Single().Rows[0][0], Is.EqualTo(2L), "Nothing has been deleted.");
		}
		finally { await provider.DisposeAsync(); }
	}


	/// <summary>The plug-in adds the options, the panel and the commands in rqoon, and nothing in other applications.</summary>
	[Test]
	public void PlugIn_Initialize()
	{
		PlugInHost other = new("rqsh", new Version(4, 0), _Dir);
		new AiAssistantPlugIn().Initialize(other);
		Assert.That(other.Panels.Count + other.Options.Count + other.MenuCommands.Count, Is.Zero);

		using PlugInHost host = new("rqoon", new Version(4, 0), _Dir);
		AiAssistantPlugIn plugIn = new();
		plugIn.Initialize(host);

		Assert.Multiple(() =>
		{
			Assert.That(plugIn._State, Is.Not.Null);
			Assert.That(host.Panels.Select(m => m.Key), Is.EqualTo(new[] { "aiassistant.chat" }));
			Assert.That(host.Panels[0].Position, Is.EqualTo(((_AiOptions) host.Options[0].Options).PanelPosition));
			Assert.That(host.Panels[0].Shortcut, Is.EqualTo("Ctrl+J"));
			Assert.That(host.Options, Has.Count.EqualTo(1));
			Assert.That(host.Options[0].Options, Is.InstanceOf<_AiOptions>());
			Assert.That(host.Options[0].EditorFactory?.Invoke(), Is.InstanceOf<_AiOptionsEditor>());
			Assert.That(host.MenuCommands.Select(m => m.Path), Is.EqualTo(new[] { PlugInMenuPaths.QUERY, PlugInMenuPaths.EDITOR, PlugInMenuPaths.LOG, PlugInMenuPaths.RESULT,
																				  PlugInMenuPaths.EXPLORER_TABLE, PlugInMenuPaths.EXPLORER_VIEW, PlugInMenuPaths.EXPLORER_SCHEMA }));
			Assert.That(host.MenuCommands[6].Command.Items.Select(m => m.Symbol), Is.EqualTo(new[] { "dbai:menu.documenttables" }));
			Assert.That(host.MenuCommands[3].Command.Items.Select(m => m.Symbol), Is.EqualTo(new[] { "dbai:menu.result" }));
			Assert.That(host.MenuCommands[4].Command.Items.Select(m => m.Symbol), Is.EqualTo(new[] { "dbai:menu.describetable", "dbai:menu.queries", "dbai:menu.document" }));
			Assert.That(host.MenuCommands[5].Command.Items.Select(m => m.Symbol), Is.EqualTo(new[] { "dbai:menu.describeview", "dbai:menu.queries", "dbai:menu.document" }));
			Assert.That(host.MenuCommands[2].Command.Items.Select(m => m.Symbol), Is.EqualTo(new[] { "dbai:menu.explain", "dbai:menu.improve", "dbai:menu.logerror", "dbai:menu.plan" }));
			Assert.That(host.MenuCommands[0].Command.Items.Select(m => m.Shortcut), Is.EqualTo(new[] { "Ctrl+Shift+E", "Ctrl+Shift+I", "Ctrl+Shift+K", "Ctrl+Shift+P", "Ctrl+Shift+R" }));
			Assert.That(host.MenuCommands[1].Command.Items.Select(m => m.Shortcut), Has.All.Null);
		});

		_AiOptions defaults = new();
		Assert.Multiple(() =>
		{
			Assert.That(defaults.Enabled, Is.False);
			Assert.That(defaults.UseSharedSettings, Is.False);
			Assert.That(defaults.SchemaAccess, Is.EqualTo(_SchemaAccess.ASK));
			Assert.That(defaults.PanelPosition, Is.EqualTo(PlugInPanelPosition.LAST));
			Assert.That(defaults.Settings.Select(m => m.Name), Is.EqualTo(new[] { "Enabled", "UseSharedSettings", "SchemaAccess", "UseTools", "AllowQueries", "SendResults", "ReviewMemory",
																					 "PanelPosition", "SeparateWindow" }));
			Assert.That((defaults.UseTools, defaults.AllowQueries, defaults.SendResults), Is.EqualTo((true, true, false)));
			Assert.That(defaults.SeparateWindow, Is.False);
			Assert.That(defaults.ReviewMemory, Is.False);
		});

		_AiOptions options = (_AiOptions) host.Options[0].Options;
		PlugInPanelPosition moved = ((options.PanelPosition == PlugInPanelPosition.LAST) ? PlugInPanelPosition.AFTER_SCRIPTS : PlugInPanelPosition.LAST);
		options.PanelPosition = moved;
		plugIn._State!._OnSettingsChanged();
		Assert.That(host.Panels[0].Position, Is.EqualTo(moved), "Saving the settings moves the panel.");

		host.Panels[0].IsDocked = false;
		host.Panels[0].Position = PlugInPanelPosition.BEFORE_SCRIPTS;
		plugIn._State._SyncFromPanel();
		Assert.That((options.SeparateWindow, options.PanelPosition), Is.EqualTo((true, PlugInPanelPosition.BEFORE_SCRIPTS)), "The settings show the panel as it is.");
		options.SeparateWindow = false;
		plugIn._State._OnSettingsChanged();
		Assert.That(host.Panels[0].IsDocked, Is.True, "Saving the settings docks the panel.");
	}


	/// <summary>The client command <c>/ai</c> asks Joey in the window of the interpreter; it needs a question, AI support and a
	///          window.</summary>
	[Test]
	public async Task AiCommand()
	{
		using PlugInHost host = new("rqoon", new Version(4, 0), _Dir);
		AiAssistantPlugIn plugIn = new();
		plugIn.Initialize(host);
		_AiState state = plugIn._State!;

		SqliteProvider provider = new() { File = Path.Combine(_Dir, "command.db"), CreateIfMissing = true };
		await provider.OpenAsync();
		try
		{
			ISqlInterpreter interpreter = provider.Descriptor.CreateInterpreter(provider);
			ISqlClientCommand command = interpreter.ClientCommands.Single(m => m.Name == "ai");
			SqlStatement statement = new("/ai Why?", 0, 8, SqlStatementKind.CLIENT_COMMAND, "/ai");

			async Task<Exception?> run(params string[] arguments)
			{
				try
				{
					await foreach(SqlResult i in command.ExecuteAsync(interpreter, statement, arguments)) {}
					return null;
				}
				catch(Exception ex) { return ex; }
			}

			_TestWindow window = new() { Interpreter = interpreter };
			_TestWindow other = new();
			host.OnWindowOpened(other);
			host.OnWindowOpened(window);

			Exception? empty = await run(" ", ";");
			Exception? disabled = await run("Why?");
			((_AiOptions) host.Options[0].Options).Enabled = true;
			Exception? noPanel = await run("Why?");
			window.RaiseClosed();
			Exception? closed = await run("Why?");

			Assert.Multiple(() =>
			{
				Assert.That(command.Syntax, Does.EndWith("ai <question>"));
				Assert.That(_AiCommand._GetQuestion(["How", "many", "rows?;"]), Is.EqualTo("How many rows?"));
				Assert.That(empty, Is.InstanceOf<ArgumentException>());
				Assert.That(disabled, Is.InstanceOf<InvalidOperationException>().With.Message.Contain("disabled"));
				Assert.That(state._FindWindow(interpreter), Is.Null, "A closed window is not found.");
				Assert.That(noPanel, Is.InstanceOf<InvalidOperationException>().With.Message.Contain("still answering"), "The test window has no panel.");
				Assert.That(closed, Is.InstanceOf<InvalidOperationException>().With.Message.Contain("SQL window"));
			});
		}
		finally { await provider.DisposeAsync(); }
	}


	/// <summary>The plug-in follows the runs of the windows that are opened and keeps the last error of each window.</summary>
	[Test]
	public async Task State_LastError()
	{
		using PlugInHost host = new("rqoon", new Version(4, 0), _Dir);
		host.WindowOpened += (s, e) => throw new InvalidOperationException("A failing plug-in does not stop the others.");
		AiAssistantPlugIn plugIn = new();
		plugIn.Initialize(host);
		_AiState state = plugIn._State!;

		_TestWindow window = new();
		host.OnWindowOpened(window);

		SqlStatement statement = new("SELECT x", 0, 8, SqlStatementKind.QUERY, "SELECT");
		PlugInRunEventArgs failed = new(await _RunAsync("SELECT x", new SqlError(statement, new InvalidOperationException("no such column: x"))), false);
		window.RaiseRun(failed);
		Assert.That(state._GetLastError(window)?._Errors.Single()._Message, Is.EqualTo("no such column: x"));

		window.RaiseRun(new PlugInRunEventArgs(await _RunAsync("SELECT 1"), true));
		Assert.That(state._GetLastError(window), Is.Not.Null, "Explaining keeps the error.");
		window.RaiseRun(new PlugInRunEventArgs(await _RunAsync("SELECT 1"), false));
		Assert.That(state._GetLastError(window), Is.Null, "A run without errors removes it.");

		window.RaiseRun(failed);
		window.RaiseConnectionChanged();
		Assert.That(state._GetLastError(window), Is.Not.Null, "A change of the state of the connection keeps it.");
		window.ConnectionKey = "b";
		window.RaiseConnectionChanged();
		Assert.That(state._GetLastError(window), Is.Null, "Another connection removes it.");

		window.RaiseRun(failed);
		window.RaiseClosed();
		Assert.That(state._GetLastError(window), Is.Null, "Closing the window removes it.");
	}


	/// <summary>The zoom factor of the chat is limited, rounded to tenths and saved.</summary>
	[Test]
	public void State_Zoom()
	{
		_AiState state = new(_Dir, new _AiOptions(), null);
		int changes = 0;
		state._ZoomChanged += (s, e) => changes++;

		Assert.That(state._Zoom, Is.EqualTo(1F));
		state._SetZoom(1.26F);
		Assert.That(state._Zoom, Is.EqualTo(1.3F));
		state._SetZoom(9F);
		state._SetZoom(2.5F);
		Assert.Multiple(() =>
		{
			Assert.That(state._Zoom, Is.EqualTo(_AiState._MAX_ZOOM));
			Assert.That(changes, Is.EqualTo(2), "Setting the same factor again changes nothing.");
			Assert.That(new _AiState(_Dir, new _AiOptions(), null)._Zoom, Is.EqualTo(_AiState._MAX_ZOOM), "The factor is saved.");
		});

		state._SetZoom(0F);
		Assert.That(state._Zoom, Is.EqualTo(_AiState._MIN_ZOOM));
	}


	/// <summary>The model is described with its provider and where it runs.</summary>
	[Test]
	public void State_Describe()
	{
		Util.LanguageModels.ModelConfiguration local = new() { Provider = Util.LanguageModels.ModelProvider.OLLAMA, OllamaAddress = "http://localhost:11434", OllamaModel = "llama3.2" };
		Util.LanguageModels.ModelConfiguration cloud = new() { Provider = Util.LanguageModels.ModelProvider.OPENAI_COMPATIBLE, ApiAddress = "https://api.example.com/v1", ApiModel = "gpt" };

		Assert.Multiple(() =>
		{
			Assert.That(_AiState._IsLocal(local), Is.True);
			Assert.That(_AiState._IsLocal(cloud), Is.False);
			Assert.That(_AiState._Describe(local), Does.StartWith("Ollama · llama3.2"));
			Assert.That(_AiState._Describe(cloud), Does.StartWith("api.example.com · gpt"));
		});
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Collects a run from results.</summary>
	/// <param name="script">Script.</param>
	/// <param name="results">Results.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _RunAsync(string script, params SqlResult[] results)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(_EnumerateAsync(results));
		return rval;
	}


	/// <summary>Enumerates results asynchronously.</summary>
	/// <param name="results">Results.</param>
	/// <returns>Returns the results.</returns>
	private static async IAsyncEnumerable<SqlResult> _EnumerateAsync(IEnumerable<SqlResult> results)
	{
		foreach(SqlResult i in results)
		{
			await Task.Yield();
			yield return i;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _TestWindow                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a window for tests that raises its events on request.</summary>
	private sealed class _TestWindow: IPlugInWindow
	{
		/// <inheritdoc/>
		public event EventHandler? ConnectionChanged;

		/// <inheritdoc/>
		public event EventHandler? ScriptTabChanged { add {} remove {} }

		/// <inheritdoc/>
		public event EventHandler<PlugInRunEventArgs>? RunCompleted;

		/// <inheritdoc/>
		public event EventHandler? Closed;

		/// <inheritdoc/>
		public object Owner { get { return this; } }

		/// <inheritdoc/>
		public string? ConnectionName { get { return null; } }

		/// <inheritdoc/>
		public string? ConnectionKey { get; set; } = "a";

		/// <inheritdoc/>
		public bool IsConnected { get { return false; } }

		/// <inheritdoc/>
		public ISqlLanguage? Language { get { return null; } }

		/// <inheritdoc/>
		public string? ProviderName { get { return null; } }

		/// <inheritdoc/>
		public bool IsClosed { get; private set; }

		/// <inheritdoc/>
		public IPlugInContext CreateContext() { throw new NotSupportedException(); }

		/// <summary>Gets or sets the interpreter of the window, NULL for none.</summary>
		public ISqlInterpreter? Interpreter { get; set; }

		/// <inheritdoc/>
		public bool UsesInterpreter(ISqlInterpreter interpreter) { return ReferenceEquals(interpreter, Interpreter); }

		/// <inheritdoc/>
		public bool IsPanelVisible(string key) { return false; }

		/// <inheritdoc/>
		public object? ShowPanel(string key) { return null; }

		/// <inheritdoc/>
		public void HidePanel(string key) {}

		/// <summary>Raises <see cref="RunCompleted"/>.</summary>
		/// <param name="e">Event arguments.</param>
		public void RaiseRun(PlugInRunEventArgs e) { RunCompleted?.Invoke(this, e); }

		/// <summary>Raises <see cref="ConnectionChanged"/>.</summary>
		public void RaiseConnectionChanged() { ConnectionChanged?.Invoke(this, EventArgs.Empty); }

		/// <summary>Raises <see cref="Closed"/>.</summary>
		public void RaiseClosed()
		{
			IsClosed = true;
			Closed?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <summary>This class answers every question with the same text and records what has been asked.</summary>
	/// <param name="answer">Answer.</param>
	private sealed class _TestChatClient(string answer): IChatClient
	{
		/// <summary>Gets the instructions of the last question.</summary>
		public string? Instructions { get; private set; }

		/// <summary>Gets the text of the last question.</summary>
		public string? Question { get; private set; }

		/// <summary>Gets the tools of the last question.</summary>
		public IList<AITool>? Tools { get; private set; }

		/// <inheritdoc/>
		public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
		{
			Instructions = options?.Instructions;
			Tools = options?.Tools;
			Question = messages.Last().Text;
			return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, answer)));
		}

		/// <inheritdoc/>
		public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
																			  CancellationToken cancellationToken = default)
		{
			throw new NotSupportedException();
		}

		/// <inheritdoc/>
		public object? GetService(Type serviceType, object? serviceKey = null) { return null; }

		/// <inheritdoc/>
		public void Dispose() {}
	}
}
