namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.H2;
using Robbiblubber.Data.Databases.H2.Controls;



/// <summary>This class tests the export and the import editors of H2 and their commands.</summary>
public partial class H2ObjectEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the export editor as the command does.</summary>
	/// <param name="item">Item of the command.</param>
	/// <param name="context">Context, NULL for one of the item.</param>
	/// <returns>Returns the editor.</returns>
	private _ExportEditor _CreateExportEditor(ICatalogItem item, CatalogCommandContext? context = null)
	{
		H2ServerItem server = (H2ServerItem) _Provider!.Catalog.Items[0];
		List<(ICatalogItem Group, List<ICatalogItem> Objects)> groups = [];
		foreach(H2SchemaItem i in _Wait(_ExportCommand._GetSchemasAsync(server, CancellationToken.None)))
		{
			groups.Add((i, _Wait(_ExportCommand._GetObjectsAsync(i, CancellationToken.None))));
		}
		return new(server, groups, _ExportCommand._GetSelected(item), (context ?? new(item, null)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: export and import                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests which items offer Export… and Import….</summary>
	[Test]
	public void ExportImport_Availability()
	{
		H2SchemaItem schema = _Open();
		ICatalogItem server = schema.Parent!;
		ICatalogItem tables = _Child(schema, "Tables");
		ICatalogItem customer = _Child(tables, "CUSTOMER");
		ICatalogItem system = _Child(server, "INFORMATION_SCHEMA");

		foreach(ICatalogItem i in new[] { server, schema, tables, customer, _Child(schema, "Sequences") })
		{
			Assert.That(_Keys(i, CatalogCommandKind.EXPORT), Is.EqualTo(new[] { "export" }), i.Name);
		}
		Assert.That(_Keys(_Child(_Child(customer, "Columns"), "ID"), CatalogCommandKind.EXPORT), Is.Empty);
		Assert.That(_Keys(system, CatalogCommandKind.EXPORT), Is.Empty);

		Assert.That(_Keys(server, CatalogCommandKind.IMPORT), Is.EqualTo(new[] { "import" }));
		Assert.That(_Keys(schema, CatalogCommandKind.IMPORT), Is.EqualTo(new[] { "import" }));
		Assert.That(_Keys(customer, CatalogCommandKind.IMPORT), Is.Empty);
		Assert.That(_Keys(system, CatalogCommandKind.IMPORT), Is.Empty);
	}


	/// <summary>Tests the selection of the export editor: whole database, schema, folder and table, and the options that
	///          apply.</summary>
	[Test]
	public void ExportEditor_Selection()
	{
		H2SchemaItem schema = _Open();
		_Wait(((CatalogBase) _Provider!.Catalog).ExecuteScriptAsync(["CREATE TABLE PUBLIC.OTHER (X INT)"]));
		_Provider.Catalog.Invalidate();
		ICatalogItem server = _Provider.Catalog.Items[0];
		schema = (H2SchemaItem) _Child(server, "SHOP");
		ICatalogItem customer = _Child(_Child(schema, "Tables"), "CUSTOMER");

		using(_ExportEditor editor = _CreateExportEditor(server))
		{
			Assert.That(editor.Title, Is.EqualTo("Export: " + server.DisplayName));
			Assert.That(editor._GetOptions().Items, Is.Empty);
			Assert.That(editor._ObjectsHint, Is.EqualTo("The whole database is exported: all schemas with all of their objects."));
			Assert.That((editor._UsersBox.Enabled, editor._UsersBox.Checked, editor._PasswordsBox.Enabled, editor._PasswordsBox.Checked), Is.EqualTo((true, true, true, false)));
			Assert.That(editor.Error, Is.Null);

			editor._StructureBox.Checked = false;
			Assert.That((editor._UsersBox.Enabled, editor._PasswordsBox.Enabled, editor._DropBox.Enabled), Is.EqualTo((false, false, false)));
			editor._DataBox.Checked = false;
			Assert.That(editor.Error, Is.EqualTo("Export the structure, the data or both."));
			editor._DataBox.Checked = true;
			Assert.That(editor._SimpleBox.Enabled, Is.True);

			editor._ObjectSelector.CheckAll(false);
			Assert.That(editor.Error, Is.EqualTo("Select at least one table or view."));
		}

		using(_ExportEditor editor = _CreateExportEditor(schema))
		{
			Assert.That(editor._GetOptions().Items, Is.EqualTo(new[] { schema }));
			Assert.That(editor._ObjectsHint, Is.EqualTo("The checked schemas are exported with all of their objects."));
			Assert.That(editor._UsersBox.Enabled, Is.False);
		}

		using(_ExportEditor editor = _CreateExportEditor(_Child(schema, "Sequences")))
		{
			Assert.That(editor._GetOptions().Items, Is.EqualTo(new[] { schema }), "Other folders check the schema.");
		}

		using(_ExportEditor editor = _CreateExportEditor(_Child(schema, "Views")))
		{
			Assert.That(editor._GetOptions().Items.Select(m => m.Name), Is.EqualTo(new[] { "CUSTOMER_NAMES" }));
		}

		using(_ExportEditor editor = _CreateExportEditor(customer))
		{
			Assert.That(editor._GetOptions().Items, Is.EqualTo(new[] { customer }));
			Assert.That(editor._ObjectsHint, Is.EqualTo("The checked tables and views are exported; H2 adds the sequences, domains and functions of their schemas."));
		}
	}


	/// <summary>Tests exporting with the editor to a file and to a new tab, and importing the file with the import editor into a
	///          schema.</summary>
	[Test]
	public void ExportImportEditor_Run()
	{
		H2SchemaItem schema = _Open();
		ICatalogItem customer = _Child(_Child(schema, "Tables"), "CUSTOMER");
		List<string> opened = [];
		CatalogCommandContext context = new(customer, null) { OpenScript = opened.Add };
		string file = Path.Combine(Path.GetTempPath(), "rqoon_export_" + Guid.NewGuid().ToString("N") + ".sql");

		try
		{
			using(_ExportEditor editor = _CreateExportEditor(customer, context))
			using(CatalogTaskDialog dialog = new(editor, context))
			{
				editor._FileBox.Text = file;
				editor._DropBox.Checked = true;
				Assert.That(_Wait(dialog._RunForTest()), Is.False);
				Assert.That(dialog._StatusText, Is.EqualTo("The script has been written to " + file + "."));

				byte[] bytes = File.ReadAllBytes(file);
				Assert.That(bytes[0], Is.Not.EqualTo(0xEF), "Scripts are written without BOM.");
				string text = System.Text.Encoding.UTF8.GetString(bytes);
				Assert.That(text, Does.StartWith("-- H2 export of database ").And.Contain("DROP TABLE IF EXISTS \"SHOP\".\"CUSTOMER\" CASCADE;\r\n"));
				Assert.That(text, Does.Contain("INSERT INTO \"SHOP\".\"CUSTOMER\" VALUES\r\n"));
				Assert.That(text.Replace("\r\n", string.Empty), Does.Not.Contain("\n"));
				Assert.That(File.Exists(file + ".tmp"), Is.False);

				editor.ToTab = true;
				Assert.That(_Wait(dialog._RunForTest()), Is.True);
				Assert.That(opened.Single(), Does.Contain("CREATE MEMORY TABLE \"SHOP\".\"CUSTOMER\""));
			}

			File.WriteAllText(file, "CREATE TABLE NEW_T (X INT);\r\nINSERT INTO NOPE VALUES (1);\r\nINSERT INTO NEW_T VALUES (1);\r\n");
			using(_ImportEditor editor = new((H2ServerItem) schema.Parent!, schema))
			using(CatalogTaskDialog dialog = new(editor, new(schema, null)))
			{
				Assert.That(editor.Title, Is.EqualTo("Import: " + schema.DisplayName));
				Assert.That(editor._SourceHint, Does.Contain("names without schema refer to the schema SHOP"));
				editor._FileBox.Text = file + ".missing";
				Assert.That(editor.Error, Is.EqualTo("The file " + file + ".missing does not exist."));

				editor._FileBox.Text = file;
				editor._StopBox.Checked = false;
				Assert.That(_Wait(dialog._RunForTest()), Is.False);
				Assert.That(dialog._StatusText, Is.EqualTo("2 of 3 statements executed, 1 errors, 0 skipped. See the Result tab."));
				Assert.That(editor._ResultText, Does.Contain("Statement 2 (line 2): "));
				Assert.That(editor.GetResult().Changed, Is.True);
			}
			Assert.That(_Wait(H2TableDefinition.LoadAsync(_Provider!.Catalog, "SHOP", "NEW_T")), Is.Not.Null);
		}
		finally
		{
			if(File.Exists(file)) { File.Delete(file); }
		}
	}


	/// <summary>Tests the file names of the scripts.</summary>
	[Test]
	public void ExportEditor_FileName()
	{
		H2SchemaItem schema = _Open();
		Assert.That(_ExportEditor._GetFileName(schema), Is.EqualTo("SHOP"));
		Assert.That(_ExportEditor._GetFileName(schema.Parent!), Is.Not.Empty.And.Not.Contain("/").And.Not.Contain(":"));
	}


	/// <summary>Tests that Back Up… is offered for database files, not for in-memory connections, and that the editor refuses
	///          in-memory databases.</summary>
	[Test]
	public void Backup_Availability()
	{
		H2SchemaItem schema = _Open();
		H2ServerItem server = (H2ServerItem) schema.Parent!;
		Assert.That(_Keys(server, CatalogCommandKind.BACKUP), Is.Empty);
		Assert.That(_Keys(schema, CatalogCommandKind.BACKUP), Is.Empty);

		using _BackupEditor editor = new(server, null, false);
		Assert.That(editor.Error, Is.EqualTo("An in-memory database cannot be backed up."));
	}


	/// <summary>Tests the backup editor with a database file: proposed file, absolute path, question before replacing and the
	///          backup itself.</summary>
	[Test]
	public void BackupEditor_Run()
	{
		_RequireH2();
		string dir = Path.Combine(Path.GetTempPath(), "rqoon_h2b_" + Guid.NewGuid().ToString("N")[..12]);
		Directory.CreateDirectory(dir);

		try
		{
			_Provider = new() { File = Path.Combine(dir, "shop.mv.db") };
			_Wait(_Provider.OpenAsync());
			_Wait(((CatalogBase) _Provider.Catalog).ExecuteScriptAsync(["CREATE TABLE T (X INT)"]));
			H2ServerItem server = (H2ServerItem) _Provider.Catalog.Items[0];
			Assert.That(_Keys(server, CatalogCommandKind.BACKUP), Is.EqualTo(new[] { "backup" }));
			Assert.That(_BackupCommand._IsLocal(server), Is.True);

			string? path = _Wait(new H2Backup(_Provider.Catalog).GetDatabasePathAsync());
			List<string> questions = [];
			using _BackupEditor editor = new(server, path, true) { _ConfirmForTest = (m => { questions.Add(m); return true; }) };
			using CatalogTaskDialog dialog = new(editor, new(server, null));

			Assert.That(editor.Title, Is.EqualTo("Back Up: " + server.DisplayName));
			Assert.That(editor._FileBox.Text, Does.StartWith(path + ".").And.EndWith(".zip"));
			Assert.That(editor._CanBrowse, Is.True);

			editor._FileBox.Text = "shop.zip";
			Assert.That(editor.Error, Is.EqualTo("Enter an absolute path."));
			editor._FileBox.Text = string.Empty;
			Assert.That(editor.Error, Is.EqualTo("Enter a valid file name."));

			string file = Path.Combine(dir, "shop.zip");
			editor._FileBox.Text = file;
			Assert.That(editor.Error, Is.Null);
			Assert.That(_Wait(dialog._RunForTest()), Is.False);
			Assert.That(dialog._StatusText, Is.EqualTo("The backup has been written to " + file + "."));
			Assert.That(File.Exists(file), Is.True);
			Assert.That(questions, Is.Empty);

			Assert.That(_Wait(dialog._RunForTest()), Is.False);
			Assert.That(questions, Is.EqualTo(new[] { "The file " + file + " exists. Replace it?" }));

			using _BackupEditor remote = new(server, "/data/shop", false);
			Assert.That(remote._CanBrowse, Is.False);
			remote._FileBox.Text = "/data/x.zip";
			Assert.That(remote.Error, Is.Null);
		}
		finally
		{
			if(_Provider is not null) { _Wait(_Provider.DisposeAsync().AsTask()); }
			_Provider = null;
			try { Directory.Delete(dir, true); } catch(IOException) {}
		}
	}
}
