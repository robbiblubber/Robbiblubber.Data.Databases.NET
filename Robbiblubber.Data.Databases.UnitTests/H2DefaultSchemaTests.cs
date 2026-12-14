namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.H2;
using Robbiblubber.Data.Databases.H2.Controls;



/// <summary>This class tests the default schema of H2 connections: the setting <see cref="H2Provider.Schema"/>,
///          <see cref="H2Provider.ChangeSchemaAsync"/>, <see cref="H2Provider.CurrentSchema"/>, the flag of the current schema in the
///          catalog and where "Set as Default Schema…" is offered.</summary>
public partial class H2Tests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schemas of the database, loaded again.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the schemas.</returns>
	private static async Task<List<H2SchemaItem>> _SchemasAsync(IDbProvider provider)
	{
		ICatalogItem server = provider.Catalog.Items[0];
		server.Invalidate();
		return (await server.GetChildrenAsync()).OfType<H2SchemaItem>().ToList();
	}


	/// <summary>Gets the names of the schemas with the flag <see cref="CatalogItemFlag.CURRENT"/>.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the names.</returns>
	private static async Task<string[]> _CurrentSchemasAsync(IDbProvider provider)
	{
		return (await _SchemasAsync(provider)).Where(m => m.Flags.HasFlag(CatalogItemFlag.CURRENT)).Select(m => m.Name).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: default schema                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests how schema names are written in the setting, read from it and set in a session.</summary>
	[Test]
	public void DefaultSchema_Names()
	{
		Assert.That(H2Provider._GetSchemaSetting("SHOP"), Is.EqualTo("SHOP"));
		Assert.That(H2Provider._GetSchemaSetting("_X1"), Is.EqualTo("_X1"));
		Assert.That(H2Provider._GetSchemaSetting("Mixed"), Is.EqualTo("\"Mixed\""));
		Assert.That(H2Provider._GetSchemaSetting("A B"), Is.EqualTo("\"A B\""));

		Assert.That(H2Provider._GetSchemaName("shop"), Is.EqualTo("SHOP"), "Plain names are folded to upper case.");
		Assert.That(H2Provider._GetSchemaName("\"Mixed\""), Is.EqualTo("Mixed"));
		Assert.That(H2Provider._GetSchemaName("\"A\"\"B\""), Is.EqualTo("A\"B"));

		Assert.That(H2Provider._GetSchemaStatement("SHOP"), Is.EqualTo("SET SCHEMA SHOP"));
		Assert.That(H2Provider._GetSchemaStatement("Mixed"), Is.EqualTo("SET SCHEMA \"Mixed\""));
	}


	/// <summary>Tests that a closed provider only takes the schema into its settings.</summary>
	[Test]
	public async Task DefaultSchema_Closed()
	{
		H2Provider p = new() { Mode = H2ConnectionMode.MEMORY, Database = "x" };
		await p.ChangeSchemaAsync("Mixed");
		Assert.That(p.Schema, Is.EqualTo("\"Mixed\""));
		Assert.That(p.CurrentSchema, Is.Null);

		await p.ChangeSchemaAsync(string.Empty);
		Assert.That(p.Schema, Is.Empty, "An empty name returns to PUBLIC.");
	}


	/// <summary>Tests changing the default schema of an open provider: the session and the catalog follow, new tables are created
	///          in the schema, the objects of the schema are not marked; an empty name returns to PUBLIC.</summary>
	[Test]
	public async Task DefaultSchema_Open()
	{
		H2Provider p = await _OpenAsync();
		Assert.That(p.CurrentSchema, Is.EqualTo("PUBLIC"));
		await _ExecuteAsync(p, "CREATE SCHEMA SHOP");
		Assert.That(await _CurrentSchemasAsync(p), Is.EqualTo(new[] { "PUBLIC" }));

		await p.ChangeSchemaAsync("SHOP");
		Assert.That(p.Schema, Is.EqualTo("SHOP"));
		Assert.That(p.CurrentSchema, Is.EqualTo("SHOP"));
		Assert.That(await _ScalarAsync(p, "SELECT CURRENT_SCHEMA"), Is.EqualTo("SHOP"));
		Assert.That(await ((H2Catalog) p.Catalog)._GetCurrentSchemaAsync(CancellationToken.None), Is.EqualTo("SHOP"), "The catalog connection follows.");

		await _ExecuteAsync(p, "CREATE TABLE ITEM (ID INT)");
		Assert.That(await _CurrentSchemasAsync(p), Is.EqualTo(new[] { "SHOP" }));
		ICatalogItem item = await _PathAsync(p, "SHOP", "Tables", "ITEM");
		Assert.That(item.Flags.HasFlag(CatalogItemFlag.CURRENT), Is.False, "The objects of the current schema are not current.");

		await p.ChangeSchemaAsync(string.Empty);
		Assert.That(p.Schema, Is.Empty);
		Assert.That(p.CurrentSchema, Is.EqualTo("PUBLIC"));
		Assert.That(await _CurrentSchemasAsync(p), Is.EqualTo(new[] { "PUBLIC" }));
	}


	/// <summary>Tests that a schema the server rejects keeps the settings and the current schema.</summary>
	[Test]
	public async Task DefaultSchema_Rejected()
	{
		H2Provider p = await _OpenAsync();
		Assert.That(async () => await p.ChangeSchemaAsync("MISSING"), Throws.Exception);
		Assert.That(p.Schema, Is.Empty);
		Assert.That(p.CurrentSchema, Is.EqualTo("PUBLIC"));
	}


	/// <summary>Tests that the provider follows <c>SET SCHEMA</c> in a tab.</summary>
	[Test]
	public async Task DefaultSchema_FollowsStatements()
	{
		H2Provider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE SCHEMA SHOP");

		await _ExecuteAsync(p, "set schema shop");
		Assert.That(p.CurrentSchema, Is.EqualTo("SHOP"));

		await _ExecuteAsync(p, "SET SCHEMA PUBLIC");
		Assert.That(p.CurrentSchema, Is.EqualTo("PUBLIC"));

		await p.CloseAsync();
		Assert.That(p.CurrentSchema, Is.Null);
	}


	/// <summary>Tests opening with the setting: the session starts in the schema; a schema that does not exist only raises a
	///          warning.</summary>
	[Test]
	public async Task DefaultSchema_Setting()
	{
		_RequireH2();
		string file = Path.Combine(_Directory, "db");
		H2Provider setup = new() { Name = "Test", Mode = H2ConnectionMode.FILE, Database = file };
		_Providers.Add(setup);
		await setup.OpenAsync();
		await _ExecuteAsync(setup, "CREATE SCHEMA SHOP");
		await setup.CloseAsync();

		H2Provider p = new() { Name = "Test", Mode = H2ConnectionMode.FILE, Database = file, Schema = "shop" };
		_Providers.Add(p);
		await p.OpenAsync();
		Assert.That(p.CurrentSchema, Is.EqualTo("SHOP"));
		Assert.That(await _CurrentSchemasAsync(p), Is.EqualTo(new[] { "SHOP" }));
		await p.CloseAsync();

		List<SqlMessage> messages = [];
		H2Provider missing = new() { Name = "Test", Mode = H2ConnectionMode.FILE, Database = file, Schema = "MISSING" };
		_Providers.Add(missing);
		missing.MessageReceived += (m, n) => messages.Add(n.Message);
		await missing.OpenAsync();
		Assert.That(missing.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(missing.CurrentSchema, Is.EqualTo("PUBLIC"));
		Assert.That(messages.Where(m => m.Severity == SqlMessageSeverity.WARNING).Select(m => m.Text), Has.One.Contains("MISSING"));
	}


	/// <summary>Tests where "Set as Default Schema…" is offered: on other schemas, not on the current schema and not on system
	///          schemas.</summary>
	[Test]
	public async Task DefaultSchema_Command()
	{
		CatalogCommands.Discover(typeof(H2Visuals).Assembly);
		H2Provider p = await _OpenAsync();
		await _ExecuteAsync(p, "CREATE SCHEMA SHOP");

		List<H2SchemaItem> schemas = await _SchemasAsync(p);
		string[] keys(string name) => CatalogCommands.GetCommands(schemas.Single(m => m.Name == name)).Select(m => m.Key).ToArray();

		Assert.That(keys("SHOP"), Does.Contain("setdefaultschema"));
		Assert.That(keys("PUBLIC"), Does.Not.Contain("setdefaultschema"), "Not for the current schema.");
		Assert.That(keys("INFORMATION_SCHEMA"), Does.Not.Contain("setdefaultschema"), "Not for system schemas.");

		await p.ChangeSchemaAsync("SHOP");
		schemas = await _SchemasAsync(p);
		Assert.That(keys("PUBLIC"), Does.Contain("setdefaultschema"));
		Assert.That(keys("SHOP"), Does.Not.Contain("setdefaultschema"));
	}
}
