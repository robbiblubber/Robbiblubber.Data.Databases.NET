namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Oracle;
using Robbiblubber.Data.Databases.Oracle.Controls;



/// <summary>This class tests the default schema of Oracle connections: the setting <see cref="OracleProvider.Schema"/>,
///          <see cref="OracleProvider.ChangeSchemaAsync"/>, <see cref="OracleProvider.CurrentSchema"/>, the flag of the current
///          schema in the catalog and "Set as Default Schema…".</summary>
/// <remarks>The tests that need a database run only if the environment variable <c>RQOON_TEST_ORACLE</c> holds an ODP.NET
///          connection string. They switch the session to the schema <c>SYSTEM</c>, which needs no privileges, and create no
///          objects.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class OracleDefaultSchemaTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test database.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_ORACLE";

	/// <summary>Schema the tests switch to.</summary>
	private const string _OTHER = "SYSTEM";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider of the test, NULL before it is opened.</summary>
	private OracleProvider? _Provider = null;

	/// <summary>Session user of the test database.</summary>
	private string _User = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the Oracle provider and its commands.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new OracleProviderDescriptor());
		CatalogCommands.Discover(typeof(OracleVisuals).Assembly);
	}


	/// <summary>Closes the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			_Wait(_Provider.DisposeAsync().AsTask());
		}
		finally { _Provider = null; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Waits for a task while the messages of the thread are processed.</summary>
	/// <param name="task">Task.</param>
	private static void _Wait(Task task)
	{
		DateTime end = DateTime.Now.AddSeconds(30);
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


	/// <summary>Gets the keys of the commands of a kind.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns the keys.</returns>
	private static string[] _Keys(ICatalogItem item, CatalogCommandKind kind)
	{
		return CatalogCommands.GetCommands(item).Where(m => m.Kind == kind).Select(m => m.Key).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the connection string of the test database, or ignores the test if none is configured.</summary>
	/// <returns>Returns the connection string.</returns>
	private static string _ConnectionString()
	{
		string? rval = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(rval)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test database."); }
		return rval!;
	}


	/// <summary>Opens a provider for the test database.</summary>
	/// <param name="schema">Setting <see cref="OracleProvider.Schema"/>.</param>
	/// <param name="messages">Receives the messages of the provider, NULL to ignore them.</param>
	private void _Open(string schema = "", List<SqlMessage>? messages = null)
	{
		_Provider = new() { EnhancedConnectionString = _ConnectionString(), Schema = schema };
		if(messages is not null) { _Provider.MessageReceived += (m, n) => messages.Add(n.Message); }
		_Wait(_Provider.OpenAsync());
		_User = _Execute("SELECT USER FROM DUAL").Tables.Single().Rows.Single()[0]!.ToString()!;
	}


	/// <summary>Executes a script with an interpreter of the provider, as a tab does, and fails on errors.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run.</returns>
	private SqlRun _Execute(string script)
	{
		SqlRun rval = new(script);
		_Wait(rval.CollectAsync(_Provider!.CreateInterpreter().ExecuteAsync(script)));
		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}


	/// <summary>Gets the schemas of the database, loaded again.</summary>
	/// <returns>Returns the schemas.</returns>
	private IReadOnlyList<ICatalogItem> _Schemas()
	{
		ICatalogItem server = _Provider!.Catalog.Items[0];
		server.Invalidate();
		return _Wait(server.GetChildrenAsync().AsTask());
	}


	/// <summary>Gets the names of the schemas with the flag <see cref="CatalogItemFlag.CURRENT"/>.</summary>
	/// <returns>Returns the names.</returns>
	private string[] _CurrentSchemas()
	{
		return _Schemas().Where(m => m.Flags.HasFlag(CatalogItemFlag.CURRENT)).Select(m => m.Name).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests how schema names are written in the setting, read from it and set in a session.</summary>
	[Test]
	public void Schema_Names()
	{
		Assert.That(OracleProvider._GetSchemaSetting("HR"), Is.EqualTo("HR"));
		Assert.That(OracleProvider._GetSchemaSetting("APP$1#"), Is.EqualTo("APP$1#"));
		Assert.That(OracleProvider._GetSchemaSetting("Mixed"), Is.EqualTo("\"Mixed\""));
		Assert.That(OracleProvider._GetSchemaSetting("A\"B"), Is.EqualTo("\"A\"\"B\""));

		Assert.That(OracleProvider._GetSchemaName("hr"), Is.EqualTo("HR"), "Plain names are folded to upper case.");
		Assert.That(OracleProvider._GetSchemaName(" HR "), Is.EqualTo("HR"));
		Assert.That(OracleProvider._GetSchemaName("\"Mixed\""), Is.EqualTo("Mixed"));
		Assert.That(OracleProvider._GetSchemaName("\"A\"\"B\""), Is.EqualTo("A\"B"));

		Assert.That(OracleProvider._GetSchemaStatement("HR"), Is.EqualTo("ALTER SESSION SET CURRENT_SCHEMA = HR"));
		Assert.That(OracleProvider._GetSchemaStatement("Mixed"), Is.EqualTo("ALTER SESSION SET CURRENT_SCHEMA = \"Mixed\""));
	}


	/// <summary>Tests that a closed provider only takes the schema into its settings, not into the connection string.</summary>
	[Test]
	public void ChangeSchema_Closed()
	{
		OracleProvider p = new() { EnhancedConnectionString = "User Id=u;Password=p;Data Source=db" };
		_Wait(p.ChangeSchemaAsync("Mixed"));
		Assert.That(p.Schema, Is.EqualTo("\"Mixed\""));
		Assert.That(p.EnhancedConnectionString, Does.Not.Contain("Mixed"), "The schema is a setting of the session.");
		Assert.That(p.CurrentSchema, Is.Null);

		_Wait(p.ChangeSchemaAsync("HR"));
		Assert.That(p.Schema, Is.EqualTo("HR"));

		_Wait(p.ChangeSchemaAsync(string.Empty));
		Assert.That(p.Schema, Is.Empty, "An empty name returns to the schema of the user.");
	}


	/// <summary>Tests changing the default schema of an open provider: the session, the catalog connection and the flag of the
	///          current schema follow; the schema of the user stays in the list; an empty name returns to it.</summary>
	[Test]
	public void ChangeSchema_Open()
	{
		_Open();
		Assert.That(_Provider!.CurrentSchema, Is.EqualTo(_User));
		Assert.That(_CurrentSchemas(), Is.EqualTo(new[] { _User }));

		_Wait(_Provider.ChangeSchemaAsync(_OTHER));
		Assert.That(_Provider.Schema, Is.EqualTo(_OTHER));
		Assert.That(_Provider.CurrentSchema, Is.EqualTo(_OTHER));
		Assert.That(_Execute("SELECT SYS_CONTEXT('USERENV', 'CURRENT_SCHEMA') FROM DUAL").Tables.Single().Rows.Single()[0], Is.EqualTo(_OTHER));
		Assert.That(_Wait(((OracleCatalog) _Provider.Catalog).GetCurrentSchemaAsync()), Is.EqualTo(_OTHER), "The catalog connection follows.");

		IReadOnlyList<ICatalogItem> schemas = _Schemas();
		Assert.That(schemas.Where(m => m.Flags.HasFlag(CatalogItemFlag.CURRENT)).Select(m => m.Name), Is.EqualTo(new[] { _OTHER }));
		Assert.That(schemas.Any(m => m.Name == _User), Is.True, "The schema of the user is still listed.");

		_Wait(_Provider.ChangeSchemaAsync(string.Empty));
		Assert.That(_Provider.Schema, Is.Empty);
		Assert.That(_Provider.CurrentSchema, Is.EqualTo(_User));
		Assert.That(_CurrentSchemas(), Is.EqualTo(new[] { _User }));
	}


	/// <summary>Tests that a schema the server rejects keeps the settings and the current schema.</summary>
	[Test]
	public void ChangeSchema_Rejected()
	{
		_Open();
		Assert.That(() => _Wait(_Provider!.ChangeSchemaAsync("RQ_MISSING_" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant())), Throws.Exception);
		Assert.That(_Provider!.Schema, Is.Empty);
		Assert.That(_Provider.CurrentSchema, Is.EqualTo(_User));
	}


	/// <summary>Tests that the provider follows <c>ALTER SESSION SET CURRENT_SCHEMA</c> in a tab.</summary>
	[Test]
	public void CurrentSchema_FollowsStatements()
	{
		_Open();
		_Execute("ALTER SESSION SET CURRENT_SCHEMA = " + _OTHER);
		Assert.That(_Provider!.CurrentSchema, Is.EqualTo(_OTHER));

		_Execute("alter session set current_schema = " + _User);
		Assert.That(_Provider.CurrentSchema, Is.EqualTo(_User));

		_Wait(_Provider.CloseAsync());
		Assert.That(_Provider.CurrentSchema, Is.Null);
	}


	/// <summary>Tests opening with the setting: the session starts in the schema; a schema that does not exist only raises a
	///          warning.</summary>
	[Test]
	public void Schema_Setting()
	{
		_Open(_OTHER.ToLowerInvariant());
		Assert.That(_Provider!.CurrentSchema, Is.EqualTo(_OTHER));
		Assert.That(_CurrentSchemas(), Is.EqualTo(new[] { _OTHER }));
		_Wait(_Provider.DisposeAsync().AsTask());

		List<SqlMessage> messages = [];
		_Open("RQ_MISSING_SCHEMA", messages);
		Assert.That(_Provider.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(_Provider.CurrentSchema, Is.EqualTo(_User));
		Assert.That(messages.Where(m => m.Severity == SqlMessageSeverity.WARNING).Select(m => m.Text), Has.One.Contains("RQ_MISSING_SCHEMA"));
	}


	/// <summary>Tests where "Set as Default Schema…" is offered and runs it with the save option.</summary>
	[Test]
	public void SetDefaultSchemaEditor_Run()
	{
		_Open();
		IReadOnlyList<ICatalogItem> schemas = _Schemas();
		ICatalogItem other = schemas.Single(m => m.Name == _OTHER);
		Assert.That(_Keys(other, CatalogCommandKind.CONNECTION), Does.Contain("setdefaultschema"));
		Assert.That(_Keys(schemas.Single(m => m.Name == _User), CatalogCommandKind.CONNECTION), Does.Not.Contain("setdefaultschema"), "Not for the current schema.");
		Assert.That(_Keys(schemas.Single(m => m.Name == OracleSchemaItem.PUBLIC), CatalogCommandKind.CONNECTION), Does.Not.Contain("setdefaultschema"), "Not for PUBLIC.");

		List<bool> calls = [];
		CatalogCommandContext context = new(other, null)
		{
			CanSaveConnection = true,
			ConfigureConnections = async (change, save, cancellationToken) =>
			{
				calls.Add(save);
				await change(_Provider!, cancellationToken);
			}
		};

		using(_SetDefaultSchemaEditor editor = new((OracleSchemaItem) other, context))
		using(CatalogTaskDialog dialog = new(editor, context))
		{
			Assert.That(editor.Title, Is.EqualTo("Set Default Schema: " + _OTHER));
			Assert.That(editor.AcceptText, Is.EqualTo("&Set"));
			Assert.That(editor.Error, Is.Null);
			Assert.That(editor._SaveCheckBox.Enabled, Is.True);
			editor._SaveCheckBox.Checked = true;

			Assert.That(_Wait(dialog._RunForTest()), Is.True);
			Assert.That(editor.GetResult().Changed, Is.True);
		}
		Assert.That(calls, Is.EqualTo(new[] { true }));
		Assert.That(_Provider!.CurrentSchema, Is.EqualTo(_OTHER));
		Assert.That(_CurrentSchemas(), Is.EqualTo(new[] { _OTHER }));
	}
}
