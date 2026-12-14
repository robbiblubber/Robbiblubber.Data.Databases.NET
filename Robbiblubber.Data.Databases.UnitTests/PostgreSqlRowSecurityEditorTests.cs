namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;



/// <summary>This class tests the PostgreSQL windows for policies and default privileges and row level security in the table editor.</summary>
/// <remarks>The tests run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string; the user must be
///          a superuser or have CREATEROLE. Each test works in a schema of its own and with roles named <c>rqoon_t_…</c>, which
///          are dropped afterwards.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class PostgreSqlRowSecurityEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";

	/// <summary>Script that creates the test objects; <c>{p}</c> is the prefix of the roles.</summary>
	private const string _SCRIPT = """
		CREATE ROLE {p}staff;
		CREATE ROLE {p}owner;
		CREATE TABLE article (id int PRIMARY KEY, name text, owner text);
		CREATE VIEW article_names AS SELECT name FROM article;
		CREATE POLICY own ON article FOR UPDATE TO {p}staff USING (owner = current_user);
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider of the test, NULL before it is opened.</summary>
	private PostgreSqlProvider? _Provider = null;

	/// <summary>Schema of the test.</summary>
	private string _Schema = string.Empty;

	/// <summary>Prefix of the roles of the test.</summary>
	private string _Prefix = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the PostgreSQL provider and its commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new PostgreSqlProviderDescriptor());
		CatalogCommands.Discover(typeof(PostgreSqlVisuals).Assembly);
	}


	/// <summary>Drops the schema and the roles of the test and closes the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			_Execute("DROP SCHEMA IF EXISTS " + _Schema + " CASCADE");
			_Execute("DO $$DECLARE r text; BEGIN FOR r IN SELECT quote_ident(rolname) FROM pg_roles WHERE rolname LIKE '" + _Prefix + "%' LOOP " +
					 "EXECUTE 'DROP OWNED BY ' || r; EXECUTE 'DROP ROLE ' || r; END LOOP; END$$");
		}
		finally
		{
			_Wait(_Provider.DisposeAsync().AsTask());
			_Provider = null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Waits for a task while the messages of the thread are processed.</summary>
	/// <param name="task">Task.</param>
	private static void _Wait(Task task)
	{
		DateTime end = DateTime.Now.AddSeconds(20);
		while((!task.IsCompleted) && (DateTime.Now < end))
		{
			Application.DoEvents();
			Thread.Sleep(5);
		}
		task.GetAwaiter().GetResult();
		for(int i = 0; i < 3; i++) { Application.DoEvents(); }
	}


	/// <summary>Waits for a task while the messages of the thread are processed.</summary>
	/// <typeparam name="T">Type of the result.</typeparam>
	/// <param name="task">Task.</param>
	/// <returns>Returns the result.</returns>
	private static T _Wait<T>(Task<T> task)
	{
		_Wait((Task) task);
		return task.Result;
	}


	/// <summary>Gets a child of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static ICatalogItem _Child(ICatalogItem item, string name)
	{
		return _Wait(item.GetChildrenAsync().AsTask()).Single(m => m.Name == name);
	}


	/// <summary>Gets the keys of the commands of a kind.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns the keys.</returns>
	private static string[] _Keys(ICatalogItem item, CatalogCommandKind kind)
	{
		return CatalogCommands.GetCommands(item).Where(m => m.Kind == kind).Select(m => m.Key).ToArray();
	}


	/// <summary>Applies the statements of an editor, as the dialog does.</summary>
	/// <param name="editor">Editor.</param>
	/// <returns>Returns the statements.</returns>
	private static IReadOnlyList<string> _Apply(ICatalogObjectEditor editor)
	{
		Assert.That(editor.Error, Is.Null);
		IReadOnlyList<string> rval = editor.GetStatements();
		_Wait(editor.ApplyAsync(rval, CancellationToken.None));
		editor.Applied();
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Runs a script.</summary>
	/// <param name="script">Script.</param>
	private void _Execute(string script)
	{
		SqlRun run = new(script);
		_Wait(run.CollectAsync(_Provider!.Descriptor.CreateInterpreter(_Provider).ExecuteAsync(script)));
		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty, script);
	}


	/// <summary>Opens a provider for the test server with the test objects, or ignores the test if no server is configured.</summary>
	/// <returns>Returns the schema item.</returns>
	private PostgreSqlSchemaItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		string id = Guid.NewGuid().ToString("N")[..10];
		_Schema = "rqoon_test_" + id;
		_Prefix = "rqoon_t_" + id + "_";
		_Provider = new() { EnhancedConnectionString = cs + ";Search Path=" + _Schema };
		_Wait(_Provider.OpenAsync());
		_Execute("CREATE SCHEMA " + _Schema);
		_Execute(_SCRIPT.Replace("{p}", _Prefix));

		return (PostgreSqlSchemaItem) _Child(_Child(_Provider.Catalog.Items[0], "Schemas"), _Schema);
	}


	/// <summary>Gets a table of the schema.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the table.</returns>
	private static PostgreSqlTableItem _Table(PostgreSqlSchemaItem schema, string name)
	{
		return (PostgreSqlTableItem) _Child(_Child(schema, "Tables"), name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests where the commands for policies and default privileges are.</summary>
	[Test]
	public void Commands()
	{
		PostgreSqlSchemaItem schema = _Open();
		ICatalogItem database = _Provider!.Catalog.Items[0];
		PostgreSqlTableItem article = _Table(schema, "article");
		ICatalogItem view = _Child(_Child(schema, "Views"), "article_names");
		ICatalogItem policies = _Child(article, "Policies"), own = _Child(policies, "own");
		ICatalogItem system = _Child(_Child(database, "Schemas"), "pg_catalog");

		Assert.That(_Keys(article, CatalogCommandKind.NEW), Does.Contain("new.policy"));
		Assert.That(_Keys(policies, CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.policy" }));
		Assert.That(_Keys(view, CatalogCommandKind.NEW), Does.Not.Contain("new.policy"));
		Assert.That(_Keys(own, CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.policy" }));
		Assert.That(_Keys(database, CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges", "defaultprivileges" }));
		Assert.That(_Keys(schema, CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges", "grantwizard", "defaultprivileges" }));
		Assert.That(_Keys(system, CatalogCommandKind.PRIVILEGES), Is.Empty);
		Assert.That(_Keys(article, CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges" }));
	}


	/// <summary>Tests the editor of a new policy.</summary>
	[Test]
	public void PolicyEditor_New()
	{
		PostgreSqlSchemaItem schema = _Open();
		PostgreSqlTableItem article = _Table(schema, "article");
		string table = article.QualifiedName, staff = _Prefix + "staff";
		IReadOnlyList<string> roles = _Wait(PostgreSqlRoleDefinition.GetRoleNamesAsync(_Provider!.Catalog));

		using _PolicyEditor editor = new(_Provider.Catalog, table, roles, false, null, ["policy"], null, null);
		Assert.That(editor.Title, Is.EqualTo("New Policy on " + table));
		Assert.That(editor.Pages.Select(m => m.Text), Is.EqualTo(new[] { "General", "Using", "With Check" }));
		Assert.That(editor._NameBox.Text, Is.EqualTo("policy_2"));
		Assert.That(editor._CommandBox.SelectedItem, Is.EqualTo("ALL"));
		Assert.That(editor._TypeBox.SelectedIndex, Is.Zero);
		Assert.That(editor._RowSecurityLabel.Text, Does.Contain("Row level security is off"));
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "CREATE POLICY policy_2 ON " + table + " TO PUBLIC" }));

		editor._NameBox.Text = "readers";
		editor._CommandBox.SelectedItem = "SELECT";
		Assert.That(editor._WithCheckBox.Enabled, Is.False);
		editor._WithCheckBox.Text = "false";
		editor._UsingBox.Text = "owner = current_user";
		editor._TypeBox.SelectedIndex = 1;
		editor._RolesBox.SetItemChecked(editor._RolesBox.Items.IndexOf(staff), true);
		Assert.That(_Apply(editor), Is.EqualTo(new[] { "CREATE POLICY readers ON " + table + " AS RESTRICTIVE FOR SELECT TO " + staff + "\n    USING (owner = current_user)" }));
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That((editor.GetResult().SelectKind, editor.GetResult().SelectName), Is.EqualTo((PostgreSqlKinds.Policy, "readers")));

		editor._CommandBox.SelectedItem = "INSERT";
		Assert.That(editor._UsingBox.Enabled, Is.False);
		Assert.That(editor.GetStatements()[0], Is.EqualTo("DROP POLICY readers ON " + table));
	}


	/// <summary>Tests the editor of an existing policy: rename, roles, condition and comment with ALTER POLICY.</summary>
	[Test]
	public void PolicyEditor_Existing()
	{
		PostgreSqlSchemaItem schema = _Open();
		PostgreSqlTableItem article = _Table(schema, "article");
		string table = article.QualifiedName, staff = _Prefix + "staff";
		PostgreSqlPolicyDefinition original = _Wait(PostgreSqlPolicyDefinition.LoadAsync(_Provider!.Catalog, table, "own"))!;
		IReadOnlyList<string> roles = _Wait(PostgreSqlRoleDefinition.GetRoleNamesAsync(_Provider.Catalog));

		using _PolicyEditor editor = new(_Provider.Catalog, table, roles, true, null, [], original, null);
		Assert.That(editor.Title, Is.EqualTo("Policy Properties: own"));
		Assert.That(editor._CommandBox.SelectedItem, Is.EqualTo("UPDATE"));
		Assert.That(editor._RolesBox.CheckedItems.Cast<string>(), Is.EqualTo(new[] { staff }));
		Assert.That(editor._UsingBox.Text, Is.EqualTo("owner = CURRENT_USER"));
		Assert.That(editor._RowSecurityLabel.Text, Is.Empty);
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._NameBox.Text = "mine";
		editor._RolesBox.SetItemChecked(editor._RolesBox.Items.IndexOf(staff), false);
		editor._WithCheckBox.Text = "owner = current_user";
		Assert.That(_Apply(editor), Is.EqualTo(new[] { "ALTER POLICY own ON " + table + " RENAME TO mine",
													   "ALTER POLICY mine ON " + table + " TO PUBLIC\n    WITH CHECK (owner = current_user)" }));
		Assert.That(editor._WithCheckBox.Text, Is.EqualTo("owner = CURRENT_USER"));
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._NameBox.Text = " ";
		Assert.That(editor.Error, Is.EqualTo("Enter a name."));
		Assert.That(editor.GetStatements(), Is.Empty);
	}


	/// <summary>Tests the check boxes of row level security in the table editor.</summary>
	[Test]
	public void TableEditor_RowSecurity()
	{
		PostgreSqlSchemaItem schema = _Open();
		PostgreSqlTableItem article = _Table(schema, "article");
		string table = article.QualifiedName;

		PostgreSqlTableDefinition definition = _Wait(article.GetTableDefinitionAsync())!;
		using _TableEditor editor = new(article.Catalog, _Schema, null, [], definition);
		Assert.That((editor._RowSecurityBox.Checked, editor._ForceRowSecurityBox.Checked), Is.EqualTo((false, false)));

		editor._RowSecurityBox.Checked = true;
		Assert.That(_Apply(editor), Is.EqualTo(new[] { "ALTER TABLE " + table + " ENABLE ROW LEVEL SECURITY" }));
		Assert.That(editor._RowSecurityBox.Checked, Is.True);
		editor._ForceRowSecurityBox.Checked = true;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER TABLE " + table + " FORCE ROW LEVEL SECURITY" }));

		CatalogFolder policies = (CatalogFolder) _Child(article, "Policies");
		policies.Invalidate();
		Assert.That(_Child(policies, "own").Flags.HasFlag(CatalogItemFlag.INVALID), Is.False);
	}


	/// <summary>Tests the window "Default Privileges…" of the database and of a schema.</summary>
	[Test]
	public void DefaultPrivilegesEditor()
	{
		PostgreSqlSchemaItem schema = _Open();
		string owner = _Prefix + "owner", staff = _Prefix + "staff";
		IReadOnlyList<string> roles = _Wait(PostgreSqlRoleDefinition.GetRoleNamesAsync(_Provider!.Catalog));

		PostgreSqlDefaultPrivileges defaults = _Wait(PostgreSqlDefaultPrivileges.LoadAsync(_Provider.Catalog, null))!;
		using(_DefaultPrivilegesEditor editor = new(_Provider.Catalog, "db", defaults, roles))
		{
			Assert.That(editor.Title, Is.EqualTo("Default Privileges: db"));
			Assert.That(editor.Pages.Select(m => m.Text), Is.EqualTo(new[] { "General", "Tables", "Sequences", "Functions", "Types", "Schemas" }));
			Assert.That(editor._RoleBox.SelectedItem, Is.EqualTo(defaults.CurrentUser));
			Assert.That(editor.GetStatements(), Is.Empty);

			editor._RoleBox.SelectedItem = owner;
			DataGridView tables = editor._GetGrid("TABLES")._GrantGrid;
			Assert.That(tables.Rows.Cast<DataGridViewRow>().Select(m => m.Cells[0].Value), Is.EqualTo(new object[] { owner }));
			editor._GetGrid("TABLES")._AddButton.PerformClick();
			tables.Rows[1].Cells[0].Value = staff;
			DataGridView functions = editor._GetGrid("FUNCTIONS")._GrantGrid;
			functions.Rows.RemoveAt(1);

			Assert.That(_Apply(editor), Is.EqualTo(new[] { "ALTER DEFAULT PRIVILEGES FOR ROLE " + owner + " GRANT SELECT ON TABLES TO " + staff,
														   "ALTER DEFAULT PRIVILEGES FOR ROLE " + owner + " REVOKE EXECUTE ON FUNCTIONS FROM PUBLIC" }));
			Assert.That(editor._DefinedLabel.Text, Does.Contain(owner + ": Tables, Functions"));
			Assert.That(editor._GetGrid("TABLES")._GrantGrid.Rows.Count, Is.EqualTo(2));
			Assert.That(editor.GetStatements(), Is.Empty);
		}

		defaults = _Wait(PostgreSqlDefaultPrivileges.LoadAsync(_Provider.Catalog, _Schema))!;
		using(_DefaultPrivilegesEditor editor = new(_Provider.Catalog, _Schema, defaults, roles))
		{
			Assert.That(editor.Pages.Select(m => m.Text), Is.EqualTo(new[] { "General", "Tables", "Sequences", "Functions", "Types" }));
			Assert.That(editor._DefinedLabel.Text, Is.EqualTo("none"));
			editor._RoleBox.SelectedItem = owner;
			Assert.That(editor._GetGrid("SEQUENCES")._GrantGrid.Rows.Count, Is.Zero);
			editor._GetGrid("SEQUENCES")._AddButton.PerformClick();
			Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER DEFAULT PRIVILEGES FOR ROLE " + owner + " IN SCHEMA " + _Schema + " GRANT USAGE ON SEQUENCES TO PUBLIC" }));
		}
	}
}
