namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;



/// <summary>This class tests the PostgreSQL windows for roles and privileges and the template of rules.</summary>
/// <remarks>The tests run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string; the user must be
///          a superuser or have CREATEROLE. Each test works in a schema of its own and with roles named <c>rqoon_t_…</c>, which
///          are dropped afterwards.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class PostgreSqlSecurityEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";

	/// <summary>Script that creates the test objects; <c>{p}</c> is the prefix of the roles.</summary>
	private const string _SCRIPT = """
		CREATE ROLE {p}staff;
		CREATE ROLE {p}anna LOGIN IN ROLE {p}staff;
		CREATE TABLE article (id int PRIMARY KEY, name text);
		CREATE SEQUENCE counter;
		CREATE FUNCTION twice(n int) RETURNS int LANGUAGE sql AS 'SELECT n * 2';
		CREATE VIEW article_names AS SELECT name FROM article;
		CREATE MATERIALIZED VIEW article_count AS SELECT count(*) AS n FROM article;
		CREATE INDEX article_name ON article (name);
		CREATE RULE keep AS ON DELETE TO article DO INSTEAD NOTHING;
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


	/// <summary>Gets a role of the folder "Users" or "Roles".</summary>
	/// <param name="name">Name.</param>
	/// <param name="folder">Name of the folder.</param>
	/// <returns>Returns the role.</returns>
	private PostgreSqlRoleItem _Role(string name, string folder = "Users")
	{
		CatalogFolder roles = (CatalogFolder) _Provider!.Catalog.Items.Single(m => m.Name == folder);
		roles.Invalidate();
		return (PostgreSqlRoleItem) _Child(roles, name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests where the commands for roles, privileges and rules are.</summary>
	[Test]
	public void Commands()
	{
		PostgreSqlSchemaItem schema = _Open();
		ICatalogItem database = _Provider!.Catalog.Items[0];
		ICatalogItem article = _Child(_Child(schema, "Tables"), "article");
		ICatalogItem system = _Child(_Child(database, "Schemas"), "pg_catalog");

		Assert.That(_Keys(database, CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges", "defaultprivileges" }));
		Assert.That(_Keys(schema, CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges", "grantwizard", "defaultprivileges" }));
		Assert.That(_Keys(_Child(schema, "Tables"), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "grantwizard" }));
		foreach(ICatalogItem i in new[] { article, _Child(_Child(schema, "Sequences"), "counter"), _Child(_Child(schema, "Functions"), "twice"),
										  _Child(_Child(schema, "Views"), "article_names"), _Child(_Child(schema, "Materialized Views"), "article_count"),
										  _Child(_Child(article, "Columns"), "name") })
		{
			Assert.That(_Keys(i, CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "privileges" }), i.Name);
		}
		foreach(ICatalogItem i in new[] { system, _Child(_Child(system, "Tables"), "pg_class"), _Child(_Child(article, "Indexes"), "article_name"),
										  _Child(system, "Tables"), _Child(article, "Columns") })
		{
			Assert.That(_Keys(i, CatalogCommandKind.PRIVILEGES), Is.Empty, i.Name);
		}

		CatalogFolder users = (CatalogFolder) _Provider.Catalog.Items.Single(m => m.Name == "Users");
		CatalogFolder roles = (CatalogFolder) _Provider.Catalog.Items.Single(m => m.Name == "Roles");
		Assert.That(_Keys(database, CatalogCommandKind.NEW), Does.Not.Contain("new.role").And.Not.Contain("new.user"));
		Assert.That(_Keys(users, CatalogCommandKind.NEW), Does.Contain("new.user").And.Not.Contain("new.role"));
		Assert.That(_Keys(roles, CatalogCommandKind.NEW), Does.Contain("new.role").And.Not.Contain("new.user"));
		Assert.That(_Keys(_Role(_Prefix + "anna"), CatalogCommandKind.NEW), Does.Contain("new.user").And.Not.Contain("new.role"));
		Assert.That(_Keys(_Role(_Prefix + "staff", "Roles"), CatalogCommandKind.NEW), Does.Contain("new.role").And.Not.Contain("new.user"));
		Assert.That(_Keys(schema, CatalogCommandKind.NEW), Does.Not.Contain("new.role").And.Not.Contain("new.user"));
		Assert.That(_Keys(_Role(_Prefix + "anna"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.role" }));
		Assert.That(_Keys(_Role(_Prefix + "staff", "Roles"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.role" }));

		Assert.That(_Keys(article, CatalogCommandKind.NEW), Does.Contain("new.rule"));
		Assert.That(_Keys(_Child(article, "Rules"), CatalogCommandKind.NEW), Does.Contain("new.rule"));
		Assert.That(_Keys(_Child(_Child(schema, "Views"), "article_names"), CatalogCommandKind.NEW), Does.Contain("new.rule"));
		Assert.That(_Keys(_Child(_Child(schema, "Materialized Views"), "article_count"), CatalogCommandKind.NEW), Does.Not.Contain("new.rule"));
		Assert.That(_Keys(_Child(_Child(system, "Tables"), "pg_class"), CatalogCommandKind.NEW), Does.Not.Contain("new.rule"));

		string script = _NewRuleCommand._CreateScript((PostgreSqlTableItem) article);
		Assert.That(script, Does.StartWith("CREATE OR REPLACE RULE new_rule AS\n    ON DELETE TO " + _Schema + ".article\n"));
	}


	/// <summary>Tests the role editor for a new user: password check, memberships, the statements and the folder of the result.</summary>
	[Test]
	public void RoleEditor_New()
	{
		_Open();
		IReadOnlyList<string> roles = _Wait(PostgreSqlRoleDefinition.GetRoleNamesAsync(_Provider!.Catalog));
		using _RoleEditor editor = new(_Provider.Catalog, roles, null, true);

		Assert.That(editor.Title, Is.EqualTo("New User"));
		Assert.That(editor.Pages.Select(m => m.Text), Is.EqualTo(new[] { "General", "Attributes", "Member of" }));
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_user"));
		Assert.That(editor._LoginBox.Checked, Is.True);

		editor._NameBox.Text = _Prefix + "berta";
		editor._PasswordBox.Text = "Se;cr'et";
		Assert.That(editor.Error, Is.EqualTo("The passwords do not match."));
		editor._ConfirmBox.Text = "Se;cr'et";
		editor._LimitBox.Text = "x";
		Assert.That(editor.Error, Is.EqualTo("The connection limit is no whole number."));
		editor._LimitBox.Text = "5";
		editor._ValidUntilBox.Text = "2099-12-31";

		editor._AddButton.PerformClick();
		editor._MemberGrid.Rows[0].Cells[0].Value = _Prefix + "staff";
		editor._MemberGrid.Rows[0].Cells[1].Value = true;

		IReadOnlyList<string> statements = _Apply(editor);
		Assert.That(statements[0], Does.StartWith("CREATE ROLE " + _Prefix + "berta WITH LOGIN NOSUPERUSER").And.Contain("CONNECTION LIMIT 5").And.Contain("VALID UNTIL '2099-12-31'")
									   .And.Contain("PASSWORD 'SCRAM-SHA-256$4096:").And.Not.Contain("Se;cr"));
		Assert.That(statements[1], Is.EqualTo("GRANT " + _Prefix + "staff TO " + _Prefix + "berta WITH ADMIN OPTION"));

		PostgreSqlRoleDefinition loaded = _Wait(PostgreSqlRoleDefinition.LoadAsync(_Provider.Catalog, _Prefix + "berta"))!;
		Assert.That(loaded.ConnectionLimit, Is.EqualTo(5));
		Assert.That(loaded.MemberOf, Is.EqualTo(new[] { new PostgreSqlMembership(_Prefix + "staff", true) }));
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor._PasswordBox.Text, Is.Empty);

		CatalogCommandResult result = editor.GetResult();
		Assert.That(result.SelectParent, Is.SameAs(_Provider.Catalog.Items.Single(m => m.Name == "Users")));
		Assert.That((result.SelectKind, result.SelectName), Is.EqualTo((CatalogKind.User, _Prefix + "berta")));
	}


	/// <summary>Tests the role editor for a new role that cannot log in, and the folder of the result when "Can log in" is
	///          changed.</summary>
	[Test]
	public void RoleEditor_NewRole()
	{
		_Open();
		IReadOnlyList<string> roles = _Wait(PostgreSqlRoleDefinition.GetRoleNamesAsync(_Provider!.Catalog));
		using _RoleEditor editor = new(_Provider.Catalog, roles, null, false);

		Assert.That(editor.Title, Is.EqualTo("New Role"));
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_role"));
		Assert.That(editor._LoginBox.Checked, Is.False);

		editor._NameBox.Text = _Prefix + "clerks";
		Assert.That(_Apply(editor)[0], Does.StartWith("CREATE ROLE " + _Prefix + "clerks WITH NOLOGIN"));
		CatalogCommandResult result = editor.GetResult();
		Assert.That(result.SelectParent, Is.SameAs(_Provider.Catalog.Items.Single(m => m.Name == "Roles")));
		Assert.That(result.SelectKind, Is.EqualTo(CatalogKind.Role));
		Assert.That(_Role(_Prefix + "clerks", "Roles").CanLogin, Is.False);

		editor._LoginBox.Checked = true;
		Assert.That(_Apply(editor)[0], Does.StartWith("ALTER ROLE " + _Prefix + "clerks WITH LOGIN"));
		Assert.That(editor.GetResult().SelectParent, Is.SameAs(_Provider.Catalog.Items.Single(m => m.Name == "Users")));
		Assert.That(_Role(_Prefix + "clerks").CanLogin, Is.True);

		CatalogFolder groups = (CatalogFolder) _Provider.Catalog.Items.Single(m => m.Name == "Roles");
		groups.Invalidate();
		Assert.That(_Wait(groups.GetChildrenAsync().AsTask()).Select(m => m.Name), Does.Not.Contain(_Prefix + "clerks"));
	}


	/// <summary>Tests the role editor for existing and predefined roles.</summary>
	[Test]
	public void RoleEditor_Existing()
	{
		_Open();
		PostgreSqlRoleItem anna = _Role(_Prefix + "anna");
		PostgreSqlRoleDefinition original = _Wait(anna.GetRoleDefinitionAsync())!;
		IReadOnlyList<string> roles = _Wait(PostgreSqlRoleDefinition.GetRoleNamesAsync(_Provider!.Catalog));

		using(_RoleEditor editor = new(_Provider.Catalog, roles, _Wait(_Role(_Prefix + "staff", "Roles").GetRoleDefinitionAsync())))
		{
			Assert.That(editor.Title, Is.EqualTo("Role Properties: " + _Prefix + "staff"));
		}

		using(_RoleEditor editor = new(_Provider.Catalog, roles, original))
		{
			Assert.That(editor.Title, Is.EqualTo("User Properties: " + _Prefix + "anna"));
			Assert.That(editor._MemberGrid.Rows.Count, Is.EqualTo(1));
			Assert.That(editor.GetStatements(), Is.Empty);

			editor._CreateDbBox.Checked = true;
			editor._MemberGrid.Rows.RemoveAt(0);
			editor._NoPasswordBox.Checked = true;
			Assert.That(editor._PasswordBox.Enabled, Is.False);
			Assert.That(_Apply(editor), Is.EqualTo(new[]
			{
				"ALTER ROLE " + _Prefix + "anna WITH CREATEDB PASSWORD NULL",
				"REVOKE " + _Prefix + "staff FROM " + _Prefix + "anna"
			}));
			Assert.That(editor.GetStatements(), Is.Empty);
		}

		PostgreSqlRoleDefinition predefined = _Wait(PostgreSqlRoleDefinition.LoadAsync(_Provider.Catalog, "pg_monitor"))!;
		using(_RoleEditor editor = new(_Provider.Catalog, roles, predefined))
		{
			Assert.That(editor.IsReadOnly, Is.True);
			Assert.That(editor._NameBox.ReadOnly, Is.True);
			Assert.That(editor.GetStatements(), Is.Empty);
		}
	}


	/// <summary>Tests the window "Privileges…": adding a role, the grant option, removing a role.</summary>
	[Test]
	public void PrivilegesEditor()
	{
		PostgreSqlSchemaItem schema = _Open();
		ICatalogItem function = _Child(_Child(schema, "Functions"), "twice");
		string name = PostgreSqlPrivileges.GetSqlName(function), staff = _Prefix + "staff";

		_PrivilegesPage page = _Wait(_PrivilegesPage._CreateAsync(_Provider!.Catalog, string.Empty, function, CancellationToken.None))!;
		using _PrivilegesEditor editor = new(function, page);
		DataGridView grid = page._GrantGrid;

		Assert.That(editor.Title, Is.EqualTo("Privileges: " + function.DisplayName));
		Assert.That(grid.Columns.Cast<DataGridViewColumn>().Select(m => m.HeaderText), Is.EqualTo(new[] { "Role", "EXECUTE", "Grant option" }));
		Assert.That(grid.Rows.Cast<DataGridViewRow>().Select(m => m.Cells[0].Value), Is.EqualTo(new object[] { _Wait(_Provider.Catalog.Items[0].GetPropertiesAsync().AsTask()).Single(m => m.Key == "currentuser").Value!, PostgreSqlPrivileges.PUBLIC }));
		Assert.That(editor.GetStatements(), Is.Empty);

		grid.Rows.RemoveAt(1);
		page._AddButton.PerformClick();
		Assert.That(grid.Rows[1].Cells[0].Value, Is.EqualTo(PostgreSqlPrivileges.PUBLIC));
		grid.Rows[1].Cells[0].Value = staff;
		grid.Rows[1].Cells[2].Value = CheckState.Checked;

		Assert.That(_Apply(editor), Is.EqualTo(new[]
		{
			"REVOKE EXECUTE ON FUNCTION " + name + " FROM PUBLIC",
			"GRANT EXECUTE ON FUNCTION " + name + " TO " + staff + " WITH GRANT OPTION"
		}));
		Assert.That(grid.Rows.Count, Is.EqualTo(2));
		Assert.That(editor.GetStatements(), Is.Empty);

		grid.Rows[1].Cells[2].Value = CheckState.Unchecked;
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "REVOKE GRANT OPTION FOR EXECUTE ON FUNCTION " + name + " FROM " + staff }));
		grid.Rows[1].Selected = true;
		page._RemoveButton.PerformClick();
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "REVOKE EXECUTE ON FUNCTION " + name + " FROM " + staff }));

		page._AddButton.PerformClick();
		grid.Rows[1].Cells[0].Value = grid.Rows[0].Cells[0].Value;
		Assert.That(editor.Error, Does.Contain("more than once"));
		Assert.That(editor.GetStatements(), Is.Empty);
	}


	/// <summary>Tests the window "Privileges…" of a column: the command, the title, the privileges and the statements.</summary>
	[Test]
	public void PrivilegesEditor_Column()
	{
		PostgreSqlSchemaItem schema = _Open();
		PostgreSqlTableItem table = (PostgreSqlTableItem) _Child(_Child(schema, "Tables"), "article");
		ICatalogItem column = _Child(_Child(table, "Columns"), "name");
		string staff = _Prefix + "staff", q = PostgreSqlLanguage.Instance.QuoteIdentifier("name");
		Assert.That(CatalogCommands.GetCommands(column).Select(m => m.Key), Does.Contain("privileges"));

		_PrivilegesPage page = _Wait(_PrivilegesPage._CreateAsync(_Provider!.Catalog, string.Empty, column, CancellationToken.None))!;
		using _PrivilegesEditor editor = new(column, page);
		DataGridView grid = page._GrantGrid;

		Assert.That(editor.Title, Is.EqualTo("Privileges: " + table.DisplayName + ".name"));
		Assert.That(grid.Columns.Cast<DataGridViewColumn>().Select(m => m.HeaderText), Is.EqualTo(new[] { "Role", "SELECT", "INSERT", "UPDATE", "REFERENCES", "Grant option" }));
		Assert.That(grid.Rows.Count, Is.EqualTo(0), "Columns have no default privileges.");

		page._AddButton.PerformClick();
		grid.Rows[0].Cells[0].Value = staff;
		grid.Rows[0].Cells[1].Value = true;
		grid.Rows[0].Cells[3].Value = true;
		Assert.That(_Apply(editor), Is.EqualTo(new[] { "GRANT SELECT (" + q + "), UPDATE (" + q + ") ON TABLE " + table.QualifiedName + " TO " + staff }));
		Assert.That(editor.GetStatements(), Is.Empty);
	}


	/// <summary>Tests the page "Privileges" of the table, view and sequence editors, also with a new name.</summary>
	[Test]
	public void PrivilegesPage_Editors()
	{
		PostgreSqlSchemaItem schema = _Open();
		PostgreSqlTableItem article = (PostgreSqlTableItem) _Child(_Child(schema, "Tables"), "article");
		string staff = _Prefix + "staff";

		PostgreSqlTableDefinition table = _Wait(article.GetTableDefinitionAsync())!;
		using(_TableEditor editor = new(article.Catalog, _Schema, null, [], table))
		{
			editor._SetPrivileges(_Wait(_PrivilegesPage._CreateAsync(article.Catalog, "TABLE", article, CancellationToken.None)));
			Assert.That(editor.Pages.Last().Text, Is.EqualTo("Privileges"));
			_PrivilegesPage page = editor._PrivilegesPage!;

			editor._NameBox.Text = "goods";
			page._AddButton.PerformClick();
			page._GrantGrid.Rows[^1].Cells[0].Value = staff;
			page._GrantGrid.Rows[^1].Cells[2].Value = true;
			Assert.That(_Apply(editor), Is.EqualTo(new[]
			{
				"ALTER TABLE " + _Schema + ".article RENAME TO goods",
				"GRANT SELECT, INSERT ON TABLE " + _Schema + ".goods TO " + staff
			}));
			Assert.That(editor.GetStatements(), Is.Empty);
		}

		ICatalogItem counter = _Child(_Child(schema, "Sequences"), "counter");
		PostgreSqlSequenceDefinition sequence = _Wait(PostgreSqlSequenceDefinition.LoadAsync(_Provider!.Catalog, _Schema, "counter"))!;
		using(_SequenceEditor editor = new(_Provider.Catalog, _Schema, null, [], sequence))
		{
			editor._SetPrivileges(_Wait(_PrivilegesPage._CreateAsync(_Provider.Catalog, "SEQUENCE", counter, CancellationToken.None)));
			_PrivilegesPage page = editor._PrivilegesPage!;
			Assert.That(page._GrantGrid.Columns.Count, Is.EqualTo(5));
			page._AddButton.PerformClick();
			Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "GRANT USAGE ON SEQUENCE " + _Schema + ".counter TO PUBLIC" }));
		}

		using(_SequenceEditor editor = new(_Provider.Catalog, _Schema, null, ["counter"], null))
		{
			editor._SetPrivileges(_Wait(_PrivilegesPage._CreateAsync(_Provider.Catalog, "SEQUENCE", null, CancellationToken.None)));
			_PrivilegesPage page = editor._PrivilegesPage!;
			Assert.That(page._GrantGrid.Rows.Count, Is.Zero);
			page._AddButton.PerformClick();
			page._GrantGrid.Rows[0].Cells[0].Value = staff;
			IReadOnlyList<string> statements = _Apply(editor);
			Assert.That(statements[0], Does.StartWith("CREATE SEQUENCE " + _Schema + ".new_sequence"));
			Assert.That(statements[^1], Is.EqualTo("GRANT USAGE ON SEQUENCE " + _Schema + ".new_sequence TO " + staff));
			Assert.That(page._GrantGrid.Rows.Count, Is.EqualTo(2));
		}
	}
}
