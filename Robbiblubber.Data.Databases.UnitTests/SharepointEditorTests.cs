namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.SharepointTables;
using Robbiblubber.Data.Databases.SharepointTables.Controls;
using Robbiblubber.Data.SharepointTables;



/// <summary>This class tests <see cref="SharepointEditor"/>, <see cref="SharepointVisuals"/> and the explorer commands of
///          SharePoint lists.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class SharepointEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Discover(typeof(SharepointProviderDescriptor).Assembly);
		CatalogCommands.Discover(typeof(SharepointVisuals).Assembly);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a provider with name, site and client ID.</summary>
	/// <param name="authentication">Sign-in.</param>
	/// <returns>Returns the provider.</returns>
	private static SharepointProvider _Provider(SharepointAuthentication authentication)
	{
		return new SharepointProvider() { Name = "Team", Site = "https://contoso.sharepoint.com/sites/team", ClientId = "client", Authentication = authentication };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the visuals create the editor.</summary>
	[Test]
	public void Visuals_CreateEditor()
	{
		using IProviderEditor editor = new SharepointVisuals().CreateEditor();
		Assert.That(editor, Is.InstanceOf<SharepointEditor>());
	}


	/// <summary>Tests the inputs that are shown for each sign-in.</summary>
	[Test]
	public void Inputs_PerSignIn()
	{
		using SharepointEditor editor = new();

		(SharepointAuthentication Authentication, string[] Shown, string[] Hidden)[] cases =
		[
			(SharepointAuthentication.INTERACTIVE, ["UseBroker", "RedirectUri", "TokenCache"], ["ClientSecret", "CertificateFile", "CertificatePassword", "CertificateThumbprint"]),
			(SharepointAuthentication.DEVICE_CODE, ["TokenCache"], ["UseBroker", "RedirectUri", "ClientSecret", "CertificateFile"]),
			(SharepointAuthentication.CLIENT_SECRET, ["ClientSecret"], ["UseBroker", "RedirectUri", "TokenCache", "CertificateFile", "CertificateThumbprint"]),
			(SharepointAuthentication.CERTIFICATE, ["CertificateFile", "CertificatePassword", "CertificateThumbprint"], ["UseBroker", "TokenCache", "ClientSecret"])
		];

		foreach((SharepointAuthentication a, string[] shown, string[] hidden) in cases)
		{
			editor.LoadFrom(_Provider(a));
			foreach(string i in new[] { "Site", "ClientId", "Tenant", "Authentication", "Scopes", "PageSize", "Timeout" }.Concat(shown))
			{
				Assert.That(editor._IsInputVisible(i), Is.True, $"{a} {i}");
			}
			foreach(string i in hidden) { Assert.That(editor._IsInputVisible(i), Is.False, $"{a} {i}"); }
		}
	}


	/// <summary>Tests the validation of the client secret and the certificate.</summary>
	[Test]
	public void Validate_SecretAndCertificate()
	{
		using SharepointEditor editor = new();

		editor.LoadFrom(_Provider(SharepointAuthentication.INTERACTIVE));
		Assert.That(editor.ValidateInput(out string? message), Is.True, message);

		editor.LoadFrom(_Provider(SharepointAuthentication.CLIENT_SECRET));
		Assert.That(editor.ValidateInput(out message), Is.False);
		Assert.That(message, Does.Contain("Client secret"));

		SharepointProvider p = _Provider(SharepointAuthentication.CLIENT_SECRET);
		p.ClientSecret = "secret";
		editor.LoadFrom(p);
		Assert.That(editor.ValidateInput(out message), Is.True, message);

		editor.LoadFrom(_Provider(SharepointAuthentication.CERTIFICATE));
		Assert.That(editor.ValidateInput(out message), Is.False);
		Assert.That(message, Does.Contain("certificate"));

		p = _Provider(SharepointAuthentication.CERTIFICATE);
		p.CertificateThumbprint = "AB CD";
		editor.LoadFrom(p);
		Assert.That(editor.ValidateInput(out message), Is.True, message);

		p = _Provider(SharepointAuthentication.CERTIFICATE);
		p.Site = string.Empty;
		p.CertificateFile = "cert.pfx";
		editor.LoadFrom(p);
		Assert.That(editor.ValidateInput(out _), Is.False);
	}


	/// <summary>Tests that hidden inputs keep their values.</summary>
	[Test]
	public void HiddenInputs_KeepValues()
	{
		using SharepointEditor editor = new();

		SharepointProvider p = _Provider(SharepointAuthentication.INTERACTIVE);
		p.ClientSecret = "secret";
		p.CertificateThumbprint = "AB";
		editor.LoadFrom(p);
		Assert.That(editor._IsInputVisible("ClientSecret"), Is.False);

		SharepointProvider q = new();
		editor.SaveTo(q);
		Assert.That(q.ClientSecret, Is.EqualTo("secret"));
		Assert.That(q.CertificateThumbprint, Is.EqualTo("AB"));
		Assert.That(q.Authentication, Is.EqualTo(SharepointAuthentication.INTERACTIVE));
		Assert.That(q.Site, Is.EqualTo(p.Site));
	}


	/// <summary>Tests which explorer commands are offered for sites, lists, columns and their folders.</summary>
	[Test]
	public async Task Commands_Available()
	{
		await using SharepointProvider p = TestGraphData.CreateProvider(TestGraphData.CreateHandler());
		await p.OpenAsync();
		ICatalogItem site = p.Catalog.Items.Single();
		IReadOnlyList<ICatalogItem> folders = await site.GetChildrenAsync();
		ICatalogItem tasks = (await folders[0].GetChildrenAsync()).Single(m => m.Name == "Tasks");
		IReadOnlyList<ICatalogItem> columns = await tasks.GetChildrenAsync();
		ICatalogItem system = (await folders[2].GetChildrenAsync())[0];

		ICatalogCommand list = CatalogCommands.GetCommands(site).Single(m => m.Key == "new.list");
		Assert.That(list.Kind, Is.EqualTo(CatalogCommandKind.NEW));
		Assert.That(list.IsAvailable(folders[0]), Is.True);
		Assert.That(list.IsAvailable(folders[2]), Is.False);
		Assert.That(list.IsAvailable(tasks), Is.False);

		ICatalogCommand column = CatalogCommands.GetCommands(tasks).Single(m => m.Key == "new.column");
		Assert.That(column.IsAvailable(columns[0]), Is.True);
		Assert.That(column.IsAvailable(columns[1]), Is.False);
		Assert.That(column.IsAvailable(system), Is.False);

		Assert.That(CatalogCommands.GetCommands(tasks).Select(m => m.Key), Does.Contain("properties.list"));
		Assert.That(CatalogCommands.GetCommands(system).Select(m => m.Key), Does.Not.Contain("properties.list"));
		IReadOnlyList<ICatalogItem> user = await columns[0].GetChildrenAsync();
		Assert.That(CatalogCommands.GetCommands(user.Single(m => m.Name == "Due")).Select(m => m.Key), Does.Contain("properties.column"));
		Assert.That(CatalogCommands.GetCommands(user.Single(m => m.Name == "ID")).Select(m => m.Key), Does.Not.Contain("properties.column"));
		Assert.That(CatalogCommands.GetCommands((await columns[1].GetChildrenAsync())[0]).Select(m => m.Key), Does.Not.Contain("properties.column"));
	}


	/// <summary>Tests the list editor for a new list: name, description and columns make up CREATE TABLE.</summary>
	[Test]
	public async Task ListEditor_New()
	{
		await using SharepointProvider p = TestGraphData.CreateProvider(TestGraphData.CreateHandler());
		await p.OpenAsync();
		SharepointCatalog catalog = (SharepointCatalog) p.Catalog;

		using _ListEditor editor = new(catalog, null, await catalog.GetListNamesAsync(), null);
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(catalog.Items.Single(), null));
		DataGridView grid = editor._ColumnsGrid;

		Assert.That(editor._NameBox.Text, Is.EqualTo("NewList"));
		Assert.That(grid.Rows.Count, Is.EqualTo(1));
		Assert.That(grid.Rows[0].Cells[0].ReadOnly, Is.True);
		Assert.That(dialog._CanAccept, Is.True);

		editor._NameBox.Text = "Tasks";
		Assert.That(dialog._ErrorText, Does.Contain("exists"));
		editor._NameBox.Text = "Projects";
		editor._DescriptionBox.Text = "All projects";

		DataGridViewRow row = editor._AddColumnForTest();
		row.Cells[0].Value = "State";
		row.Cells[2].Value = "CHOICE";
		Assert.That(dialog._ErrorText, Does.Contain("State"));
		row.Cells[4].Value = "New; Done";
		row.Cells[8].Value = "New";
		row.Cells[5].Value = true;

		row = editor._AddColumnForTest();
		row.Cells[0].Value = "Customer";
		row.Cells[2].Value = "LOOKUP";
		row.Cells[4].Value = "customers";
		Assert.That(row.Cells[8].ReadOnly, Is.True);

		row = editor._AddColumnForTest();
		row.Cells[0].Value = "Code";
		row.Cells[1].Value = "Project code";
		row.Cells[3].Value = "20";
		row.Cells[6].Value = true;
		Assert.That(row.Cells[7].Value, Is.EqualTo(true));
		Assert.That(row.Cells[7].ReadOnly, Is.True);

		Assert.That(dialog._ErrorText, Is.Empty);
		string nl = Environment.NewLine;
		Assert.That(editor.GetStatements().Single(), Is.EqualTo("CREATE TABLE Projects" + nl + "(" + nl + "    Title TEXT NOT NULL," + nl +
																"    State CHOICE('New', 'Done') NOT NULL DEFAULT 'New'," + nl + "    Customer LOOKUP(customers)," + nl +
																"    Code TEXT(20) UNIQUE DISPLAY 'Project code'" + nl + ")" + nl + "DESCRIPTION 'All projects'"));
		Assert.That(dialog._Script, Does.StartWith("CREATE TABLE Projects"));
	}


	/// <summary>Tests the list editor for an existing list: changed, removed and added columns make up ALTER TABLE; existing columns
	///          keep name and type.</summary>
	[Test]
	public async Task ListEditor_Existing()
	{
		TestGraphHandler h = TestGraphData.CreateHandler(m => m.On(r => r.Method == "DELETE", _ => new HttpResponseMessage(System.Net.HttpStatusCode.NoContent)));
		await using SharepointProvider p = TestGraphData.CreateProvider(h);
		await p.OpenAsync();
		SharepointCatalog catalog = (SharepointCatalog) p.Catalog;
		SharepointListDefinition original = (await catalog.GetListDefinitionAsync("Tasks"))!;

		using _ListEditor editor = new(catalog, null, await catalog.GetListNamesAsync(), original, "Due");
		using CatalogObjectDialog dialog = new(editor, new CatalogCommandContext(catalog.Items.Single(), null));
		DataGridView grid = editor._ColumnsGrid;
		DataGridViewRow due = grid.Rows.Cast<DataGridViewRow>().Single(m => (m.Cells[0].Value as string) == "Due");

		Assert.That(editor._SelectedRow, Is.SameAs(due));
		Assert.That(editor._NameBox.ReadOnly, Is.True);
		Assert.That(due.Cells[0].ReadOnly && due.Cells[2].ReadOnly, Is.True);
		Assert.That(due.Cells[2].Value, Is.EqualTo("DATE"));
		Assert.That(grid.Rows.Cast<DataGridViewRow>().Single(m => (m.Cells[0].Value as string) == "Total").ReadOnly, Is.True);
		Assert.That(editor.GetStatements(), Is.Empty);

		due.Cells[5].Value = true;
		due.Cells[1].Value = "Deadline";
		editor._RemoveColumnForTest(grid.Rows.Cast<DataGridViewRow>().Single(m => (m.Cells[0].Value as string) == "Notes").Index);
		DataGridViewRow row = editor._AddColumnForTest();
		row.Cells[2].Value = "BOOLEAN";
		row.Cells[8].Value = "yes";

		Assert.That(editor.GetStatements(), Is.EqualTo(new[] { "ALTER TABLE Tasks DROP COLUMN Notes", "ALTER TABLE Tasks ALTER COLUMN Due SET NOT NULL, SET DISPLAY 'Deadline'",
																"ALTER TABLE Tasks ADD COLUMN Column1 BOOLEAN DEFAULT TRUE" }));

		editor._RemoveColumnForTest(0);
		Assert.That(grid.Rows[0].Cells[0].Value, Is.EqualTo("Title"));

		Assert.That(await dialog._ApplyForTest(), Is.False);
		Assert.That(h.Requests.Single(m => m.Method == "DELETE").PathAndQuery, Does.EndWith("/columns/c3"));
		Assert.That(dialog._ErrorText, Is.Not.Empty);
	}
}
