namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Sqlite;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class tests the auto completion of the SQL editor with a SQLite catalog.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class SqlEditorCompletionTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the test schema.</summary>
	private const string _SCHEMA = """
		CREATE TABLE customer (id INTEGER PRIMARY KEY, name TEXT NOT NULL);
		CREATE TABLE "order item" (order_id INTEGER NOT NULL, line INTEGER NOT NULL, customer_id INTEGER REFERENCES customer (id),
								   PRIMARY KEY (order_id, line));
		CREATE TABLE product (id INTEGER PRIMARY KEY, title TEXT);
		CREATE TABLE note (id INTEGER PRIMARY KEY, created_by INTEGER REFERENCES customer, changed_by INTEGER REFERENCES customer);
		CREATE VIEW v_customer AS SELECT id, name FROM customer;
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Provider.</summary>
	private SqliteProvider _Provider = null!;

	/// <summary>Form that hosts the editor.</summary>
	private Form _Form = null!;

	/// <summary>Editor.</summary>
	private SqlEditor _Editor = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the SQLite provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqliteProviderDescriptor());
	}


	/// <summary>Creates the test database and the editor in a form off screen.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		_Provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true };
		Task.Run(async () =>
		{
			await _Provider.OpenAsync();

			SqlRun run = new(_SCHEMA);
			await run.CollectAsync(_Provider.Descriptor.CreateInterpreter(_Provider).ExecuteAsync(_SCHEMA));
			Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		}).GetAwaiter().GetResult();

		_Form = new Form() { StartPosition = FormStartPosition.Manual, Location = new(-20000, -20000), ShowInTaskbar = false, Size = new(400, 300) };
		_Editor = new SqlEditor() { Dock = DockStyle.Fill, Language = SqliteLanguage.Instance, CatalogCache = new(_Provider.Catalog) };
		_Form.Controls.Add(_Editor);
		_Form.Show();
		Application.DoEvents();
	}


	/// <summary>Closes the form and the provider and deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		_Editor.Dispose();
		_Form.Dispose();

		Task.Run(async () => await _Provider.DisposeAsync()).GetAwaiter().GetResult();
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table whose alias the word at the cursor may be.</summary>
	/// <param name="text">Text; the cursor is marked with |.</param>
	/// <returns>Returns the name of the table, NULL if the word cannot be an alias.</returns>
	private string? _AliasTable(string text)
	{
		int pos = text.IndexOf('|');
		_Editor.Text = text.Remove(pos, 1);

		return _Editor._GetCompletionAliasTable(pos);
	}


	/// <summary>Gets the completion for a text with the cursor marked by a pipe character.</summary>
	/// <param name="text">Text with a pipe character at the cursor.</param>
	/// <param name="space">Determines if the request is started by typing a space.</param>
	/// <returns>Returns the result, NULL if nothing fits.</returns>
	private AutoCompletionResult? _Complete(string text, bool space = false, char? trigger = null)
	{
		int pos = text.IndexOf('|');
		_Editor.Text = text.Remove(pos, 1);

		Task<AutoCompletionResult?> task = _Editor._GetCompletionAsync(pos, space, trigger);
		DateTime end = DateTime.Now.AddSeconds(10);
		while((!task.IsCompleted) && (DateTime.Now < end))
		{
			Application.DoEvents();
			Thread.Sleep(5);
		}

		Assert.That(task.IsCompleted, Is.True);
		return task.Result;
	}


	/// <summary>Gets the parameter help signatures at the cursor.</summary>
	/// <param name="text">Text; the cursor is marked with |.</param>
	/// <param name="argument">Index of the argument at the cursor, -1 if there is no call.</param>
	/// <returns>Returns the signatures as strings.</returns>
	private string[] _Signatures(string text, out int argument)
	{
		int pos = text.IndexOf('|');
		_Editor.Text = text.Remove(pos, 1);

		SignatureCall? call = _Editor._SignatureSource.Parse(_Editor.Text, pos);
		argument = (call?.ArgumentIndex ?? -1);
		if(call is null) { return []; }

		Task<IReadOnlyList<SignatureInfo>> task = _Editor._SignatureSource._GetSignaturesAsync(SqlCallAnalyzer.Analyze(_Editor.Document!, pos)!, CancellationToken.None);
		DateTime end = DateTime.Now.AddSeconds(10);
		while((!task.IsCompleted) && (DateTime.Now < end))
		{
			Application.DoEvents();
			Thread.Sleep(5);
		}

		Assert.That(task.IsCompleted, Is.True);
		return task.Result.Select(m => m.ToString()).ToArray();
	}


	/// <summary>Gets an item by its text.</summary>
	/// <param name="result">Result.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns the item.</returns>
	private static IAutoCompletionItem _Item(AutoCompletionResult? result, string text)
	{
		Assert.That(result, Is.Not.Null);
		Assert.That(result!.Items.Select(m => m.Text), Does.Contain(text));

		return result.Items.First(m => m.Text == text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests tables and views after FROM.</summary>
	[Test]
	public void Tables()
	{
		AutoCompletionResult? result = _Complete("SELECT * FROM |");

		Assert.That(_Item(result, "order item").InsertText, Is.EqualTo(SqliteLanguage.Instance.QuoteIdentifier("order item")));
		Assert.That(_Item(result, "customer").InsertText, Is.EqualTo("customer"));
		Assert.That(_Item(result, "v_customer").ImageKey, Is.Not.Null);
		Assert.That(result!.Items.Select(m => m.Text), Does.Not.Contain("id"));
		Assert.That(result.ReplaceStart, Is.EqualTo(14));
	}


	/// <summary>Tests that an opening parenthesis only opens the list for column lists.</summary>
	[Test]
	public void Parenthesis()
	{
		Assert.That(_Item(_Complete("INSERT INTO customer (|", false, '('), "name"), Is.Not.Null);
		Assert.That(_Item(_Complete("CREATE TABLE lovers (lover1 INTEGER REFERENCES customer (|", false, '('), "id"), Is.Not.Null);
		Assert.That(_Item(_Complete("CREATE TABLE lovers (lover1 INTEGER REFERENCES customer (|", false, '('), "INTEGER"), Is.Null);

		Assert.That(_Complete("SELECT count(|", false, '('), Is.Null);
		Assert.That(_Complete("CREATE TABLE t (|", false, '('), Is.Null);
		Assert.That(_Complete("SELECT * FROM customer WHERE id IN (|", false, '('), Is.Null);

		_Editor.AutoCompletionOnTyping = false;
		Assert.That(_Complete("INSERT INTO customer (|", false, '('), Is.Null);
		Assert.That(_Complete("INSERT INTO customer (|"), Is.Not.Null);
	}


	/// <summary>Tests that REFERENCES offers the tables of the catalog.</summary>
	[Test]
	public void References()
	{
		Assert.That(_Item(_Complete("CREATE TABLE lovers (lover1 INTEGER REFERENCES |", true), "customer"), Is.Not.Null);
		Assert.That(_Item(_Complete("CREATE TABLE lovers (lover1 INTEGER REFERENCES cus|"), "customer"), Is.Not.Null);
	}


	/// <summary>Tests that a space only opens the list where a name is expected.</summary>
	[Test]
	public void Space()
	{
		Assert.That(_Item(_Complete("SELECT * FROM |", true), "customer").InsertText, Is.EqualTo("customer"));
		Assert.That(_Item(_Complete("SELECT * FROM customer c JOIN \"order item\" o ON |", true), "o.customer_id = c.id"), Is.Not.Null);
		Assert.That(_Item(_Complete("UPDATE customer SET |", true), "name"), Is.Not.Null);
		Assert.That(_Item(_Complete("CREATE TABLE t (id |", true), "INTEGER"), Is.Not.Null);

		Assert.That(_Complete("SELECT |", true), Is.Null);
		Assert.That(_Complete("SELECT * FROM customer |", true), Is.Null);
		Assert.That(_Complete("SELECT * FROM customer WHERE name |", true), Is.Null);
		Assert.That(_Complete("SELECT * FROM \"order |", true), Is.Null);

		Assert.That(_Item(_Complete("SELECT * FROM customer WHERE |", true), "name"), Is.Not.Null);
		Assert.That(_Item(_Complete("SELECT * FROM customer WHERE id = 1 AND |", true), "name"), Is.Not.Null);
		Assert.That(_Item(_Complete("SELECT * FROM customer where id = 1 or |", true), "name"), Is.Not.Null);
		Assert.That(_Item(_Complete("SELECT name, COUNT(*) FROM customer GROUP BY name HAVING |", true), "name"), Is.Not.Null);
		Assert.That(_Complete("SELECT * FROM customer WHERE id = |", true), Is.Null);

		_Editor.AutoCompletionOnTyping = false;
		Assert.That(_Complete("SELECT * FROM |", true), Is.Null);
		Assert.That(_Complete("SELECT * FROM |"), Is.Not.Null);
	}


	/// <summary>Tests which typed characters accept which items.</summary>
	[Test]
	public void CommitCharacters()
	{
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.NAME, "customer", "cu", '.', null), Is.True);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.COLUMN, "name", "na", '.', null), Is.False);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.FUNCTION, "COUNT", "co", '.', null), Is.False);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.COLUMN, "created", "crea", ',', null), Is.True);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.COLUMN, "created", "cre", ')', null), Is.True);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.KEYWORD, "VALUES", "val", '(', null), Is.True);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.KEYWORD, "CROSS JOIN", "c", ' ', "customers"), Is.False);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.KEYWORD, "CROSS JOIN", "cross", ' ', "customers"), Is.True);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.KEYWORD, "ORDER BY", "o", ' ', "orders"), Is.False);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.KEYWORD, "WHERE", "wh", ' ', "customers"), Is.True);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.KEYWORD, "WHERE", "w", ' ', "customers"), Is.True);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.KEYWORD, "CROSS JOIN", "cu", ' ', "customers"), Is.False);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.KEYWORD, "ORDER BY", "o", ' ', "orders"), Is.False);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.KEYWORD, "ORDER BY", "order", ' ', "orders"), Is.True);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.KEYWORD, "ORDER BY", "oi", ' ', "order_items"), Is.False);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.COLUMN, "orders", "o", ' ', "orders"), Is.True);
		Assert.That(SqlEditor._IsSpace('\u00A0'), Is.True);
		Assert.That(SqlEditor._IsSpace('\u202F'), Is.True);
		Assert.That(SqlEditor._IsSpace(' '), Is.False);
		Assert.That(SqlEditor._IsSpace('a'), Is.False);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.KEYWORD, "WHERE", "wh", ' ', null), Is.True);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.NAME, "table", "ta", ';', null), Is.True);
		Assert.That(SqlEditor._CanCommit(_SqlCompletionItemKind.KEYWORD, "CROSS JOIN", "c", ';', "customers"), Is.False);

		Assert.That(SqlEditor._CanAcceptUntyped(' ', true), Is.True, "Space in a list opened with Ctrl+Space.");
		Assert.That(SqlEditor._CanAcceptUntyped(' ', false), Is.False, "Space in a list that has opened by itself.");
		Assert.That(SqlEditor._CanAcceptUntyped(',', true), Is.False);
		Assert.That(SqlEditor._CanAcceptUntyped('(', true), Is.False);

		Assert.That(SqlEditor._GetCommitInsert("COUNT()", 6, _SqlCompletionItemKind.FUNCTION, '('), Is.EqualTo(("COUNT", (int?) null)));
		Assert.That(SqlEditor._GetCommitInsert("COUNT()", 6, _SqlCompletionItemKind.FUNCTION, ' '), Is.EqualTo(("COUNT", (int?) null)));
		Assert.That(SqlEditor._GetCommitInsert("COUNT()", 6, _SqlCompletionItemKind.FUNCTION, ','), Is.EqualTo(("COUNT()", (int?) null)));
		Assert.That(SqlEditor._GetCommitInsert("customer", null, _SqlCompletionItemKind.NAME, '('), Is.EqualTo(("customer", (int?) null)));
	}


	/// <summary>Tests the kinds of the items and the alias position.</summary>
	[Test]
	public void Kinds()
	{
		AutoCompletionResult? result = _Complete("SELECT | FROM customer c");

		Assert.That(_Item(result, "id").Tag, Is.EqualTo(_SqlCompletionItemKind.COLUMN));
		Assert.That(_Item(result, "c").Tag, Is.EqualTo(_SqlCompletionItemKind.NAME));
		Assert.That(_Item(result, "COUNT").Tag, Is.EqualTo(_SqlCompletionItemKind.FUNCTION));
		Assert.That(_Item(result, "CASE").Tag, Is.EqualTo(_SqlCompletionItemKind.KEYWORD));
		Assert.That(_AliasTable("SELECT | FROM customer c"), Is.Null);
		Assert.That(_Editor._CompletionStart, Is.EqualTo(7));

		Assert.That(_Item(_Complete("SELECT * FROM |"), "customer").Tag, Is.EqualTo(_SqlCompletionItemKind.NAME));

		Assert.That(_AliasTable("SELECT * FROM customer c|"), Is.EqualTo("customer"));
		Assert.That(_AliasTable("SELECT * FROM \"order item\" o|"), Is.EqualTo("order item"));

		Assert.That(_AliasTable("SELECT * FROM customer c wh|"), Is.Null);

		Assert.That(_AliasTable("SELECT * f|"), Is.Null);

		Assert.That(_AliasTable("SELECT count(*) n|"), Is.Null);

		_Complete("SELECT * FROM \"ord|");
		Assert.That(_Editor._CompletionStart, Is.EqualTo(-1));
	}


	/// <summary>Tests that tables related by foreign keys are ranked first after JOIN.</summary>
	[Test]
	public void Tables_Related()
	{
		AutoCompletionResult? result = _Complete("SELECT * FROM \"order item\" o JOIN |");

		Assert.That(_Item(result, "customer").SortText, Does.StartWith("1"));
		Assert.That(_Item(result, "product").SortText, Does.StartWith("3"));
	}


	/// <summary>Tests columns, aliases, functions and keywords in the select list.</summary>
	[Test]
	public void SelectList()
	{
		AutoCompletionResult? result = _Complete("SELECT | FROM customer c");

		IAutoCompletionItem id = _Item(result, "id");
		Assert.That(id.InsertText, Is.EqualTo("id"));
		Assert.That(id.Detail, Does.Contain("INTEGER"));
		Assert.That(id.SortText, Does.StartWith("1"));

		Assert.That(_Item(result, "c").Detail, Is.EqualTo("customer"));

		IAutoCompletionItem count = result!.Items.First(m => string.Equals(m.Text, "count", StringComparison.OrdinalIgnoreCase));
		Assert.That(count.InsertText, Is.EqualTo("COUNT()"));
		Assert.That(count.CaretPosition, Is.EqualTo(6));

		Assert.That(_Item(result, "CASE").SortText, Does.StartWith("7"));
	}


	/// <summary>Tests that ambiguous columns are qualified.</summary>
	[Test]
	public void SelectList_Ambiguous()
	{
		AutoCompletionResult? result = _Complete("SELECT | FROM customer a JOIN product b ON 1");

		IAutoCompletionItem[] ids = result!.Items.Where(m => m.Text == "id").ToArray();
		Assert.That(ids.Select(m => m.InsertText), Is.EquivalentTo(new[] { "a.id", "b.id" }));
		Assert.That(_Item(result, "name").InsertText, Is.EqualTo("name"));
	}


	/// <summary>Tests columns after a qualifier.</summary>
	[Test]
	public void Qualified()
	{
		AutoCompletionResult? result = _Complete("SELECT o.| FROM \"order item\" o");

		Assert.That(result!.Items.Select(m => m.Text), Is.EqualTo(new[] { "order_id", "line", "customer_id" }));
		Assert.That(_Item(result, "customer_id").Description, Does.Contain("customer.id"));
		Assert.That(result.ReplaceStart, Is.EqualTo(9));
	}


	/// <summary>Tests join conditions from foreign keys.</summary>
	[Test]
	public void Joins()
	{
		AutoCompletionResult? result = _Complete("SELECT * FROM customer c JOIN \"order item\" o ON |");

		IAutoCompletionItem join = _Item(result, "o.customer_id = c.id");
		Assert.That(join.SortText, Does.StartWith("0"));
		Assert.That(join.Detail, Is.EqualTo("c"));

		result = _Complete("SELECT * FROM \"order item\" o JOIN customer c ON |");
		Assert.That(_Item(result, "c.id = o.customer_id").SortText, Does.StartWith("0"));
	}


	/// <summary>Tests that two foreign keys to the same table are two join conditions.</summary>
	[Test]
	public void Joins_Separate()
	{
		AutoCompletionResult? result = _Complete("SELECT * FROM note n JOIN customer c ON |");

		Assert.That(_Item(result, "c.id = n.created_by").SortText, Does.StartWith("0"));
		Assert.That(_Item(result, "c.id = n.changed_by").SortText, Does.StartWith("0"));
		Assert.That(result!.Items.Select(m => m.Text), Has.None.Contains(" AND "));
	}


	/// <summary>Tests the joins with their conditions right after JOIN.</summary>
	[Test]
	public void JoinTargets()
	{
		AutoCompletionResult? result = _Complete("SELECT * FROM \"order item\" o JOIN |", true);
		IAutoCompletionItem join = _Item(result, "customer c ON c.id = o.customer_id");
		Assert.That(join.InsertText, Is.EqualTo("customer c ON c.id = o.customer_id"));
		Assert.That(join.FilterText, Is.EqualTo("customer"));
		Assert.That(string.CompareOrdinal(_Item(result, "customer").SortText, join.SortText), Is.LessThan(0), "The name comes first, so a space accepts only the name.");

		for(int i = 0; (i < 50) && (!(_Complete("SELECT * FROM customer x JOIN |")?.Items.Any(m => m.Text.StartsWith("note ")) ?? false)); i++) { Thread.Sleep(20); }
		result = _Complete("SELECT * FROM customer x JOIN |");
		Assert.That(_Item(result, "note n ON n.created_by = x.id"), Is.Not.Null);
		Assert.That(_Item(result, "note n ON n.changed_by = x.id"), Is.Not.Null);
		Assert.That(_Item(result, "order item oi ON oi.customer_id = x.id").InsertText, Is.EqualTo("\"order item\" oi ON oi.customer_id = x.id"));

		Assert.That(_Complete("SELECT * FROM customer c JOIN note n ON n.id = c.id JOIN |")!.Items.Select(m => m.Text), Does.Contain("note n2 ON n2.created_by = c.id"));
		Assert.That(_Complete("SELECT * FROM customer c CROSS JOIN |")!.Items.Select(m => m.Text), Has.None.Contains(" ON "));
	}


	/// <summary>Tests that columns already in an INSERT column list are left out.</summary>
	[Test]
	public void InsertColumns()
	{
		AutoCompletionResult? result = _Complete("INSERT INTO customer (id, |)");

		Assert.That(result!.Items.Select(m => m.Text), Is.EqualTo(new[] { "name" }));
	}


	/// <summary>Tests the keyword case.</summary>
	[Test]
	public void KeywordCase()
	{
		Assert.That(_Item(_Complete("sel|"), "SELECT").InsertText, Is.EqualTo("SELECT"));

		_Editor.KeywordCase = SqlKeywordCase.LOWER;
		Assert.That(_Item(_Complete("SEL|"), "select").InsertText, Is.EqualTo("select"));

		_Editor.KeywordCase = SqlKeywordCase.AS_TYPED;
		Assert.That(_Item(_Complete("sel|"), "select").InsertText, Is.EqualTo("select"));
		Assert.That(_Item(_Complete("Sel|"), "SELECT").InsertText, Is.EqualTo("SELECT"));
	}


	/// <summary>Tests that a function before an opening parenthesis is inserted without parentheses.</summary>
	[Test]
	public void FunctionBeforeParenthesis()
	{
		AutoCompletionResult? result = _Complete("SELECT coun|(id) FROM customer");

		IAutoCompletionItem count = _Item(result, "COUNT");
		Assert.That(count.InsertText, Is.EqualTo("COUNT"));
		Assert.That(count.CaretPosition, Is.Null);
	}


	/// <summary>Tests quoted identifiers.</summary>
	[Test]
	public void Quoted()
	{
		AutoCompletionResult? result = _Complete("SELECT * FROM \"ord|");

		IAutoCompletionItem item = _Item(result, "order item");
		Assert.That(item.FilterText, Is.EqualTo("\"order item"));
		Assert.That(result!.ReplaceStart, Is.EqualTo(14));
		Assert.That(result.Items.Select(m => m.Text), Does.Not.Contain("SELECT"));
	}


	/// <summary>Tests that nothing is offered in strings, comments and without a catalog cache in a FROM clause.</summary>
	[Test]
	public void Nothing()
	{
		Assert.That(_Complete("SELECT 'cu|'"), Is.Null);
		Assert.That(_Complete("-- cu|"), Is.Null);

		_Editor.CatalogCache = null;
		Assert.That(_Complete("SELECT * FROM |"), Is.Null);
	}


	/// <summary>Tests the parameter help of functions, CAST and INSERT … VALUES.</summary>
	[Test]
	public void ParameterHelp()
	{
		Assert.That(_Signatures("SELECT substr(name, |", out int argument), Is.EqualTo(new[] { "substr(string, start) → TEXT", "substr(string, start, length) → TEXT" }));
		Assert.That(argument, Is.EqualTo(1));
		Assert.That(_Signatures("SELECT CAST(name AS |", out argument), Is.EqualTo(new[] { "CAST(expression AS type)" }));
		Assert.That(argument, Is.EqualTo(1));

		Assert.That(_Signatures("INSERT INTO customer VALUES (1, |", out argument), Is.EqualTo(new[] { "customer(id INTEGER, name TEXT)" }));
		Assert.That(argument, Is.EqualTo(1));
		Assert.That(_Signatures("INSERT INTO \"order item\" (line, x) VALUES (1, 2), (|", out argument), Is.EqualTo(new[] { "order item(line INTEGER, x)" }));
		Assert.That(argument, Is.EqualTo(0));

		Assert.That(_Signatures("INSERT INTO nothing VALUES (|", out _), Is.Empty);
		Assert.That(_Signatures("SELECT unknown(|", out _), Is.Empty);
		Assert.That(_Signatures("SELECT (a + |", out argument), Is.Empty);
		Assert.That(argument, Is.EqualTo(-1));

		Assert.That(_Item(_Complete("SELECT subs|"), "SUBSTR").Description, Does.Contain("substr(string, start, length) -> TEXT"));

		Assert.That(_Editor._SignatureHelpProvider.HighlightStyle, Is.EqualTo(ListHighlightStyle.COLOR));
		Assert.That(_Editor._SignatureHelpProvider.GetSignatureHelpEnabled(_Editor), Is.True);
		_Editor.ParameterHelp = false;
		Assert.That(_Editor._SignatureHelpProvider.GetSignatureHelpEnabled(_Editor), Is.False);
	}


	/// <summary>Tests the completion prefix of editors for a part of a statement, such as the condition of an index or trigger.</summary>
	[Test]
	public void CompletionPrefix()
	{
		try
		{
			_Editor.CompletionPrefix = "SELECT * FROM customer WHERE ";
			AutoCompletionResult? result = _Complete("na|");
			Assert.That(_Item(result, "name").Tag, Is.EqualTo(_SqlCompletionItemKind.COLUMN));
			Assert.That(result!.ReplaceStart, Is.EqualTo(0));
			Assert.That(_Editor._CompletionStart, Is.EqualTo(0));

			_Editor.CompletionPrefix = "SELECT * FROM customer AS NEW, customer AS OLD WHERE ";
			result = _Complete("id > 0 AND NEW.|");
			Assert.That(_Item(result, "name").Tag, Is.EqualTo(_SqlCompletionItemKind.COLUMN));
			Assert.That(result!.ReplaceStart, Is.EqualTo(15));
		}
		finally { _Editor.CompletionPrefix = null; }
	}
}
