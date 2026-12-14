namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Npgsql;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;



/// <summary>This class tests the PostgreSQL editors of functions, procedures, types and domains, their commands, and the window
///          that sends notifications.</summary>
/// <remarks>The tests with a server run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string.
///          The objects of the tests are in a schema <c>rqoon_t_re_…</c>, which is dropped afterwards.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class PostgreSqlRoutineTypeEditorTests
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

	/// <summary>Schema of the test.</summary>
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


	/// <summary>Closes the provider and drops the schema of the test.</summary>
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

	/// <summary>Opens a provider for the test server and creates the schema of the test, or ignores the test if no server is
	///          configured.</summary>
	/// <returns>Returns the schema.</returns>
	private PostgreSqlSchemaItem _Open()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_ConnectionString = cs!;
		_Schema = "rqoon_t_re_" + Guid.NewGuid().ToString("N")[..8];
		_Query("CREATE SCHEMA " + _Schema);
		_Provider = new() { EnhancedConnectionString = cs! };
		_Wait(_Provider.OpenAsync());
		return (PostgreSqlSchemaItem) _Child(_Child(_Provider.Catalog.Items[0], "Schemas"), _Schema);
	}


	/// <summary>Runs SQL on a connection of its own.</summary>
	/// <param name="sql">SQL.</param>
	/// <returns>Returns the first column of the rows.</returns>
	private List<string> _Query(string sql)
	{
		using NpgsqlConnection connection = new(_ConnectionString);
		connection.Open();
		using NpgsqlCommand cmd = new(sql, connection);
		using NpgsqlDataReader re = cmd.ExecuteReader();

		List<string> rval = [];
		while(re.Read()) { rval.Add(Convert.ToString(re.GetValue(0), System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests where the New, Properties and Send Notification commands are available.</summary>
	[Test]
	public void Commands()
	{
		PostgreSqlSchemaItem schema = _Open();
		_Query("CREATE FUNCTION " + _Schema + ".f() RETURNS integer LANGUAGE sql AS 'SELECT 1'");
		_Query("CREATE TYPE " + _Schema + ".t AS ENUM ('a')");
		_Query("CREATE DOMAIN " + _Schema + ".d AS integer");

		Assert.That(_Keys(_Child(schema, "Functions"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.function" }));
		Assert.That(_Keys(_Child(schema, "Procedures"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.procedure" }));
		Assert.That(_Keys(_Child(schema, "Types"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.type", "new.enum" }));
		Assert.That(_Keys(_Child(schema, "Domains"), CatalogCommandKind.NEW), Is.EqualTo(new[] { "new.domain" }));
		Assert.That(CatalogCommands.GetCommands(schema).Where(m => m.Key is "new.function" or "new.type" or "new.domain"), Has.All.InstanceOf<_EditorCommand>());

		Assert.That(_Keys(_Child(_Child(schema, "Functions"), "f"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.routine" }));
		Assert.That(_Keys(_Child(_Child(schema, "Types"), "t"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.type" }));
		Assert.That(_Keys(_Child(_Child(schema, "Domains"), "d"), CatalogCommandKind.PROPERTIES), Is.EqualTo(new[] { "properties.domain" }));

		ICatalogItem pgCatalog = _Child(_Child(_Provider!.Catalog.Items[0], "Schemas"), "pg_catalog");
		Assert.That(_Keys(_Wait(_Child(pgCatalog, "Functions").GetChildrenAsync().AsTask()).First(m => m.Name == "upper"), CatalogCommandKind.PROPERTIES), Is.Empty, "System routine");
		Assert.That(_Keys(_Provider.Catalog.Items[0], CatalogCommandKind.MONITOR), Does.Contain("notify"));
		Assert.That(_Keys(schema, CatalogCommandKind.MONITOR), Does.Not.Contain("notify"));
	}


	/// <summary>Tests the routine editor: a new function, a change with CREATE OR REPLACE, and a change of the parameters that
	///          creates it again with its privileges.</summary>
	[Test]
	public void RoutineEditor_Function()
	{
		PostgreSqlSchemaItem schema = _Open();
		using _RoutineEditor editor = _Wait(_RoutineEditor._CreateNewAsync(schema, CatalogKind.Function, schema, null, CancellationToken.None));
		Assert.That(editor.Pages.Select(m => m.Text), Is.EqualTo(new[] { "General", "Parameters", "Body", "Privileges" }));
		Assert.That(editor._NameBox.Text, Is.EqualTo("new_function"));
		Assert.That(editor._ParameterGrid.Rows.Count, Is.EqualTo(2));

		editor._NameBox.Text = "plus";
		editor._CommentBox.Text = "Adds";
		IReadOnlyList<string> statements = _Apply(editor);
		Assert.That(statements[0], Does.StartWith("CREATE FUNCTION " + _Schema + ".plus(a integer, b integer)"));
		Assert.That(statements, Has.None.Contains("GRANT").And.None.Contains("REVOKE"), "Default privileges");
		Assert.That(_Query("SELECT " + _Schema + ".plus(2, 3)"), Is.EqualTo(new[] { "5" }));
		Assert.That(editor.GetStatements(), Is.Empty);
		Assert.That(editor.GetResult().SelectName, Is.EqualTo("plus"));

		editor._BodyBox.Text = "BEGIN\r\n    RETURN a + b + 10;\r\nEND;";
		Assert.That(editor._RecreateNote, Is.False);
		Assert.That(_Apply(editor).Single(), Does.StartWith("CREATE OR REPLACE FUNCTION"));
		Assert.That(_Query("SELECT " + _Schema + ".plus(2, 3)"), Is.EqualTo(new[] { "15" }));

		string role = _Schema + "_role";
		_Query("CREATE ROLE " + role);
		try
		{
			_Query("GRANT EXECUTE ON FUNCTION " + _Schema + ".plus(integer, integer) TO " + role);
			using _RoutineEditor edit = _Wait(_RoutineEditor._LoadAsync((PostgreSqlObjectItem) _Child(_Child(schema, "Functions"), "plus"), null, CancellationToken.None));
			edit._ParameterGrid.Rows[1].Cells[2].Value = "bigint";
			Assert.That(edit._RecreateNote, Is.True);
			statements = _Apply(edit);
			Assert.That(statements[0], Is.EqualTo("DROP FUNCTION " + _Schema + ".plus(integer, integer)"));
			Assert.That(statements, Has.Some.EqualTo("GRANT EXECUTE ON FUNCTION " + _Schema + ".plus(integer, bigint) TO " + role));
			Assert.That(_Query("SELECT has_function_privilege('" + role + "', '" + _Schema + ".plus(integer, bigint)', 'EXECUTE')"), Is.EqualTo(new[] { "True" }));
		}
		finally
		{
			_Query("DROP SCHEMA " + _Schema + " CASCADE");
			_Query("DROP ROLE " + role);
		}
	}


	/// <summary>Tests the routine editor for procedures and trigger functions, and that routines in standard SQL are read-only.</summary>
	[Test]
	public void RoutineEditor_ProcedureAndReadOnly()
	{
		PostgreSqlSchemaItem schema = _Open();
		using _RoutineEditor procedure = _Wait(_RoutineEditor._CreateNewAsync(schema, CatalogKind.Procedure, null, null, CancellationToken.None));
		Assert.That(procedure._ReturnsBox.Parent, Is.Null, "Procedures have no result type.");
		Assert.That(_Apply(procedure)[0], Does.StartWith("CREATE PROCEDURE " + _Schema + ".new_procedure(id integer)"));

		using _RoutineEditor trigger = _Wait(_RoutineEditor._CreateNewAsync(schema, PostgreSqlKinds.TriggerFunction, null, null, CancellationToken.None));
		Assert.That(trigger._ReturnsBox.Text, Is.EqualTo("trigger"));
		Assert.That(_Apply(trigger)[0], Does.StartWith("CREATE FUNCTION " + _Schema + ".new_trigger_function()"));

		_Query("CREATE FUNCTION " + _Schema + ".atomic() RETURNS integer LANGUAGE sql RETURN 1");
		using _RoutineEditor atomic = _Wait(_RoutineEditor._LoadAsync((PostgreSqlObjectItem) _Child(_Child(schema, "Functions"), "atomic"), null, CancellationToken.None));
		Assert.That((atomic.IsReadOnly, atomic._NameBox.ReadOnly, atomic._BodyBox.ReadOnly), Is.EqualTo((true, true, true)));
		Assert.That(atomic.GetStatements(), Is.Empty);
	}


	/// <summary>Tests the routine editor with input errors.</summary>
	[Test]
	public void RoutineEditor_Errors()
	{
		PostgreSqlSchemaItem schema = _Open();
		using _RoutineEditor editor = _Wait(_RoutineEditor._CreateNewAsync(schema, CatalogKind.Function, null, null, CancellationToken.None));
		editor._ReturnsBox.Text = string.Empty;
		Assert.That(editor.Error, Is.Not.Null);
		editor._ReturnsBox.Text = "integer";
		editor._ParameterGrid.Rows[1].Cells[1].Value = "a";
		Assert.That(editor.Error, Does.Contain("a"));
		Assert.That(editor.GetStatements(), Is.Empty);
	}


	/// <summary>Tests the type editor with composite types and enums.</summary>
	[Test]
	public void TypeEditor_CompositeAndEnum()
	{
		PostgreSqlSchemaItem schema = _Open();
		using _TypeEditor composite = _Wait(_TypeEditor._CreateEditorAsync(schema, PostgreSqlTypeDefinition.COMPOSITE, schema, null, CancellationToken.None));
		Assert.That(composite.Pages.Select(m => m.Text), Is.EqualTo(new[] { "General", "Attributes", "Privileges" }));
		Assert.That(composite._MemberGrid.Rows.Count, Is.EqualTo(0), "A new type starts without attributes.");
		composite._NameBox.Text = "point2";
		composite._MemberGrid.Rows.Add("id", "integer");
		composite._MemberGrid.Rows.Add("name", "text");
		Assert.That(_Apply(composite)[0], Is.EqualTo("CREATE TYPE " + _Schema + ".point2 AS (\n    id integer,\n    name text\n)"));
		composite._MemberGrid.Rows[0].Cells[0].Value = "key";
		composite._MemberGrid.Rows.Add("x", "double precision");
		Assert.That(_Apply(composite), Is.EqualTo(new[] { "ALTER TYPE " + _Schema + ".point2 RENAME ATTRIBUTE id TO \"key\"",
														  "ALTER TYPE " + _Schema + ".point2 ADD ATTRIBUTE x double precision" }).Or.EqualTo(
												 new[] { "ALTER TYPE " + _Schema + ".point2 RENAME ATTRIBUTE id TO key",
														 "ALTER TYPE " + _Schema + ".point2 ADD ATTRIBUTE x double precision" }));
		Assert.That(composite._MemberGrid.Rows.Cast<DataGridViewRow>().Select(m => m.Tag), Is.EqualTo(new[] { "key", "name", "x" }));

		using _TypeEditor enumEditor = _Wait(_TypeEditor._CreateEditorAsync(schema, PostgreSqlTypeDefinition.ENUM, null, null, CancellationToken.None));
		Assert.That(enumEditor.Pages.Select(m => m.Text), Is.EqualTo(new[] { "General", "Values", "Privileges" }));
		Assert.That(enumEditor._MemberGrid.Rows.Count, Is.EqualTo(0), "A new enum starts without values.");
		foreach(string i in new[] { "one", "two", "three" }) { enumEditor._MemberGrid.Rows.Add(i); }
		Assert.That(_Apply(enumEditor)[0], Is.EqualTo("CREATE TYPE " + _Schema + ".new_enum AS ENUM ('one', 'two', 'three')"));

		using _TypeEditor edit = _Wait(_TypeEditor._LoadAsync((PostgreSqlObjectItem) _Child(_Child(schema, "Types"), "new_enum"), CancellationToken.None));
		edit._MemberGrid.Rows.RemoveAt(0);
		Assert.That(edit.Error, Is.Not.Null, "Values cannot be removed.");
		edit._MemberGrid.Rows.Insert(0, "one");
		edit._MemberGrid.Rows[0].Tag = "one";
		edit._MemberGrid.Rows.Insert(1, "one_and_a_half");
		Assert.That(_Apply(edit), Is.EqualTo(new[] { "ALTER TYPE " + _Schema + ".new_enum ADD VALUE 'one_and_a_half' AFTER 'one'" }));
		Assert.That(_Query("SELECT array_to_string(enum_range(NULL::" + _Schema + ".new_enum), ',')"), Is.EqualTo(new[] { "one,one_and_a_half,two,three" }));
	}


	/// <summary>Tests the domain editor.</summary>
	[Test]
	public void DomainEditor_CreateAndEdit()
	{
		PostgreSqlSchemaItem schema = _Open();
		using _DomainEditor editor = _Wait(_DomainEditor._CreateEditorAsync(schema, schema, CancellationToken.None));
		Assert.That(editor.Pages.Select(m => m.Text), Is.EqualTo(new[] { "General", "Checks", "Privileges" }));
		editor._NameBox.Text = "percent";
		editor._TypeBox.Text = "numeric(5,2)";
		editor._DefaultBox.Text = "0";
		editor._NotNullBox.Checked = true;
		editor._CheckGrid.Rows.Add("percent_range", "VALUE BETWEEN 0 AND 100");
		Assert.That(_Apply(editor)[0], Is.EqualTo("CREATE DOMAIN " + _Schema + ".percent AS numeric(5,2)\n    DEFAULT 0\n    NOT NULL\n" +
												  "    CONSTRAINT percent_range CHECK (VALUE BETWEEN 0 AND 100)"));
		Assert.That(editor._TypeBox.Enabled, Is.False, "The base type cannot change.");
		Assert.That(editor.GetStatements(), Is.Empty);

		editor._NotNullBox.Checked = false;
		editor._CheckGrid.Rows[0].Cells[0].Value = "range_check";
		Assert.That(_Apply(editor), Is.EqualTo(new[] { "ALTER DOMAIN " + _Schema + ".percent DROP NOT NULL",
													   "ALTER DOMAIN " + _Schema + ".percent RENAME CONSTRAINT percent_range TO range_check" }));

		using _DomainEditor edit = _Wait(_DomainEditor._LoadAsync((PostgreSqlObjectItem) _Child(_Child(schema, "Domains"), "percent"), CancellationToken.None));
		Assert.That((edit._TypeBox.Text, edit._DefaultBox.Text, edit._NotNullBox.Checked), Is.EqualTo(("numeric(5,2)", "0", false)));
		Assert.That(edit._CheckGrid.Rows[0].Cells[0].Value, Is.EqualTo("range_check"));
	}


	/// <summary>Tests the window that sends notifications, and that the connection of a SQL window receives them.</summary>
	[Test]
	public void NotifyEditor()
	{
		Assert.That(_NotifyEditor._GetStatement("Orders", "it's"), Is.EqualTo("NOTIFY orders, 'it''s'"));
		Assert.That(_NotifyEditor._GetStatement("my channel", string.Empty), Is.EqualTo("NOTIFY \"my channel\""));

		_Open();
		string? received = null;
		_Provider!.MessageReceived += (s, e) => received = e.Message.Text;
		SqlRun run = new("LISTEN rqoon_t_re_channel");
		_Wait(run.CollectAsync(_Provider.Descriptor.CreateInterpreter(_Provider).ExecuteAsync(run.Script)));

		using _NotifyEditor editor = new(_Provider.Catalog);
		Assert.That(editor.Error, Is.Not.Null, "Channel");
		editor._ChannelBox.Text = "rqoon_t_re_channel";
		editor._PayloadBox.Text = "4711";
		Assert.That(_Apply(editor), Is.EqualTo(new[] { "NOTIFY rqoon_t_re_channel, '4711'" }));
		Assert.That(editor._SentCount, Is.EqualTo(1));
		editor._PayloadBox.Text = new string('x', 8000);
		Assert.That(editor.Error, Is.Not.Null, "Payload");

		DateTime end = DateTime.Now.AddSeconds(10);
		while((received is null) && (DateTime.Now < end)) { Thread.Sleep(50); }
		Assert.That(received, Does.StartWith("NOTIFY rqoon_t_re_channel: \"4711\" (PID "));
	}


	/// <summary>Tests that the result view shows messages outside a run in the output and the log.</summary>
	[Test]
	public void ResultView_ShowMessage()
	{
		using SqlResultView view = new();
		view.ShowMessage(new SqlMessage(null, SqlMessageSeverity.INFO, "NOTIFY orders: \"1\" (PID 7)"));
		view.ShowMessage(new SqlMessage(null, SqlMessageSeverity.INFO, "NOTIFY orders (PID 7)"));
		Assert.That(view.OutputText, Does.Contain("NOTIFY orders: \"1\" (PID 7)").And.Contain("NOTIFY orders (PID 7)"));
	}
}
