namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Npgsql;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;



/// <summary>This class tests the window "Statistics…" (<see cref="_StatisticsWindow"/>), the grant wizard
///          (<see cref="_GrantWizardEditor"/>), their commands and the templates of casts and languages.</summary>
/// <remarks>The tests with a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string of a
///          superuser. The objects of the tests are in a schema <c>rqoon_t_ae_…</c> and use roles of the same name, which are
///          dropped afterwards.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class PostgreSqlAdminToolsEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider of the test, NULL before it is opened.</summary>
	private PostgreSqlProvider? _Provider = null;

	/// <summary>Connection string of the test server.</summary>
	private string _ConnectionString = string.Empty;

	/// <summary>Schema of the test, also the prefix of its roles.</summary>
	private string _Schema = string.Empty;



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


	/// <summary>Closes the provider and drops the schema and the roles of the test.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			_Wait(_Provider.DisposeAsync().AsTask());
		}
		finally
		{
			_Provider = null;
			_Query("DROP SCHEMA IF EXISTS " + _Schema + " CASCADE");
			foreach(string i in _Query("SELECT quote_ident(rolname) FROM pg_roles WHERE rolname LIKE '" + _Schema + "%'"))
			{
				_Query("DROP OWNED BY " + i);
				_Query("DROP ROLE " + i);
			}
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


	/// <summary>Gets a child of an item, loaded again.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the child.</returns>
	private static ICatalogItem _Child(ICatalogItem item, string name)
	{
		if(item is CatalogFolder folder) { folder.Invalidate(); }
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


	/// <summary>Gets the template of a New command.</summary>
	/// <param name="item">Item.</param>
	/// <param name="key">Key of the command.</param>
	/// <returns>Returns the script that the command opens.</returns>
	private static string _Template(ICatalogItem item, string key)
	{
		List<string> opened = [];
		CatalogCommandContext context = new(item, null) { OpenScript = opened.Add };
		_Wait(CatalogCommands.GetCommands(item).Single(m => m.Key == key).ExecuteAsync(context));
		return opened.Single();
	}


	/// <summary>Gets the row of an object in the grant wizard.</summary>
	/// <param name="editor">Editor.</param>
	/// <param name="name">Name of the object.</param>
	/// <returns>Returns the row.</returns>
	private static DataGridViewRow _Row(_GrantWizardEditor editor, string name)
	{
		return editor._Objects.Rows.Cast<DataGridViewRow>().Single(m => ((PostgreSqlGrantObject) m.Tag!).Name == name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test server and creates the schema of the test, or ignores the test if no server is
	///          configured.</summary>
	/// <param name="sql">SQL that creates the objects of the test; <c>{s}</c> is replaced with the schema.</param>
	/// <returns>Returns the schema.</returns>
	private PostgreSqlSchemaItem _Open(string sql = "")
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_ConnectionString = cs!;
		_Schema = "rqoon_t_ae_" + Guid.NewGuid().ToString("N")[..8];
		_Query("CREATE SCHEMA " + _Schema + "; " + sql.Replace("{s}", _Schema));

		_Provider = new() { EnhancedConnectionString = cs! };
		_Wait(_Provider.OpenAsync());
		return (PostgreSqlSchemaItem) _Child(_Child(_Provider.Catalog.Items[0], "Schemas"), _Schema);
	}


	/// <summary>Runs SQL on a connection of its own.</summary>
	/// <param name="sql">SQL.</param>
	/// <returns>Returns the first column of the rows of the last statement.</returns>
	private List<string> _Query(string sql)
	{
		using NpgsqlConnection connection = new(_ConnectionString);
		connection.Open();
		using NpgsqlCommand cmd = new(sql, connection);
		using NpgsqlDataReader re = cmd.ExecuteReader();

		List<string> rval = [];
		do
		{
			rval.Clear();
			while(re.Read()) { rval.Add(Convert.ToString(re.GetValue(0), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty); }
		}
		while(re.NextResult());
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests where "Statistics…", "Grant Wizard…" and the New commands of casts and languages are available.</summary>
	[Test]
	public void Commands()
	{
		PostgreSqlSchemaItem schema = _Open();
		ICatalogItem database = _Provider!.Catalog.Items[0];
		ICatalogItem system = _Child(_Child(database, "Schemas"), "pg_catalog");

		Assert.That(_Keys(database, CatalogCommandKind.MONITOR), Is.EqualTo(new[] { "activity", "statistics", "notify" }));
		Assert.That(_Keys(schema, CatalogCommandKind.MONITOR), Is.EqualTo(new[] { "statistics" }));
		Assert.That(_Keys(system, CatalogCommandKind.MONITOR), Is.Empty);

		Assert.That(_Keys(schema, CatalogCommandKind.PRIVILEGES), Does.Contain("grantwizard"));
		foreach(string i in new[] { "Tables", "Views", "Materialized Views", "Foreign Tables", "Sequences", "Functions", "Trigger Functions", "Procedures" })
		{
			Assert.That(_Keys(_Child(schema, i), CatalogCommandKind.PRIVILEGES), Is.EqualTo(new[] { "grantwizard" }), i);
		}
		Assert.That(_Keys(_Child(schema, "Types"), CatalogCommandKind.PRIVILEGES), Is.Empty);
		Assert.That(_Keys(database, CatalogCommandKind.PRIVILEGES), Does.Not.Contain("grantwizard"));
		Assert.That(_Keys(system, CatalogCommandKind.PRIVILEGES), Is.Empty);
		Assert.That(_Keys(_Child(system, "Tables"), CatalogCommandKind.PRIVILEGES), Is.Empty);

		Assert.That(_Keys(database, CatalogCommandKind.NEW), Does.Contain("new.cast").And.Contain("new.language"));
		Assert.That(_Keys(_Child(database, "Casts"), CatalogCommandKind.NEW), Does.Contain("new.cast").And.Not.Contain("new.language"));
		Assert.That(_Keys(_Child(database, "Languages"), CatalogCommandKind.NEW), Does.Contain("new.language").And.Not.Contain("new.cast"));
		Assert.That(_Keys(schema, CatalogCommandKind.NEW), Does.Not.Contain("new.cast"));
		Assert.That(_Template(database, "new.cast"), Does.Contain("CREATE CAST (source_type AS target_type)"));
		Assert.That(_Template(database, "new.language"), Does.Contain("CREATE EXTENSION IF NOT EXISTS plperl;"));
	}


	/// <summary>Tests the window "Statistics…" of a schema: lists, problems, Vacuum Analyze and the DROP of an unused index.</summary>
	[Test]
	public void StatisticsWindow()
	{
		PostgreSqlSchemaItem schema = _Open("CREATE TABLE {s}.big (id int PRIMARY KEY, note text); CREATE INDEX big_note ON {s}.big (note); CREATE TABLE {s}.small (id int); " +
											"INSERT INTO {s}.big SELECT i, 'x' FROM generate_series(1, 1000) i; DELETE FROM {s}.big WHERE id > 400; " +
											"SELECT pg_stat_force_next_flush()");

		using Form owner = new() { StartPosition = FormStartPosition.Manual, Location = new(-20000, -20000), ShowInTaskbar = false };
		owner.Show();
		List<string> copied = [];
		CatalogCommandContext context = new(schema, owner) { CopyToEditor = copied.Add };

		_StatisticsWindow w = _StatisticsWindow._Show(schema, context);
		try
		{
			w._ShowMessages = false;
			w._Problems.Checked = false;
			Assert.That(_Wait(w._RefreshAsync()), Is.True);
			Assert.That(w.Text, Is.EqualTo("Statistics: " + _Schema));
			Assert.That(w._Snapshot!.Schema, Is.EqualTo(_Schema));
			Assert.That(w._Tables.Rows.Count, Is.EqualTo(2));
			Assert.That(w._Indexes.Rows.Count, Is.EqualTo(2));
			Assert.That(w._Status, Does.Contain("1 tables need a vacuum, 1 indexes never used"));
			Assert.That(((PostgreSqlTableStatistics) w._Tables.Rows[0].Tag!).Name, Is.EqualTo("big"));
			Assert.That(w._Tables.Rows[0].DefaultCellStyle.ForeColor, Is.Not.EqualTo(Color.Empty), "Needs a vacuum");
			Assert.That(w._Tables.Rows[1].DefaultCellStyle.ForeColor, Is.EqualTo(Color.Empty));

			w._Problems.Checked = true;
			Assert.That(w._Tables.Rows.Count, Is.EqualTo(1));
			Assert.That(w._Indexes.Rows.Count, Is.EqualTo(1));
			Assert.That(((PostgreSqlIndexStatistics) w._Indexes.Rows[0].Tag!).Name, Is.EqualTo("big_note"));
			w._Indexes.CurrentCell = w._Indexes.Rows[0].Cells[0];
			Assert.That(w._GetDropStatement(), Is.EqualTo("DROP INDEX CONCURRENTLY " + _Schema + ".big_note;\n"));

			w._Problems.Checked = false;
			w._Indexes.CurrentCell = w._Indexes.Rows.Cast<DataGridViewRow>().Single(m => ((PostgreSqlIndexStatistics) m.Tag!).Name == "big_pkey").Cells[0];
			Assert.That(w._GetDropStatement(), Is.Null, "The index of the primary key is not dropped on its own.");

			w._Tables.CurrentCell = w._Tables.Rows[0].Cells[0];
			Assert.That(_Wait(w._VacuumAsync()), Is.True);
			Assert.That(((PostgreSqlTableStatistics) w._Tables.CurrentRow!.Tag!).Name, Is.EqualTo("big"), "The selection is kept.");
			Assert.That(((PostgreSqlTableStatistics) w._Tables.CurrentRow!.Tag!).NeedsVacuum, Is.False);
			Assert.That(((PostgreSqlTableStatistics) w._Tables.CurrentRow!.Tag!).LastVacuum, Is.Not.Null);
		}
		finally
		{
			w.Close();
			w.Dispose();
		}
	}


	/// <summary>Tests the grant wizard: selection from a folder, the privileges of the selected object types, errors, statements and
	///          applying them.</summary>
	[Test]
	public void GrantWizard()
	{
		PostgreSqlSchemaItem schema = _Open("CREATE ROLE {s}_reader; CREATE TABLE {s}.a (id int); CREATE VIEW {s}.v AS SELECT 1 AS x; CREATE SEQUENCE {s}.seq; " +
											"CREATE FUNCTION {s}.f() RETURNS int LANGUAGE sql RETURN 1");
		string reader = (_Schema + "_reader");

		PostgreSqlGrantWizard wizard = _Wait(PostgreSqlGrantWizard.LoadAsync(schema.Catalog, _Schema));
		using _GrantWizardEditor editor = new(schema.Catalog, wizard, CatalogKind.View);
		Assert.That(editor.Title, Is.EqualTo("Grant Wizard: " + _Schema));
		Assert.That(editor.Pages.Select(m => m.Text), Is.EqualTo(new[] { "Objects", "Privileges" }));
		Assert.That(editor._Objects.Rows.Count, Is.EqualTo(4));
		Assert.That(editor._Objects.Rows.Cast<DataGridViewRow>().Where(m => m.Cells[0].Value is true).Select(m => ((PostgreSqlGrantObject) m.Tag!).Name), Is.EqualTo(new[] { "v" }));
		Assert.That(_Row(editor, "v").Cells[1].Value, Is.EqualTo(CatalogKind.View.Text));
		Assert.That((editor._IsEnabled("TABLE"), editor._IsEnabled("SEQUENCE"), editor._IsEnabled("FUNCTION")), Is.EqualTo((true, false, false)));
		Assert.That(editor.Error, Is.EqualTo("Select at least one role."));

		editor._Roles.SetItemChecked(editor._Roles.Items.IndexOf(reader), true);
		Assert.That(editor.Error, Is.EqualTo("Select at least one privilege for the selected objects."));
		editor._GetPrivilegeBox("TABLE", "SELECT").Checked = true;
		Assert.That(editor.Error, Is.Null);
		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "GRANT SELECT ON TABLE " + _Schema + ".v TO " + reader }));

		_Row(editor, "a").Cells[0].Value = true;
		_Row(editor, "f()").Cells[0].Value = true;
		Assert.That(editor._IsEnabled("FUNCTION"), Is.True);
		editor._GetPrivilegeBox("FUNCTION", "EXECUTE").Checked = true;
		editor._GrantOption.Checked = true;
		Assert.That(editor._GrantOption.Text, Is.EqualTo("With &grant option"));
		IReadOnlyList<string> statements = editor.GetStatements();
		Assert.That(statements, Is.EqualTo(new[] { "GRANT SELECT ON TABLE " + _Schema + ".a, " + _Schema + ".v TO " + reader + " WITH GRANT OPTION",
												  "GRANT EXECUTE ON FUNCTION " + _Schema + ".f() TO " + reader + " WITH GRANT OPTION" }));
		_Wait(editor.ApplyAsync(statements, CancellationToken.None));
		editor.Applied();
		Assert.That(editor._AppliedCount, Is.EqualTo(1));
		Assert.That(_Query("SELECT has_table_privilege('" + reader + "', '" + _Schema + ".a', 'SELECT WITH GRANT OPTION')"), Is.EqualTo(new[] { "True" }));

		editor._Roles.SetItemChecked(0, true);
		Assert.That(editor.Error, Is.EqualTo("Grant options can only be granted to roles, not to PUBLIC."));
		editor._Roles.SetItemChecked(0, false);

		editor._Action.SelectedIndex = 1;
		Assert.That(editor._GrantOption.Text, Is.EqualTo("Only the &grant option"));
		editor._GrantOption.Checked = false;
		statements = editor.GetStatements();
		Assert.That(statements[0], Is.EqualTo("REVOKE SELECT ON TABLE " + _Schema + ".a, " + _Schema + ".v FROM " + reader));
		_Wait(editor.ApplyAsync(statements, CancellationToken.None));
		Assert.That(_Query("SELECT has_table_privilege('" + reader + "', '" + _Schema + ".a', 'SELECT')"), Is.EqualTo(new[] { "False" }));
		Assert.That(editor.GetResult(), Is.EqualTo(CatalogCommandResult.None));
	}
}
