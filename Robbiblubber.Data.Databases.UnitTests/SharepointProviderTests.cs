namespace Robbiblubber.Data.Databases.UnitTests;

using System.Globalization;

using Robbiblubber.Data.Databases.SharepointTables;
using Robbiblubber.Data.SharepointTables;
using Robbiblubber.Spellbook;



/// <summary>This class tests the SharePoint provider against a simulated Microsoft Graph.</summary>
[TestFixture]
public class SharepointProviderTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider of the test.</summary>
	private SharepointProvider? _Provider;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Discover(typeof(SharepointProviderDescriptor).Assembly);
	}


	/// <summary>Closes the provider of the test.</summary>
	[TearDown]
	public async Task TearDownTest()
	{
		if(_Provider is not null) { await _Provider.DisposeAsync(); }
		_Provider = null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider.</summary>
	/// <param name="handler">Handler, NULL for the task items.</param>
	/// <returns>Returns the provider.</returns>
	private async Task<SharepointProvider> _OpenAsync(TestGraphHandler? handler = null)
	{
		_Provider = TestGraphData.CreateProvider(handler ?? TestGraphData.CreateItemHandler());
		await _Provider.OpenAsync();
		return _Provider;
	}


	/// <summary>Executes a script.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _ExecuteAsync(ISqlInterpreter interpreter, string script)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(interpreter.ExecuteAsync(script));
		return rval;
	}


	/// <summary>Gets a child by its name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static async Task<ICatalogItem> _ChildAsync(ICatalogItem item, string name)
	{
		return (await item.GetChildrenAsync()).Single(m => m.Name == name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The descriptor is found, has the settings and a language without transactions.</summary>
	[Test]
	public void Descriptor()
	{
		DbProviderDescriptor d = DbProviders.Find(SharepointProviderDescriptor.KEY)!;

		Assert.That(d, Is.Not.Null);
		Assert.That(d.Create(), Is.InstanceOf<SharepointProvider>());
		Assert.That(d.Language.SupportsTransactions, Is.False);
		Assert.That(d.Language.GetSavepointStatement("x"), Is.Null);
		Assert.That(d.Settings.Where(m => m.IsRequired).Select(m => m.Name), Is.SupersetOf(new[] { "Site", "ClientId" }));
		Assert.That(d.Settings.Where(m => m.IsSecret).Select(m => m.Name), Is.EquivalentTo(new[] { "ClientSecret", "CertificatePassword" }));
		Assert.That(d.Settings.Select(m => m.Name), Does.Not.Contain("TokenProvider").And.Not.Contain("MessageHandler"));
	}


	/// <summary>The settings make up the connection string; secrets are saved only on request, settings that do not apply are not
	///          saved.</summary>
	[Test]
	public void ConnectionString()
	{
		SharepointProvider p = new()
		{
			Site = " https://contoso.sharepoint.com/sites/test ", ClientId = "abc", Authentication = SharepointAuthentication.CLIENT_SECRET, ClientSecret = "s3cret",
			UseBroker = true, TokenCache = false, PageSize = 200
		};
		SharepointConnectionStringBuilder b = new(p.ConnectionString);

		Assert.That(b.Site, Is.EqualTo("https://contoso.sharepoint.com/sites/test"));
		Assert.That(b.ClientId, Is.EqualTo("abc"));
		Assert.That(b.Authentication, Is.EqualTo(SharepointAuthentication.CLIENT_SECRET));
		Assert.That(b.ClientSecret, Is.EqualTo("s3cret"));
		Assert.That(b.UseBroker, Is.True);
		Assert.That(b.TokenCache, Is.False);
		Assert.That(b.PageSize, Is.EqualTo(200));

		DdnElement e = Ddn.Create();
		p.Save(e);
		Assert.That(e["ClientSecret"].Exists, Is.False);
		Assert.That(e["Site"].Exists, Is.True);
		Assert.That(e["UseBroker"].Exists, Is.False, "The broker only applies to the interactive sign-in.");

		p.SaveSecrets = true;
		e = Ddn.Create();
		p.Save(e);
		SharepointProvider q = (SharepointProvider) DbProviders.Load(e);
		Assert.That(q.ClientSecret, Is.EqualTo("s3cret"));
		Assert.That(q.Authentication, Is.EqualTo(SharepointAuthentication.CLIENT_SECRET));
		Assert.That(q.UseBroker, Is.False);
	}


	/// <summary>A query returns the items with the columns of the list as base columns.</summary>
	[Test]
	public async Task Query()
	{
		SharepointProvider p = await _OpenAsync();
		SqlRun run = await _ExecuteAsync(p.Descriptor.CreateInterpreter(p), "SELECT ID, Title FROM Tasks ORDER BY ID");

		Assert.That(run.ErrorCount, Is.EqualTo(0));
		SqlTable t = run.Tables.Single();
		Assert.That(t.Columns.Select(m => m.Name), Is.EqualTo(new[] { "ID", "Title" }));
		Assert.That(t.Columns[0].IsKey, Is.True);
		Assert.That(t.Columns[1].BaseTable, Is.EqualTo("Tasks"));
		Assert.That(t.Columns[1].BaseColumn, Is.EqualTo("Title"));
		Assert.That(t.Rows.Select(m => Convert.ToString(m[0], CultureInfo.InvariantCulture) + ":" + m[1]), Is.EqualTo(new[] { "1:Alpha", "2:beta", "3:Gamma" }));
	}


	/// <summary>Notes of the driver become messages, errors carry the position of the driver.</summary>
	[Test]
	public async Task MessagesAndErrors()
	{
		TestGraphHandler h = TestGraphData.CreateItemHandler(m => m.On(r => r.PathAndQuery.Contains("$filter="),
																	   _ => TestGraphHandler.Json(400, "{\"error\":{\"code\":\"invalidRequest\",\"message\":\"Field 'Status' cannot be referenced\"}}")));
		SharepointProvider p = await _OpenAsync(h);
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);

		SqlRun run = await _ExecuteAsync(ip, "SELECT ID FROM Tasks WHERE Status = 'Open'");
		Assert.That(run.ErrorCount, Is.EqualTo(0));
		Assert.That(run.Tables.Single().Rows, Has.Count.EqualTo(2));
		Assert.That(run.Results.OfType<SqlMessage>().Select(m => m.Text), Has.One.Contains("Field 'Status' cannot be referenced"));

		run = await _ExecuteAsync(ip, "SELECT Nope FROM Tasks");
		SqlError e = run.Results.OfType<SqlError>().Single();
		Assert.That(e.Position, Is.EqualTo(7));
	}


	/// <summary>The interpreter refuses manual mode and transaction control.</summary>
	[Test]
	public async Task NoTransactions()
	{
		SharepointProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);

		Assert.Throws<NotSupportedException>(() => ip.TransactionMode = SqlTransactionMode.MANUAL);
		Assert.That(ip.TransactionMode, Is.EqualTo(SqlTransactionMode.AUTO_COMMIT));
		ip.TransactionMode = SqlTransactionMode.AUTO_COMMIT;

		foreach(string i in new[] { "BEGIN", "COMMIT", "ROLLBACK", "SAVEPOINT a", "/transactions on" })
		{
			SqlRun run = await _ExecuteAsync(ip, i);
			Assert.That(run.Results.OfType<SqlError>().Select(m => m.Exception), Has.One.InstanceOf<NotSupportedException>(), i);
		}
		Assert.That(ip.TransactionMode, Is.EqualTo(SqlTransactionMode.AUTO_COMMIT));
		await Assert.ThatAsync(() => p.BeginTransactionAsync(), Throws.InstanceOf<NotSupportedException>());
		Assert.That(p.Transaction, Is.Null);
	}


	/// <summary>Statements change items without a transaction.</summary>
	[Test]
	public async Task Insert()
	{
		TestGraphHandler h = TestGraphData.CreateItemHandler(m => m.On(r => (r.Method == "POST") && r.PathAndQuery.EndsWith("/lists/aaaa/items"),
																	   _ => TestGraphHandler.Json(201, "{\"id\":\"10\"}")));
		SharepointProvider p = await _OpenAsync(h);
		SqlRun run = await _ExecuteAsync(p.Descriptor.CreateInterpreter(p), "INSERT INTO Tasks (Title, Amount) VALUES ('New', 3)");

		Assert.That(run.ErrorCount, Is.EqualTo(0));
		Assert.That(run.Results.OfType<SqlRowsAffected>().Single().Count, Is.EqualTo(1));
		Assert.That(h.Requests.Single(m => m.Method == "POST").Body, Does.Contain("\"Title\":\"New\""));
		Assert.That(p.Transaction, Is.Null);
	}


	/// <summary>Edited rows are applied without a transaction: a row that has been written stays written when a later row
	///          fails.</summary>
	[Test]
	public async Task Apply_Partial()
	{
		TestGraphHandler h = TestGraphData.CreateItemHandler(m => m.On(r => (r.Method == "PATCH") && r.PathAndQuery.Contains("/items/1/fields"), _ => TestGraphHandler.Json(200, "{}"))
																	.On(r => (r.Method == "PATCH") && r.PathAndQuery.Contains("/items/2/fields"),
																		_ => TestGraphHandler.Json(500, "{\"error\":{\"code\":\"generalException\",\"message\":\"Boom\"}}")));
		SharepointProvider p = await _OpenAsync(h);
		ISqlInterpreter ip = p.Descriptor.CreateInterpreter(p);
		SqlTable table = (await _ExecuteAsync(ip, "SELECT ID, Title FROM Tasks WHERE ID <= 2 ORDER BY ID")).Tables.Single();
		SqlEditTarget target = await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog));

		Assert.That(target.IsEditable, Is.True, target.RestrictionText);
		SqlTableChanges changes = new(target);
		changes.SetValue(changes.Rows[0], 1, "Alpha 2");
		changes.SetValue(changes.Rows[1], 1, "beta 2");

		SqlRun run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));

		Assert.That(run.Results.OfType<SqlRowsAffected>().Count(), Is.EqualTo(1));
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("Boom"));
		Assert.That(changes.Rows[0].HasChanges, Is.False);
		Assert.That(h.Requests.Single(m => (m.Method == "PATCH") && m.PathAndQuery.Contains("/items/1/")).Body, Does.Contain("\"Title\":\"Alpha 2\""));
		Assert.That(changes.Rows[1].HasChanges, Is.True);
		Assert.That(changes.Rows[1].Error, Does.Contain("Boom"));
		Assert.That(p.Transaction, Is.Null);
	}


	/// <summary>The catalog shows the site, the lists in their folders and the columns.</summary>
	[Test]
	public async Task Catalog()
	{
		SharepointProvider p = await _OpenAsync(TestGraphData.CreateHandler());
		ICatalogItem site = p.Catalog.Items.Single();

		Assert.That(site.Name, Is.EqualTo("test"));
		Assert.That(site.Kind, Is.EqualTo(SharepointCatalog.SiteKind));
		Assert.That(site.QualifiedName, Is.Empty);
		Assert.That((await site.GetPropertiesAsync()).Single(m => m.Key == "displayname").Value, Is.EqualTo("Test Site"));

		IReadOnlyList<ICatalogItem> folders = await site.GetChildrenAsync();
		Assert.That(folders, Has.Count.EqualTo(3));
		Assert.That((await folders[0].GetChildrenAsync()).Select(m => m.Name), Is.EquivalentTo(new[] { "Tasks", "customers" }));
		Assert.That((await folders[1].GetChildrenAsync()).Select(m => m.Kind), Is.All.EqualTo(SharepointCatalog.LibraryKind));
		Assert.That((await folders[1].GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "Documents" }));
		Assert.That((await folders[2].GetChildrenAsync()).Select(m => m.Flags), Is.All.EqualTo(CatalogItemFlag.SYSTEM));
		Assert.That((await folders[2].GetChildrenAsync()).Count, Is.EqualTo(2));

		ITableItem tasks = (ITableItem) await _ChildAsync(folders[0], "Tasks");
		Assert.That(tasks.QualifiedName, Is.EqualTo("Tasks"));
		Assert.That(tasks.Query, Is.EqualTo("SELECT * FROM Tasks"));
		Assert.That(tasks.IsUpdatable, Is.True);
		Assert.That(tasks.HasForeignKeys, Is.False);
		Assert.That(await tasks.GetKeyColumnsAsync(), Is.EqualTo(new[] { "ID" }));
		Assert.That(await p.Catalog.FindAsync("Tasks", CatalogKind.Table), Is.SameAs(tasks));

		IReadOnlyList<IColumnItem> columns = await tasks.GetColumnsAsync();
		Assert.That(columns.Select(m => m.Name), Does.Contain("ID").And.Contain("Title").And.Not.Contain("_ModerationStatus"));
		IColumnItem id = columns.Single(m => m.Name == "ID");
		Assert.That(id.Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY), Is.True);
		Assert.That(columns.Single(m => m.Name == "Title").Flags.HasFlag(CatalogItemFlag.NOT_NULL), Is.True);
		Assert.That(columns.Single(m => m.Name == "Title").QualifiedName, Is.EqualTo("Tasks.Title"));
		Assert.That(columns.Single(m => m.Name == "Due").DisplayName, Is.EqualTo("Due (Due date)"));
		Assert.That(columns.Single(m => m.Name == "Done").Default, Is.EqualTo("'0'"));
		Assert.That(columns.Single(m => m.Name == "Total").Flags.HasFlag(CatalogItemFlag.GENERATED), Is.True);
		Assert.That(columns.Single(m => m.Name == "Customer").ReferencedTable, Is.Null);
		Assert.That((await columns.Single(m => m.Name == "Customer").GetPropertiesAsync()).Single(m => m.Key == "lookup").Value, Is.EqualTo("customers.Title"));
		Assert.That((await columns.Single(m => m.Name == "Link").GetPropertiesAsync()).Single(m => m.Key == "writable").Value, Is.EqualTo(false));

		IReadOnlyList<ICatalogItem> system = await (await tasks.GetChildrenAsync())[1].GetChildrenAsync();
		Assert.That(system.Select(m => m.Name), Is.EqualTo(new[] { "_ModerationStatus" }));
		Assert.That(system[0].Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
	}


	/// <summary>The definition of a list is its CREATE TABLE statement; columns that cannot be created are followed by a comment.</summary>
	[Test]
	public async Task Definition()
	{
		SharepointProvider p = await _OpenAsync(TestGraphData.CreateHandler());
		IReadOnlyList<ICatalogItem> folders = await p.Catalog.Items.Single().GetChildrenAsync();
		ICatalogItem tasks = await _ChildAsync(folders[0], "Tasks");

		string n = Environment.NewLine;
		Assert.That(await tasks.GetDefinitionAsync(), Is.EqualTo("CREATE TABLE Tasks" + n + "(" + n +
																 "    Title TEXT NOT NULL INDEXED," + n +
																 "    Notes NOTE," + n +
																 "    Amount NUMBER," + n +
																 "    Price CURRENCY," + n +
																 "    Due DATE DISPLAY 'Due date'," + n +
																 "    Done BOOLEAN DEFAULT FALSE," + n +
																 "    Status CHOICE('Open', 'Closed')," + n +
																 "    Tags MULTI_CHOICE('A', 'B', 'C')," + n +
																 "    Customer LOOKUP(customers)," + n +
																 "    Related MULTI_LOOKUP(Tasks)," + n +
																 "    AssignedTo PERSON DISPLAY 'Assigned to'," + n +
																 "    Link HYPERLINK," + n +
																 "    Photo PICTURE," + n +
																 "    Total CALCULATED, -- cannot be created with SQL" + n +
																 "    Mystery UNKNOWN -- cannot be created with SQL" + n + ")"));
		Assert.That(await (await _ChildAsync(folders[0], "customers")).GetDefinitionAsync(), Is.EqualTo("CREATE TABLE customers" + n + "(" + n + "    Title TEXT" + n + ")" + n +
																										 "DESCRIPTION 'All customers'"));
		Assert.That(await (await _ChildAsync(folders[1], "Documents")).GetDefinitionAsync(), Does.StartWith("-- Document library"));

		IReadOnlyList<IColumnItem> columns = await ((ITableItem) tasks).GetColumnsAsync();
		Assert.That(await columns.Single(m => m.Name == "Due").GetDefinitionAsync(), Is.EqualTo("ALTER TABLE Tasks ADD COLUMN Due DATE DISPLAY 'Due date'"));
		Assert.That(await columns.Single(m => m.Name == "Total").GetDefinitionAsync(), Is.EqualTo("ALTER TABLE Tasks ADD COLUMN Total CALCULATED -- cannot be created with SQL"));
		Assert.That(await columns.Single(m => m.Name == "ID").GetDefinitionAsync(), Is.Null);
	}


	/// <summary>The definition of a list can be run without the columns that cannot be created: it creates a list with the same
	///          columns.</summary>
	[Test]
	public async Task Definition_Run()
	{
		TestGraphHandler h = TestGraphData.CreateHandler(m => m.On(r => (r.Method == "POST") && r.PathAndQuery.EndsWith("/lists"),
																   _ => TestGraphHandler.Json(201, "{\"id\":\"ffff\",\"name\":\"Copy\",\"displayName\":\"Copy\",\"list\":{\"template\":\"genericList\"}}"))
																.On(r => r.Method == "PATCH", _ => TestGraphHandler.Json(200, "{}")));
		SharepointProvider p = await _OpenAsync(h);
		ICatalogItem tasks = await _ChildAsync((await p.Catalog.Items.Single().GetChildrenAsync())[0], "Tasks");
		string sql = string.Join(Environment.NewLine, (await tasks.GetDefinitionAsync())!.Replace("CREATE TABLE Tasks", "CREATE TABLE Copy").Split(Environment.NewLine)
																	   .Where(m => !m.Contains("-- cannot")))
						   .Replace("Photo PICTURE," + Environment.NewLine + ")", "Photo PICTURE" + Environment.NewLine + ")");

		SqlRun run = await _ExecuteAsync(p.Descriptor.CreateInterpreter(p), sql);

		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("; ", run.Results.OfType<SqlError>().Select(m => m.Message)));
		string body = h.Requests.Single(m => m.Method == "POST").Body!;
		Assert.That(body, Does.Contain("\"displayName\":\"Copy\"").And.Contain("\"name\":\"Due\"").And.Contain("\"name\":\"Related\"").And.Not.Contain("\"name\":\"Total\""));
		Assert.That(SharepointLanguage.Instance.Split(sql).Single().Kind, Is.EqualTo(SqlStatementKind.DDL));
	}


	/// <summary>Lists and columns can be dropped, except system lists, ID, Title and system columns.</summary>
	[Test]
	public async Task Actions()
	{
		TestGraphHandler h = TestGraphData.CreateHandler(m => m.On(r => r.Method == "DELETE", _ => new HttpResponseMessage(System.Net.HttpStatusCode.NoContent)));
		SharepointProvider p = await _OpenAsync(h);
		IReadOnlyList<ICatalogItem> folders = await p.Catalog.Items.Single().GetChildrenAsync();
		ICatalogItem tasks = await _ChildAsync(folders[0], "Tasks");

		ICatalogAction drop = tasks.Actions.Single();
		Assert.That(drop.Key, Is.EqualTo("drop"));
		Assert.That(drop.Options.HasFlag(CatalogActionOption.CONFIRM), Is.True);
		Assert.That(drop.GetSql(tasks), Is.EqualTo("DROP TABLE Tasks"));
		Assert.That((await folders[2].GetChildrenAsync()).SelectMany(m => m.Actions), Is.Empty);

		IReadOnlyList<IColumnItem> columns = await ((ITableItem) tasks).GetColumnsAsync();
		Assert.That(columns.Single(m => m.Name == "ID").Actions, Is.Empty);
		Assert.That(columns.Single(m => m.Name == "Title").Actions, Is.Empty);
		ICatalogItem notes = columns.Single(m => m.Name == "Notes");
		Assert.That(notes.Actions.Single().GetSql(notes), Is.EqualTo("ALTER TABLE Tasks DROP COLUMN Notes"));
		Assert.That((await (await tasks.GetChildrenAsync())[1].GetChildrenAsync()).Single().Actions, Is.Empty);

		await notes.Actions.Single().ExecuteAsync(notes);
		Assert.That(h.Requests.Single(m => m.Method == "DELETE").PathAndQuery, Does.EndWith("/lists/aaaa/columns/c3"));
	}


	/// <summary>A changed list definition writes the statements that change the list, and the driver executes them.</summary>
	[Test]
	public async Task ListDefinition_Statements()
	{
		TestGraphHandler h = TestGraphData.CreateHandler(m => m.On(r => r.Method == "DELETE", _ => new HttpResponseMessage(System.Net.HttpStatusCode.NoContent))
																.On(r => r.Method == "PATCH", _ => TestGraphHandler.Json(200, "{}"))
																.On(r => (r.Method == "POST") && r.PathAndQuery.EndsWith("/columns"),
																	_ => TestGraphHandler.Json(201, "{\"id\":\"c99\",\"name\":\"Priority\",\"displayName\":\"Priority\",\"number\":{}}")));
		SharepointProvider p = await _OpenAsync(h);
		SharepointCatalog catalog = (SharepointCatalog) p.Catalog;
		SharepointListDefinition original = (await catalog.GetListDefinitionAsync("Tasks"))!;

		Assert.That(original.IsExisting, Is.True);
		Assert.That(original.Columns.Select(m => m.Name), Does.Not.Contain("ID").And.Not.Contain("_ModerationStatus").And.Contain("Title"));
		Assert.That(original.Columns.Single(m => m.Name == "Total").IsLocked, Is.True);
		Assert.That(await catalog.GetListNamesAsync(), Does.Contain("customers").And.Contain("Hidden List"));

		SharepointListDefinition target = original.Clone();
		Assert.That(target.GetStatements(original), Is.Empty);
		Assert.That(target.GetError(original), Is.Null);

		target.Columns.RemoveAll(m => m.Name == "Notes");
		SharepointColumnDefinition amount = target.Columns.Single(m => m.Name == "Amount");
		amount.IsRequired = true;
		amount.Default = "5";
		target.Columns.Single(m => m.Name == "Done").Default = null;
		target.Columns.Single(m => m.Name == "Status").Choices.Add("Waiting");
		target.Columns.Single(m => m.Name == "Title").IsUnique = true;
		target.Columns.Add(new SharepointColumnDefinition("Priority", SharepointColumnType.NUMBER) { DisplayName = "Priority (1-3)" });

		Assert.That(target.GetError(original), Is.Null);
		IReadOnlyList<string> statements = target.GetStatements(original);
		Assert.That(statements, Is.EqualTo(new[] { "ALTER TABLE Tasks DROP COLUMN Notes",
												  "ALTER TABLE Tasks ALTER COLUMN Title SET UNIQUE",
												  "ALTER TABLE Tasks ALTER COLUMN Amount SET NOT NULL, SET DEFAULT 5",
												  "ALTER TABLE Tasks ALTER COLUMN Done DROP DEFAULT",
												  "ALTER TABLE Tasks ALTER COLUMN Status SET CHOICES ('Open', 'Closed', 'Waiting')",
												  "ALTER TABLE Tasks ADD COLUMN Priority NUMBER DISPLAY 'Priority (1-3)'" }));
		Assert.That(original.Columns.Single(m => m.Name == "Status").Choices, Has.Count.EqualTo(2));

		await catalog.ExecuteScriptAsync(statements);
		Assert.That(h.Requests.Single(m => m.Method == "DELETE").PathAndQuery, Does.EndWith("/lists/aaaa/columns/c3"));
		Assert.That(h.Requests.Where(m => m.Method == "PATCH").Select(m => m.PathAndQuery), Has.Some.EndWith("/columns/c4"));
		Assert.That(h.Requests.Single(m => m.Method == "POST").Body, Does.Contain("\"name\":\"Priority\""));

		SharepointListDefinition copy = SharepointListDefinition.CreateNew("Tasks");
		copy.Columns.Add(new SharepointColumnDefinition("Due", SharepointColumnType.DATE_TIME) { IsDateOnly = true, DisplayName = "Due date" });
		Assert.That(copy.GetStatements(original), Does.Contain("ALTER TABLE Tasks DROP COLUMN Due"));
		copy.Rebase(original);
		Assert.That(copy.IsExisting, Is.True);
		Assert.That(copy.GetError(original), Is.Null);
		Assert.That(copy.GetStatements(original), Does.Contain("ALTER TABLE Tasks DROP COLUMN Notes").And.Not.Some.Contain(" Due").And.Not.Some.Contain("Title"));
	}


	/// <summary>Invalid list definitions report an error.</summary>
	[Test]
	public async Task ListDefinition_Errors()
	{
		SharepointProvider p = await _OpenAsync(TestGraphData.CreateHandler());
		SharepointListDefinition original = (await ((SharepointCatalog) p.Catalog).GetListDefinitionAsync("Tasks"))!;

		SharepointListDefinition t = original.Clone();
		t.Columns.Single(m => m.Name == "Amount").Type = SharepointColumnType.TEXT;
		Assert.That(t.GetError(original), Does.Contain("Amount"));

		t = original.Clone();
		t.Columns.RemoveAll(m => m.IsTitle);
		Assert.That(t.GetError(original), Does.Contain("Title"));

		t = original.Clone();
		t.Name = "Other";
		Assert.That(t.GetError(original), Is.Not.Null);

		t = original.Clone();
		t.Columns.Add(new SharepointColumnDefinition("_ModerationStatus", SharepointColumnType.TEXT));
		Assert.That(t.GetError(original), Does.Contain("_ModerationStatus"));

		original.Columns.Single(m => m.Name == "Due").Default = "[today]";
		t = original.Clone();
		Assert.That(t.GetError(original), Is.Null);
		Assert.That(t.GetStatements(original), Is.Empty);
		t.Columns.Single(m => m.Name == "Due").Default = "[me]";
		Assert.That(t.GetError(original), Does.Contain("Due"));

		SharepointListDefinition n = SharepointListDefinition.CreateNew("Projects");
		Assert.That(n.GetError(null), Is.Null);
		n.Columns.Add(new SharepointColumnDefinition("Created", SharepointColumnType.DATE_TIME));
		Assert.That(n.GetError(null), Does.Contain("Created"));
		n.Columns[1].Name = "title";
		Assert.That(n.GetError(null), Does.Contain("twice"));
		n.Columns[1] = new SharepointColumnDefinition("State", SharepointColumnType.CHOICE);
		Assert.That(n.GetError(null), Does.Contain("State"));
		n.Columns[1].Choices.Add("New");
		n.Columns[1].Default = "New";
		n.Columns.Add(new SharepointColumnDefinition("Start", SharepointColumnType.DATE_TIME) { IsDateOnly = true, Default = "2026-11-10" });
		n.Columns.Add(new SharepointColumnDefinition("Count", SharepointColumnType.NUMBER) { Default = "x" });
		Assert.That(n.GetError(null), Does.Contain("Count"));
		n.Columns[3].Default = "3.5";
		n.Columns.Add(new SharepointColumnDefinition("Code", SharepointColumnType.TEXT) { MaxLength = 300 });
		Assert.That(n.GetError(null), Does.Contain("255"));
		n.Columns[4].MaxLength = 20;
		n.Description = "All projects";

		Assert.That(n.GetError(null), Is.Null);
		string nl = Environment.NewLine;
		Assert.That(n.GetStatements(null).Single(), Is.EqualTo("CREATE TABLE Projects" + nl + "(" + nl + "    Title TEXT NOT NULL," + nl + "    State CHOICE('New') DEFAULT 'New'," + nl +
															   "    Start DATE DEFAULT '2026-11-10'," + nl + "    Count NUMBER DEFAULT 3.5," + nl + "    Code TEXT(20)" + nl + ")" + nl +
															   "DESCRIPTION 'All projects'"));

		SharepointListDefinition f = SharepointListDefinition.CreateNew("Plan");
		f.Columns.Add(new SharepointColumnDefinition("Start", SharepointColumnType.DATE_TIME) { IsDateOnly = true, Default = "[today]" });
		Assert.That(f.GetCreateStatement(true), Does.Contain("    Start DATE DEFAULT '[today]' -- default cannot be written with SQL" + nl + ")"));
		Assert.That(f.GetCreateStatement(), Does.Contain("    Start DATE" + nl + ")"));
	}


	/// <summary>The language quotes like the driver and writes literals the driver reads.</summary>
	[Test]
	public void Language()
	{
		ISqlLanguage l = SharepointLanguage.Instance;

		Assert.That(l.QuoteIdentifier("Tasks"), Is.EqualTo("Tasks"));
		Assert.That(l.QuoteIdentifier("Project Tasks"), Is.EqualTo("\"Project Tasks\""));
		Assert.That(l.QuoteIdentifier("Top"), Is.EqualTo("\"Top\""));
		Assert.That(l.FormatLiteral(true), Is.EqualTo("TRUE"));
		Assert.That(l.FormatLiteral(new DateTime(2026, 11, 10, 8, 30, 0, DateTimeKind.Utc)), Is.EqualTo("'2026-11-10T08:30:00Z'"));
		Assert.That(l.FormatLiteral("O'Brien"), Is.EqualTo("'O''Brien'"));
		Assert.That(l.Keywords, Does.Contain("CREATE").And.Contain("INDEXED"));
		Assert.That(l.DataTypes, Does.Contain("DATE"));
		Assert.That(l.Functions, Is.Empty);
		Assert.That(l.Split("SELECT * FROM Tasks; DELETE FROM Tasks WHERE ID = 1").Select(m => m.Kind), Is.EqualTo(new[] { SqlStatementKind.QUERY, SqlStatementKind.DML }));
		Assert.That(l.GetBindReferences("SELECT * FROM t WHERE a = :x AND b = @y", l.BindPrefixes).Select(m => m.Name), Is.EqualTo(new[] { "x", "y" }));
	}


	/// <summary>The device code of the driver is shown through <see cref="DbSignIn"/>.</summary>
	[Test]
	public async Task SignInHook()
	{
		_ = new SharepointProvider();
		string? shown = null;
		Func<string, CancellationToken, Task>? old = DbSignIn.MessageHandler;
		DbSignIn.MessageHandler = (m, n) => { shown = m; return Task.CompletedTask; };
		try
		{
			await SharepointTokenProvider.DeviceCodeHandler!("enter the code ABC", CancellationToken.None);
			Assert.That(shown, Is.EqualTo("enter the code ABC"));
		}
		finally { DbSignIn.MessageHandler = old; }
	}
}
