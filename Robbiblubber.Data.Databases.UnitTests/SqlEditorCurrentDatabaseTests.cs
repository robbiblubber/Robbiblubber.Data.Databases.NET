namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Sqlite;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class tests that the auto completion of the SQL editor follows the database that the connection of the editor
///          currently uses (<see cref="SqlEditor.CurrentDatabase"/>), for example after a <c>USE</c> that has been executed.</summary>
/// <remarks>The catalog of the tests is: <c>srv</c> (server) with the databases <c>a</c> (default database of the connection,
///          <see cref="CatalogItemFlag.CURRENT"/>; tables <c>a_only</c> and <c>shared</c>), <c>b</c> (on demand; tables
///          <c>b_only</c> and <c>shared</c>), <c>fixed</c> (no flags; schema <c>dbo</c> with the table <c>f_dbo</c>) and
///          <c>c</c> (on demand; schemas <c>dbo</c> with <c>c_only</c> and <c>lager</c> with <c>c_lager</c>, like a database of
///          SQL Server).</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class SqlEditorCurrentDatabaseTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider.</summary>
	private TestProvider _Provider = null!;

	/// <summary>Form that hosts the editor.</summary>
	private Form _Form = null!;

	/// <summary>Editor.</summary>
	private SqlEditor _Editor = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the test provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new TestProviderDescriptor());
	}


	/// <summary>Opens the provider and creates the editor in a form off screen.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Provider = new() { CatalogFactory = m => new TestCatalog(m, _Build) };
		Task.Run(async () => await _Provider.OpenAsync()).GetAwaiter().GetResult();

		_Form = new Form() { StartPosition = FormStartPosition.Manual, Location = new(-20000, -20000), ShowInTaskbar = false, Size = new(400, 300) };
		_Editor = new SqlEditor() { Dock = DockStyle.Fill, Language = SqliteLanguage.Instance, CatalogCache = new(_Provider.Catalog) };
		_Form.Controls.Add(_Editor);
		_Form.Show();
		Application.DoEvents();
	}


	/// <summary>Closes the form and the provider.</summary>
	[TearDown]
	public void TearDownTest()
	{
		_Editor.Dispose();
		_Form.Dispose();

		Task.Run(async () => await _Provider.CloseAsync()).GetAwaiter().GetResult();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the root items of the test catalog.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <returns>Returns the root items.</returns>
	private static IReadOnlyList<ICatalogItem> _Build(TestCatalog catalog)
	{
		IReadOnlyList<ICatalogItem> tables(ICatalogItem parent, params string[] names)
		{
			return names.Select(m => (ICatalogItem) new TestCatalogItem(catalog, parent, m, CatalogKind.Table)).ToList();
		}

		return [new TestCatalogItem(catalog, null, "srv", CatalogKind.Server, m =>
			   [
				   new TestCatalogItem(catalog, m, "a", CatalogKind.Database, n => tables(n, "a_only", "shared"), CatalogItemFlag.CURRENT),
				   new TestCatalogItem(catalog, m, "b", CatalogKind.Database, n => tables(n, "b_only", "shared"), CatalogItemFlag.ON_DEMAND),
				   new TestCatalogItem(catalog, m, "fixed", CatalogKind.Database, n =>
				   [
					   new TestCatalogItem(catalog, n, "dbo", CatalogKind.Schema, o => tables(o, "f_dbo"))
				   ]),
				   new TestCatalogItem(catalog, m, "c", CatalogKind.Database, n =>
				   [
					   new TestCatalogItem(catalog, n, "dbo", CatalogKind.Schema, o => tables(o, "c_only")),
					   new TestCatalogItem(catalog, n, "lager", CatalogKind.Schema, o => tables(o, "c_lager"))
				   ], CatalogItemFlag.ON_DEMAND)
			   ])];
	}


	/// <summary>Waits for a task and processes messages meanwhile.</summary>
	/// <typeparam name="T">Result type.</typeparam>
	/// <param name="task">Task.</param>
	/// <returns>Returns the result of the task.</returns>
	private static T _Wait<T>(Task<T> task)
	{
		DateTime end = DateTime.Now.AddSeconds(10);
		while((!task.IsCompleted) && (DateTime.Now < end))
		{
			Application.DoEvents();
			Thread.Sleep(5);
		}

		Assert.That(task.IsCompleted, Is.True);
		return task.Result;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the texts of the completion for a text with the cursor marked by a pipe character.</summary>
	/// <param name="text">Text with a pipe character at the cursor.</param>
	/// <param name="database">Current database of the editor.</param>
	/// <returns>Returns the texts, empty if nothing fits.</returns>
	private List<string> _Texts(string text, string? database)
	{
		int pos = text.IndexOf('|');
		_Editor.Text = text.Remove(pos, 1);
		_Editor.CurrentDatabase = database;

		AutoCompletionResult? result = _Wait(_Editor._GetCompletionAsync(pos));
		return (result?.Items.Select(m => m.Text).ToList() ?? []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that without a current database the tables of the default database are offered, as before.</summary>
	[Test]
	public void NoCurrentDatabase()
	{
		Assert.That(_Texts("SELECT * FROM |", null), Does.Contain("a_only").And.Contain("shared").And.Not.Contain("b_only").And.Not.Contain("c_only"));
		Assert.That(_Texts("SELECT * FROM |", string.Empty), Does.Contain("a_only").And.Not.Contain("b_only"));
	}


	/// <summary>Tests that unqualified names come from the current database of the editor, ignoring the case of its name.</summary>
	[Test]
	public void CurrentDatabase_Unqualified()
	{
		Assert.That(_Texts("SELECT * FROM |", "b"), Does.Contain("b_only").And.Contain("shared").And.Not.Contain("a_only").And.Not.Contain("f_dbo"));
		Assert.That(_Texts("SELECT * FROM |", "B"), Does.Contain("b_only").And.Not.Contain("a_only"));
		Assert.That(_Texts("SELECT * FROM x WHERE x.id = 1;\nSELECT * FROM |", "b"), Does.Contain("b_only").And.Not.Contain("a_only"));
	}


	/// <summary>Tests that the default database of the connection, a database that cannot be current and an unknown database
	///          change nothing.</summary>
	[Test]
	public void CurrentDatabase_NoCandidate()
	{
		foreach(string i in new[] { "a", "fixed", "unknown" })
		{
			Assert.That(_Texts("SELECT * FROM |", i), Does.Contain("a_only").And.Contain("f_dbo").And.Not.Contain("b_only"), i);
		}
	}


	/// <summary>Tests that a <c>USE</c> statement in the script before the cursor takes precedence over the current database.</summary>
	[Test]
	public void CurrentDatabase_ScriptUse()
	{
		Assert.That(_Texts("USE a;\nSELECT * FROM |", "b"), Does.Contain("a_only").And.Not.Contain("b_only"));
		Assert.That(_Texts("USE b;\nSELECT * FROM |", null), Does.Contain("b_only").And.Not.Contain("a_only"));
		Assert.That(_Texts("SELECT * FROM |;\nUSE a;", "b"), Does.Contain("b_only").And.Not.Contain("a_only"), "A USE after the cursor does not count.");
	}


	/// <summary>Tests a database whose objects belong to schemas: unqualified names come from all its schemas, and a schema name
	///          refers to the schema of the current database.</summary>
	[Test]
	public void CurrentDatabase_Schemas()
	{
		Assert.That(_Texts("SELECT * FROM |", "c"), Does.Contain("c_only").And.Contain("c_lager").And.Not.Contain("a_only").And.Not.Contain("f_dbo"));
		Assert.That(_Texts("SELECT * FROM dbo.|", "c"), Does.Contain("c_only").And.Not.Contain("f_dbo").And.Not.Contain("c_lager"));
		Assert.That(_Texts("SELECT * FROM lager.|", "c"), Does.Contain("c_lager").And.Not.Contain("c_only"));
		Assert.That(_Texts("SELECT * FROM dbo.|", null), Does.Contain("f_dbo").And.Not.Contain("c_only"), "Without a current database the first dbo is used, as before.");
	}


	/// <summary>Tests that a <c>USE</c> statement in the script also finds the objects of a database with schemas.</summary>
	[Test]
	public void ScriptUse_Schemas()
	{
		Assert.That(_Texts("USE c;\nSELECT * FROM |", null), Does.Contain("c_only").And.Contain("c_lager").And.Not.Contain("a_only"));
	}


	/// <summary>Tests <see cref="SqlCatalogCache.GetObjectsWithinAsync"/> and <see cref="SqlCatalogCache.FindObjectWithinAsync"/>.</summary>
	[Test]
	public void Cache_Within()
	{
		SqlCatalogCache cache = _Editor.CatalogCache!;
		ICatalogItem a = _Wait(cache.FindContainerAsync(["a"]).AsTask())!;
		ICatalogItem c = _Wait(cache.FindContainerAsync(["c"]).AsTask())!;

		Assert.That(c.ChildrenLoaded, Is.False);
		Assert.That(_Wait(cache.GetObjectsWithinAsync(c).AsTask()).Select(m => m.Name), Is.EqualTo(new[] { "c_only", "c_lager" }));
		Assert.That(c.ChildrenLoaded, Is.True);
		Assert.That(_Wait(cache.GetObjectsAsync(c).AsTask()), Is.Empty, "The objects belong to the schemas, not to the database.");
		Assert.That(_Wait(cache.GetObjectsWithinAsync(a).AsTask()).Select(m => m.Name), Is.EqualTo(new[] { "a_only", "shared" }));

		Assert.That(_Wait(cache.FindObjectWithinAsync(c, "C_LAGER", SqlCatalogCache.IsRelation).AsTask())?.Name, Is.EqualTo("c_lager"));
		Assert.That(_Wait(cache.FindObjectWithinAsync(a, "c_lager").AsTask()), Is.Null);
		Assert.That(_Wait(cache.FindObjectWithinAsync(c, "c_only", m => false).AsTask()), Is.Null);
	}
}
