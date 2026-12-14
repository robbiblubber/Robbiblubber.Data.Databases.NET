namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;



/// <summary>This class tests the explorer commands of the PostgreSQL provider: the templates for new objects.</summary>
/// <remarks>The tests run only if the environment variable <c>RQOON_TEST_POSTGRESQL</c> holds a connection string (see
///          <see cref="PostgreSqlTests"/>); otherwise they are ignored. Each test works in a schema of its own, which is dropped
///          afterwards.</remarks>
[TestFixture]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class PostgreSqlCommandTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_POSTGRESQL";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keys of the templates of schema objects; functions, procedures, types and domains have editors.</summary>
	private static readonly string[] _SchemaTemplates = ["new.foreigntable", "new.aggregate", "new.collation", "new.operator"];

	/// <summary>Keys of the templates that can be executed without other objects.</summary>
	private static readonly string[] _ExecutableTemplates = ["new.aggregate", "new.operator"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider, NULL if no test server is configured.</summary>
	private PostgreSqlProvider? _Provider = null;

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


	/// <summary>Drops the schema of the test and closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		if(_Provider is null) { return; }

		try
		{
			await _ExecuteAsync("DROP SCHEMA IF EXISTS " + _Schema + " CASCADE");
		}
		finally
		{
			await _Provider.DisposeAsync();
			_Provider = null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and fails on errors.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns a task.</returns>
	private async Task _ExecuteAsync(string script)
	{
		SqlRun run = new(script);
		await run.CollectAsync(_Provider!.Descriptor.CreateInterpreter(_Provider).ExecuteAsync(script));
		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty, script);
	}


	/// <summary>Opens a provider for the test server with a new schema, or ignores the test if no server is configured.</summary>
	/// <returns>Returns the item of the schema.</returns>
	private async Task<ICatalogItem> _OpenAsync()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		_Schema = "rqoon_test_" + Guid.NewGuid().ToString("N")[..12];
		_Provider = new() { EnhancedConnectionString = cs };
		await _Provider.OpenAsync();
		await _ExecuteAsync("CREATE SCHEMA " + _Schema);

		ICatalogItem schemas = (await _Provider.Catalog.Items[0].GetChildrenAsync()).Single(m => m.Name == "Schemas");
		return (await schemas.GetChildrenAsync()).Single(m => m.Name == _Schema);
	}


	/// <summary>Gets the keys of the templates that are available for an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the keys.</returns>
	private static string[] _Templates(ICatalogItem item)
	{
		return CatalogCommands.GetCommands(item).Where(m => m.Kind == CatalogCommandKind.NEW).Select(m => m.Key).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests where the templates are available.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Templates_Availability()
	{
		ICatalogItem schema = await _OpenAsync();
		ICatalogItem db = _Provider!.Catalog.Items[0];

		Assert.That(_Templates(schema), Is.EquivalentTo(_SchemaTemplates.Concat(["new.table", "new.view", "new.mview", "new.sequence", "new.function", "new.triggerfunction",
																				 "new.procedure", "new.type", "new.enum", "new.domain"])));
		Assert.That(_Templates((await schema.GetChildrenAsync()).Single(m => m.Name == "Functions")), Is.EqualTo(new[] { "new.function" }));
		Assert.That(_Templates((await schema.GetChildrenAsync()).Single(m => m.Name == "Trigger Functions")), Is.EqualTo(new[] { "new.triggerfunction" }));
		Assert.That(_Templates(db), Is.EquivalentTo(new[] { "new.schema", "new.extension", "new.cast", "new.language", "new.eventtrigger", "new.publication", "new.subscription",
															"new.fdw", "new.foreignserver", "new.usermapping" }));
		Assert.That(_Templates((await db.GetChildrenAsync()).Single(m => m.Name == "Schemas")), Is.EqualTo(new[] { "new.schema" }));

		ICatalogItem system = (await (await db.GetChildrenAsync()).Single(m => m.Name == "Schemas").GetChildrenAsync()).Single(m => m.Name == "pg_catalog");
		Assert.That(_Templates(system), Is.Empty);
		Assert.That(_Templates((await system.GetChildrenAsync()).Single(m => m.Name == "Functions")), Is.Empty);
	}


	/// <summary>Tests that the templates are opened as scripts and that they can be executed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Templates_Execute()
	{
		ICatalogItem schema = await _OpenAsync();
		List<string> scripts = [];
		CatalogCommandContext context = new(schema, null) { OpenScript = scripts.Add };

		foreach(ICatalogCommand i in CatalogCommands.GetCommands(schema).OfType<_TemplateCommand>())
		{
			CatalogCommandResult result = await i.ExecuteAsync(context);
			Assert.That(result.Changed, Is.False);
			Assert.That(scripts[^1], Does.Contain(_Schema + ".new_").Or.Contain(_Schema + ".==="), i.Key);
			if(_ExecutableTemplates.Contains(i.Key)) { await _ExecuteAsync(scripts[^1]); }
		}
		Assert.That(scripts, Has.Count.EqualTo(_SchemaTemplates.Length));

		string? inserted = null;
		ICatalogItem db = _Provider!.Catalog.Items[0];
		ICatalogCommand extension = CatalogCommands.GetCommands(db).Single(m => m.Key == "new.extension");
		await extension.ExecuteAsync(new CatalogCommandContext(db, null) { CopyToEditor = m => inserted = m });
		Assert.That(inserted, Does.Contain("CREATE EXTENSION IF NOT EXISTS "));
		await Assert.ThrowsAsync<InvalidOperationException>(() => extension.ExecuteAsync(new CatalogCommandContext(db, null)));
	}
}
