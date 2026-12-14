namespace Robbiblubber.Data.Databases.UnitTests;

using System.Globalization;

using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests editing results: column metadata, edit targets, changes and applying them, on SQLite.</summary>
[TestFixture]
public class SqlEditTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Script that creates the test schema.</summary>
	private const string _SCHEMA = """
		CREATE TABLE customer (id INTEGER PRIMARY KEY, name TEXT NOT NULL, email TEXT, created TEXT DEFAULT 'now', score REAL);
		CREATE TABLE log (code TEXT NOT NULL, msg TEXT);
		CREATE UNIQUE INDEX ix_log_code ON log (code);
		CREATE TABLE plain (a TEXT);
		CREATE TABLE pair (a TEXT NOT NULL, b TEXT NOT NULL, v TEXT, PRIMARY KEY (a, b)) WITHOUT ROWID;
		CREATE VIEW v_customer AS SELECT id, name FROM customer;
		INSERT INTO customer (name, email) VALUES ('Alice', 'alice@example.org'), ('Bob', 'bob@example.org'), ('Carol', NULL);
		INSERT INTO log (code, msg) VALUES ('1', 'one'), ('2', 'two');
		INSERT INTO plain (a) VALUES ('x'), ('y');
		INSERT INTO pair (a, b, v) VALUES ('a', 'b', 'c');
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Provider.</summary>
	private SqliteProvider _Provider = null!;

	/// <summary>Interpreter.</summary>
	private ISqlInterpreter _Interpreter = null!;

	/// <summary>Catalog cache.</summary>
	private SqlCatalogCache _Catalog = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the SQLite provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqliteProviderDescriptor());
	}


	/// <summary>Creates the test databases.</summary>
	/// <returns>Returns a task.</returns>
	[SetUp]
	public async Task SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		SqliteProvider archive = new() { File = Path.Combine(_Dir, "archive.db"), CreateIfMissing = true };
		await archive.OpenAsync();
		await _ExecuteAsync(archive.Descriptor.CreateInterpreter(archive), "CREATE TABLE customer (no INTEGER PRIMARY KEY, label TEXT); INSERT INTO customer VALUES (7, 'seven')");
		await archive.DisposeAsync();

		_Provider = new() { File = Path.Combine(_Dir, "main.db"), CreateIfMissing = true, Attachments = ["archive=" + Path.Combine(_Dir, "archive.db")] };
		await _Provider.OpenAsync();
		_Interpreter = _Provider.Descriptor.CreateInterpreter(_Provider);
		await _ExecuteAsync(_Interpreter, _SCHEMA);
		_Catalog = new(_Provider.Catalog);
	}


	/// <summary>Closes the provider and deletes the temporary directory.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		await _Provider.DisposeAsync();
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and fails on errors.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _ExecuteAsync(ISqlInterpreter interpreter, string script)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(interpreter.ExecuteAsync(script));

		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}


	/// <summary>Executes a query and returns its table.</summary>
	/// <param name="query">Query.</param>
	/// <returns>Returns the table.</returns>
	private async Task<SqlTable> _QueryAsync(string query)
	{
		return (await _ExecuteAsync(_Interpreter, query)).Results.OfType<SqlTable>().Single();
	}


	/// <summary>Executes a query and returns the edit target of its table.</summary>
	/// <param name="query">Query.</param>
	/// <returns>Returns the target.</returns>
	private async Task<SqlEditTarget> _TargetAsync(string query)
	{
		return await _Interpreter.GetEditTargetAsync(await _QueryAsync(query), _Catalog);
	}


	/// <summary>Applies changes.</summary>
	/// <param name="changes">Changes.</param>
	/// <returns>Returns the run with the results.</returns>
	private async Task<SqlRun> _ApplyAsync(SqlTableChanges changes)
	{
		SqlRun rval = new(changes.GetScript(_Interpreter.Language));
		await rval.CollectAsync(_Interpreter.ApplyChangesAsync(changes));
		return rval;
	}


	/// <summary>Gets a single value.</summary>
	/// <param name="query">Query.</param>
	/// <returns>Returns the value.</returns>
	private async Task<object?> _ScalarAsync(string query)
	{
		return (await _QueryAsync(query)).Rows[0][0];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the column metadata of SQLite: base tables, keys, expressions and attached databases.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Metadata()
	{
		SqlTable t = await _QueryAsync("SELECT id, name AS n, upper(name) AS u FROM customer");
		Assert.That(t.Columns[0].BaseTable, Is.EqualTo("customer"));
		Assert.That(t.Columns[0].BaseSchemaName, Is.EqualTo("main"));
		Assert.That(t.Columns[0].BaseTableName, Is.EqualTo("customer"));
		Assert.That(t.Columns[0].IsKey, Is.True);
		Assert.That(t.Columns[1].BaseColumn, Is.EqualTo("name"));
		Assert.That(t.Columns[1].AllowDbNull, Is.False);
		Assert.That(t.Columns[1].IsKey, Is.False);
		Assert.That(t.Columns[2].IsExpression, Is.True);
		Assert.That(t.Columns[2].BaseTable, Is.Null);

		t = await _QueryAsync("SELECT * FROM archive.customer");
		Assert.That(t.Rows, Has.Count.EqualTo(1));
		Assert.That(t.Columns[0].BaseSchemaName, Is.EqualTo("archive"));
		Assert.That(t.Columns[0].BaseTable, Is.EqualTo("archive.customer"));
		Assert.That(t.Columns[0].IsKey, Is.True);
		Assert.That(t.Columns[1].BaseColumn, Is.EqualTo("label"));
	}


	/// <summary>Tests rows written outside of the changes: a refreshed row takes over all values and loses its changes, an added
	///          row is unchanged and comes before the new rows; a refreshed row without values is removed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Changes_RefreshAndAddExisting()
	{
		SqlTableChanges c = new(await _TargetAsync("SELECT id, name, email FROM customer ORDER BY id"));
		int events = 0;
		c.Changed += (s, e) => events++;

		c.SetValue(c.Rows[0], 1, "Alicia");
		SqlEditRow pending = c.AddRow();
		Assert.That(c.RefreshRow(c.Rows[0], [1L, "Ali", "ali@example.org"]), Is.True);
		Assert.That((c.Rows[0][1], c.Rows[0].State, c.Rows[0].HasChanges), Is.EqualTo(("Ali", SqlEditRowState.UNCHANGED, false)));
		Assert.That(c.Rows[0].Original![2], Is.EqualTo("ali@example.org"));
		Assert.That(c.Target.Table.Rows[0][1], Is.EqualTo("Ali"), "The row of the result has the new values.");
		Assert.That(c.RefreshRow(pending, [null, null, null]), Is.False, "New rows are not refreshed.");
		Assert.That(() => c.RefreshRow(c.Rows[0], [1L]), Throws.ArgumentException);

		SqlEditRow added = c.AddExistingRow([9L, "Zoe", null]);
		Assert.That((c.Rows.Count, c.Target.Table.Rows.Count, added.State), Is.EqualTo((5, 4, SqlEditRowState.UNCHANGED)));
		Assert.That(c.Rows.ToList().IndexOf(added), Is.EqualTo(3), "Before the new rows that have not been applied.");
		Assert.That(c.Target.Table.Rows[3][1], Is.EqualTo("Zoe"));

		Assert.That(c.RefreshRow(c.Rows[1], null), Is.True);
		Assert.That((c.Rows.Count, c.Target.Table.Rows.Count), Is.EqualTo((4, 3)));
		Assert.That(c.Target.Table.Rows.Select(m => m[1]), Is.EqualTo(new object?[] { "Ali", "Carol", "Zoe" }));
		Assert.That(events, Is.EqualTo(5));
	}


	/// <summary>Tests the edit target of a simple table.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Target_Table()
	{
		SqlEditTarget t = await _TargetAsync("SELECT * FROM customer");

		Assert.That(t.IsEditable, Is.True);
		Assert.That(t.CanInsert && t.CanDelete, Is.True);
		Assert.That(t.Tables, Has.Count.EqualTo(1));
		Assert.That(t.Tables[0].Name, Is.EqualTo("customer"));
		Assert.That(t.Tables[0].KeyColumns, Is.EqualTo(new[] { "id" }));
		Assert.That(t.Columns.All(m => m.IsEditable), Is.True);
		Assert.That(t.Columns[0].IsKey, Is.True);
		Assert.That(t.RestrictionText, Is.Null);
	}


	/// <summary>Tests results that cannot be edited: expressions, views, missing keys.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Target_Restrictions()
	{
		SqlEditTarget t = await _TargetAsync("SELECT 1 AS one, 'x' AS two");
		Assert.That(t.IsEditable, Is.False);
		Assert.That(t.Restriction, Is.EqualTo(SqlEditRestriction.EXPRESSION));

		t = await _TargetAsync("SELECT * FROM v_customer");
		Assert.That(t.Restriction, Is.EqualTo(SqlEditRestriction.VIEW));
		Assert.That(t.RestrictionText, Is.Not.Empty);

		t = await _TargetAsync("SELECT name, upper(name) AS u FROM customer");
		Assert.That(t.Restriction, Is.EqualTo(SqlEditRestriction.NO_KEY));
		Assert.That(t.Columns[1].Restriction, Is.EqualTo(SqlEditRestriction.EXPRESSION));

		t = await _TargetAsync("SELECT * FROM plain");
		Assert.That(t.Restriction, Is.EqualTo(SqlEditRestriction.NO_KEY));
		Assert.That(t.CanInsert, Is.False);

		t = await _TargetAsync("SELECT c.id, c.name FROM customer c WHERE c.id IN (SELECT id FROM v_customer)");
		Assert.That(t.Restriction, Is.EqualTo(SqlEditRestriction.VIEW));
	}


	/// <summary>Tests keys from the rowid, a unique index and a composite primary key, and duplicates.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Target_Keys()
	{
		SqlEditTarget t = await _TargetAsync("SELECT rowid, * FROM plain");
		Assert.That(t.IsEditable && t.CanInsert, Is.True);
		Assert.That(t.Columns[0].Restriction, Is.EqualTo(SqlEditRestriction.SYSTEM_COLUMN));
		Assert.That(t.Columns[0].IsKey, Is.True);
		Assert.That(t.Columns[1].IsEditable, Is.True);

		t = await _TargetAsync("SELECT * FROM log");
		Assert.That(t.Tables[0].KeyColumns, Is.EqualTo(new[] { "code" }));
		Assert.That(t.IsEditable, Is.True);

		t = await _TargetAsync("SELECT v, b, a FROM pair");
		Assert.That(t.Tables[0].KeyOrdinals, Is.EqualTo(new[] { 2, 1 }));

		t = await _TargetAsync("SELECT id, name, name AS again FROM customer");
		Assert.That(t.Columns[1].IsEditable, Is.True);
		Assert.That(t.Columns[2].Restriction, Is.EqualTo(SqlEditRestriction.DUPLICATE));
	}


	/// <summary>Tests the target of a join and of an attached table.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Target_JoinAndAttached()
	{
		SqlEditTarget t = await _TargetAsync("SELECT c.id, c.name, l.code, l.msg FROM customer c JOIN log l ON l.code = c.id");
		Assert.That(t.Tables, Has.Count.EqualTo(2));
		Assert.That(t.Columns.All(m => m.IsEditable), Is.True);
		Assert.That(t.CanInsert || t.CanDelete, Is.False);

		t = await _TargetAsync("SELECT * FROM archive.customer");
		Assert.That(t.IsEditable && t.CanInsert, Is.True);
		Assert.That(t.Tables[0].Name, Is.EqualTo("archive.customer"));
		Assert.That(t.Tables[0].KeyColumns, Is.EqualTo(new[] { "no" }));
	}


	/// <summary>Tests collecting changes and the generated statements.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Changes_Statements()
	{
		SqlTableChanges c = new(await _TargetAsync("SELECT id, name, email FROM customer ORDER BY id"));
		int events = 0;
		c.Changed += (s, e) => events++;

		Assert.That(c.SetValue(c.Rows[0], 1, "Alice"), Is.False);
		Assert.That(c.HasChanges, Is.False);

		Assert.That(c.SetValue(c.Rows[0], 1, "Alicia"), Is.True);
		Assert.That(c.Rows[0].State, Is.EqualTo(SqlEditRowState.MODIFIED));
		Assert.That(c.Rows[0].IsChanged(1) && (!c.Rows[0].IsChanged(2)), Is.True);
		Assert.That(c.SetValue(c.Rows[0], 1, "Alice"), Is.True);
		Assert.That(c.Rows[0].State, Is.EqualTo(SqlEditRowState.UNCHANGED));

		c.SetValue(c.Rows[0], 2, null);
		c.DeleteRow(c.Rows[1]);
		SqlEditRow added = c.AddRow();
		c.SetValue(added, 1, "Dave");
		Assert.That(c.ChangeCount, Is.EqualTo(3));
		Assert.That(events, Is.EqualTo(6));
		Assert.That(() => c.SetValue(c.Rows[1], 1, "x"), Throws.InvalidOperationException);

		IReadOnlyList<SqlEditStatement> st = c.GetStatements(_Interpreter.Language);
		Assert.That(st.Select(m => m.Kind), Is.EqualTo(new[] { SqlEditRowState.DELETED, SqlEditRowState.MODIFIED, SqlEditRowState.INSERTED }));
		Assert.That(st[0].Text, Is.EqualTo("DELETE FROM customer WHERE id = :p0 AND name = :p1 AND email = :p2"));
		Assert.That(st[1].Text, Is.EqualTo("UPDATE customer SET email = :p0 WHERE id = :p1 AND email = :p2 RETURNING id, name, email"));
		Assert.That(st[0].ChecksOriginalValues && st[1].ChecksOriginalValues && (!st[2].ChecksOriginalValues), Is.True);
		Assert.That(st[1].Script, Is.EqualTo("UPDATE customer SET email = NULL WHERE id = 1 AND email = 'alice@example.org' RETURNING id, name, email"));
		Assert.That(st[2].Script, Is.EqualTo("INSERT INTO customer (name) VALUES ('Dave') RETURNING id, name, email"));

		c.CheckOriginalValues = false;
		st = c.GetStatements(_Interpreter.Language);
		Assert.That(st[0].Text, Is.EqualTo("DELETE FROM customer WHERE id = :p0"));
		Assert.That(st[1].Script, Is.EqualTo("UPDATE customer SET email = NULL WHERE id = 1 RETURNING id, name, email"));
		Assert.That(st.Any(m => m.ChecksOriginalValues), Is.False);

		c.Discard();
		Assert.That(c.HasChanges, Is.False);
		Assert.That(c.Rows, Has.Count.EqualTo(3));
	}


	/// <summary>Tests applying changes in auto-commit mode: one transaction, committed, rows read back.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Apply_AutoCommit()
	{
		SqlTable table = await _QueryAsync("SELECT * FROM customer ORDER BY id");
		SqlTableChanges c = new(await _Interpreter.GetEditTargetAsync(table, _Catalog));
		int tableEvents = 0;
		table.Changed += (s, e) => tableEvents++;

		c.SetValue(c.Rows[0], 1, "Alicia");
		c.DeleteRow(c.Rows[1]);
		SqlEditRow added = c.AddRow();
		c.SetValue(added, 1, "Dave");

		SqlRun run = await _ApplyAsync(c);
		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		Assert.That(run.Results.OfType<SqlRowsAffected>().Select(m => m.Count), Is.EqualTo(new[] { 1, 1, 1 }));
		Assert.That(run.Results.OfType<SqlStatementStarted>().First().BindValues, Has.Count.EqualTo(4));

		Assert.That(_Provider.Transaction, Is.Null);
		Assert.That(c.HasChanges, Is.False);
		Assert.That(tableEvents, Is.EqualTo(1));
		Assert.That(table.Rows, Has.Count.EqualTo(3));
		Assert.That(table.Rows[0][1], Is.EqualTo("Alicia"));
		Assert.That(table.Rows[2][1], Is.EqualTo("Dave"));
		Assert.That(table.Rows[2][0], Is.EqualTo(4L));
		Assert.That(table.Rows[2][3], Is.EqualTo("now"));
		Assert.That(c.Rows, Has.Count.EqualTo(3));
		Assert.That(c.Rows[2][1], Is.EqualTo("Dave"));

		Assert.That(await _ScalarAsync("SELECT group_concat(name, ',') FROM (SELECT name FROM customer ORDER BY id)"), Is.EqualTo("Alicia,Carol,Dave"));
		Assert.That(_Interpreter.TransactionLog.Entries, Is.Empty);
	}


	/// <summary>Tests applying changes in manual mode: the transaction stays open and the changes are logged.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Apply_Manual()
	{
		_Interpreter.TransactionMode = SqlTransactionMode.MANUAL;
		SqlTableChanges c = new(await _TargetAsync("SELECT rowid, a FROM plain ORDER BY rowid"));

		c.SetValue(c.Rows[0], 1, "z");
		SqlRun run = await _ApplyAsync(c);
		Assert.That(run.Results.OfType<SqlError>(), Is.Empty);
		Assert.That(_Provider.Transaction, Is.Not.Null);
		Assert.That(_Interpreter.TransactionLog.OpenCount, Is.EqualTo(1));
		Assert.That(c.Target.Table.Rows[0][1], Is.EqualTo("z"));

		await _ExecuteAsync(_Interpreter, "ROLLBACK");
		Assert.That(await _ScalarAsync("SELECT a FROM plain WHERE rowid = 1"), Is.EqualTo("x"));
	}


	/// <summary>Tests a failing apply in an open transaction: rolled back to the savepoint, earlier work kept, changes
	///          pending.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Apply_ErrorInTransaction()
	{
		_Interpreter.TransactionMode = SqlTransactionMode.MANUAL;
		await _ExecuteAsync(_Interpreter, "INSERT INTO plain (a) VALUES ('kept')");

		SqlTableChanges c = new(await _TargetAsync("SELECT id, name FROM customer ORDER BY id"));
		c.SetValue(c.Rows[0], 1, "Alicia");
		c.SetValue(c.Rows[1], 1, null);

		SqlRun run = await _ApplyAsync(c);
		Assert.That(run.Results.OfType<SqlError>().Count(), Is.EqualTo(1));
		Assert.That(c.Rows[1].Error, Is.Not.Null);
		Assert.That(c.Rows[0].Error, Is.Null);
		Assert.That(c.ChangeCount, Is.EqualTo(2));
		Assert.That(_Provider.Transaction, Is.Not.Null);

		Assert.That(await _ScalarAsync("SELECT name FROM customer WHERE id = 1"), Is.EqualTo("Alice"));
		Assert.That(await _ScalarAsync("SELECT COUNT(*) FROM plain WHERE a = 'kept'"), Is.EqualTo(1L));
		Assert.That(_Interpreter.TransactionLog.OpenCount, Is.EqualTo(1));

		c.SetValue(c.Rows[1], 1, "Robert");
		Assert.That(c.Rows[1].Error, Is.Null);
		run = await _ApplyAsync(c);
		Assert.That(run.Results.OfType<SqlError>(), Is.Empty);
		Assert.That(_Interpreter.TransactionLog.OpenCount, Is.EqualTo(3));
	}


	/// <summary>Tests that a statement must affect exactly one row and that a failure in auto-commit mode rolls back
	///          everything (without the optimistic check).</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Apply_RowCount()
	{
		SqlTableChanges c = new(await _TargetAsync("SELECT id, name FROM customer ORDER BY id")) { CheckOriginalValues = false };
		c.SetValue(c.Rows[0], 1, "Alicia");
		c.SetValue(c.Rows[2], 1, "Caroline");
		await _ExecuteAsync(_Interpreter, "DELETE FROM customer WHERE id = 3");

		SqlRun run = await _ApplyAsync(c);
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("0"));
		Assert.That(c.Rows[2].Error, Is.Not.Null);
		Assert.That(_Provider.Transaction, Is.Null);
		Assert.That(await _ScalarAsync("SELECT name FROM customer WHERE id = 1"), Is.EqualTo("Alice"));
		Assert.That(c.HasChanges, Is.True);
	}


	/// <summary>Tests the optimistic check: an update or a delete of a row that has been changed or deleted since it has been
	///          read fails with a conflict, NULL originals are compared with <c>IS NULL</c>, and floating-point columns are not
	///          compared.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Apply_Conflict()
	{
		await _ExecuteAsync(_Interpreter, "UPDATE customer SET score = 0.1 WHERE id = 3");
		SqlTableChanges c = new(await _TargetAsync("SELECT id, name, email, score FROM customer ORDER BY id"));
		c.SetValue(c.Rows[0], 1, "Alicia");
		await _ExecuteAsync(_Interpreter, "UPDATE customer SET name = 'Alex' WHERE id = 1");

		SqlRun run = await _ApplyAsync(c);
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("changed or deleted"));
		Assert.That(c.Rows[0].Error, Is.Not.Null);
		Assert.That(c.Rows[0].IsConflict, Is.True);
		Assert.That(await _ScalarAsync("SELECT name FROM customer WHERE id = 1"), Is.EqualTo("Alex"));

		Assert.That(await _Interpreter.ResolveConflictsAsync(c, true), Is.EqualTo(1));
		Assert.That(c.Rows[0].IsConflict || (c.Rows[0].Error is not null), Is.False);
		Assert.That(c.Rows[0].Original![1], Is.EqualTo("Alex"));
		Assert.That(c.Rows[0][1], Is.EqualTo("Alicia"));
		Assert.That(c.Target.Table.Rows[0][1], Is.EqualTo("Alex"));
		Assert.That((await _ApplyAsync(c)).Results.OfType<SqlError>(), Is.Empty);
		Assert.That(await _ScalarAsync("SELECT name FROM customer WHERE id = 1"), Is.EqualTo("Alicia"));

		c = new(await _TargetAsync("SELECT id, name, email, score FROM customer ORDER BY id"));
		c.DeleteRow(c.Rows[1]);
		await _ExecuteAsync(_Interpreter, "UPDATE customer SET email = 'robert@example.org' WHERE id = 2");
		run = await _ApplyAsync(c);
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("changed or deleted"));
		Assert.That(await _ScalarAsync("SELECT COUNT(*) FROM customer WHERE id = 2"), Is.EqualTo(1L));
		Assert.That(await _Interpreter.ResolveConflictsAsync(c, false), Is.EqualTo(1));
		Assert.That(c.Rows[1].State, Is.EqualTo(SqlEditRowState.UNCHANGED));
		Assert.That(c.Rows[1][2], Is.EqualTo("robert@example.org"));
		Assert.That(c.HasChanges, Is.False);

		c.SetValue(c.Rows[1], 1, "Robert");
		await _ExecuteAsync(_Interpreter, "DELETE FROM customer WHERE id = 2");
		Assert.That((await _ApplyAsync(c)).Results.OfType<SqlError>().Count(), Is.EqualTo(1));
		Assert.That(await _Interpreter.ResolveConflictsAsync(c, true), Is.EqualTo(1));
		Assert.That(c.Rows, Has.Count.EqualTo(2));
		Assert.That(c.Target.Table.Rows, Has.Count.EqualTo(2));
		Assert.That(c.HasChanges, Is.False);

		c = new(await _TargetAsync("SELECT id, name, email, score FROM customer ORDER BY id"));
		c.SetValue(c.Rows[1], 2, "carol@example.org");
		c.SetValue(c.Rows[1], 3, 0.5);
		IReadOnlyList<SqlEditStatement> st = c.GetStatements(_Interpreter.Language);
		Assert.That(st[0].Script, Does.Contain("WHERE id = 3 AND email IS NULL RETURNING"));
		Assert.That(st[0].Script, Does.Not.Contain("score = 0.1"));
		Assert.That((await _ApplyAsync(c)).Results.OfType<SqlError>(), Is.Empty);
		Assert.That(await _ScalarAsync("SELECT email FROM customer WHERE id = 3"), Is.EqualTo("carol@example.org"));
	}


	/// <summary>Tests editing a join (an update per table) and an attached table.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Apply_JoinAndAttached()
	{
		SqlTableChanges c = new(await _TargetAsync("SELECT c.id, c.name, l.code, l.msg FROM customer c JOIN log l ON l.code = c.id ORDER BY c.id"));
		c.SetValue(c.Rows[0], 1, "Alicia");
		c.SetValue(c.Rows[0], 3, "uno");
		Assert.That(c.GetStatements(_Interpreter.Language), Has.Count.EqualTo(2));
		Assert.That((await _ApplyAsync(c)).Results.OfType<SqlError>(), Is.Empty);
		Assert.That(await _ScalarAsync("SELECT msg FROM log WHERE code = '1'"), Is.EqualTo("uno"));

		c = new(await _TargetAsync("SELECT * FROM archive.customer"));
		c.SetValue(c.Rows[0], 1, "sieben");
		Assert.That((await _ApplyAsync(c)).Results.OfType<SqlError>(), Is.Empty);
		Assert.That(await _ScalarAsync("SELECT label FROM archive.customer"), Is.EqualTo("sieben"));
		Assert.That(await _ScalarAsync("SELECT COUNT(*) FROM main.customer WHERE name = 'sieben'"), Is.EqualTo(0L));
	}


	/// <summary>Tests the query of the table editor: the rowid is added where it is the key, filter and order become clauses, the
	///          result can be edited, and a filter that would make a second statement is rejected.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task TableQuery()
	{
		ITableItem plain = (ITableItem) (await _Catalog.FindObjectAsync(["main", "plain"]))!;
		ITableItem customer = (ITableItem) (await _Catalog.FindObjectAsync(["main", "customer"]))!;

		string q = await _Interpreter.GetTableQueryAsync(plain);
		Assert.That(q, Does.StartWith("SELECT rowid, *\nFROM "));
		SqlEditTarget t = await _TargetAsync(q);
		Assert.That(t.IsEditable && t.CanInsert && t.CanDelete, Is.True);
		Assert.That(t.Columns[0].IsKey, Is.True);

		q = await _Interpreter.GetTableQueryAsync(customer, " name <> 'Bob' -- no Bob", "name DESC ");
		Assert.That(q, Does.StartWith("SELECT *\nFROM "));
		Assert.That(q, Does.EndWith("\nWHERE name <> 'Bob' -- no Bob\nORDER BY name DESC"));
		SqlTable table = await _QueryAsync(q);
		Assert.That(table.Rows.Select(m => m[1]), Is.EqualTo(new object[] { "Carol", "Alice" }));
		Assert.That((await _Interpreter.GetEditTargetAsync(table, _Catalog)).IsEditable, Is.True);

		Assert.That(async () => await _Interpreter.GetTableQueryAsync(customer, "1 = 1; DELETE FROM customer"), Throws.ArgumentException);
		Assert.That(await _ScalarAsync("SELECT COUNT(*) FROM customer"), Is.EqualTo(3L));
	}


	/// <summary>Tests converting input texts to values.</summary>
	[Test]
	public void ParseValue()
	{
		ISqlLanguage l = SqliteLanguage.Instance;
		CultureInfo de = CultureInfo.GetCultureInfo("de-DE");

		Assert.That(l.ParseValue("42", new(0, "a", "INTEGER", typeof(long)), de), Is.EqualTo(42L));
		Assert.That(() => l.ParseValue("abc", new(0, "a", "INTEGER", typeof(long)), de), Throws.InstanceOf<FormatException>());
		Assert.That(l.ParseValue("2,5", new(0, "a", "REAL", typeof(double)), de), Is.EqualTo(2.5));
		Assert.That(l.ParseValue("2.5", new(0, "a", "REAL", typeof(double)), de), Is.EqualTo(2.5));
		Assert.That(l.ParseValue("", new(0, "a", "TEXT", typeof(string)), de), Is.EqualTo(string.Empty));
		Assert.That(l.ParseValue("0x0A1B", new(0, "a", "BLOB", typeof(byte[])), de), Is.EqualTo(new byte[] { 0x0A, 0x1B }));
		Assert.That(l.ParseValue("2026-11-05", new(0, "a", "DATETIME", typeof(string)), de), Is.EqualTo("2026-11-05"));
		Assert.That(l.ParseValue("06.11.2026 10:30", new(0, "a", "TIMESTAMP", typeof(string)), de), Is.EqualTo("2026-11-06 10:30:00"));
		Assert.That(l.ParseValue("2026-11-06T10:30:15.250", new(0, "a", "DATETIME", typeof(string)), de), Is.EqualTo("2026-11-06 10:30:15.250"));
		Assert.That(l.ParseValue("10:30", new(0, "a", "TIME", typeof(string)), de), Is.EqualTo("10:30:00"));
		Assert.That(l.ParseValue("2461350.5", new(0, "a", "DATE", typeof(string)), de), Is.EqualTo(2461350.5));
		Assert.That(() => l.ParseValue("jwedfz", new(0, "a", "TIMESTAMP", typeof(string)), de), Throws.InstanceOf<FormatException>());
		Assert.That(() => l.ParseValue("maybe", new(0, "a", "BOOLEAN", typeof(long)), de), Throws.InstanceOf<FormatException>());
		Assert.That(l.ParseValue("abc", new(0, "a", "NUMERIC", typeof(string)), de), Is.EqualTo("abc"));
		Assert.That(l.ParseValue("true", new(0, "a", "BOOLEAN", typeof(long)), de), Is.EqualTo(1L));

		ISqlLanguage ansi = new _TestLanguage();
		Assert.That(ansi.ParseValue("12", new(0, "a", "int", typeof(int)), de), Is.EqualTo(12));
		Assert.That(ansi.ParseValue("1,25", new(0, "a", "decimal", typeof(decimal)), de), Is.EqualTo(1.25m));
		Assert.That(ansi.ParseValue("2026-11-05 10:30", new(0, "a", "datetime", typeof(DateTime)), de), Is.EqualTo(new DateTime(2026, 11, 5, 10, 30, 0)));
		Assert.That(ansi.ParseValue("yes", new(0, "a", "bit", typeof(bool)), de), Is.EqualTo(true));
		Assert.That(() => ansi.ParseValue("300", new(0, "a", "tinyint", typeof(byte)), de), Throws.InstanceOf<FormatException>());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _TestLanguage                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a language with the defaults of the base class.</summary>
	private sealed class _TestLanguage: SqlLanguageBase
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		public _TestLanguage(): base("test")
		{}
	}
}
