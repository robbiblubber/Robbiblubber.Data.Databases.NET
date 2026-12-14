namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests <see cref="DbProviderSetting"/> and <see cref="DefaultProviderEditor"/>.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
public class ProviderEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the providers.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new TestProviderDescriptor());
		DbProviders.Register(new SqliteProviderDescriptor());
	}


	/// <summary>Creates a temporary directory.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);
	}


	/// <summary>Deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets all controls of a control.</summary>
	/// <param name="control">Control.</param>
	/// <returns>Returns the controls.</returns>
	private static IEnumerable<Control> _All(Control control)
	{
		foreach(Control i in control.Controls)
		{
			yield return i;
			foreach(Control j in _All(i)) { yield return j; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the settings of the SQLite provider.</summary>
	[Test]
	public void Settings_Sqlite()
	{
		IReadOnlyList<DbProviderSetting> s = DbProviders.Find("sqlite")!.Settings;

		Assert.That(s.Select(m => m.Name), Is.EqualTo(new[] { "Name", "EnhancedConnectionString", "File", "ReadOnly", "CreateIfMissing", "ForeignKeys",
															   "Attachments", "SaveSecrets", "HistoryMode" }));

		DbProviderSetting file = s[2];
		Assert.That(file.IsRequired, Is.True);
		Assert.That(file.Editor, Is.EqualTo(DbSettingEditor.FILE));
		Assert.That(file.Filter, Does.Contain("*.db"));
		Assert.That(file.Group, Is.Null);
		Assert.That(file.Text, Is.Not.Empty.And.Not.EqualTo("File"));

		Assert.That(s[1].Group, Is.Null);
		Assert.That(s[1].Editor, Is.EqualTo(DbSettingEditor.CONNECTION_STRING));
		Assert.That(s[1].IsConnectionSetting, Is.False);
		Assert.That(s[1].Description, Is.Not.Null);
		Assert.That(s[7].Group, Is.EqualTo("databases:group.advanced"));
		Assert.That(s[8].GetValueText(DbHistoryMode.ENCRYPTED), Is.Not.Empty);
	}


	/// <summary>Tests settings without attributes and secrets.</summary>
	[Test]
	public void Settings_WithoutAttributes()
	{
		IReadOnlyList<DbProviderSetting> s = DbProviders.Find(TestProviderDescriptor.KEY)!.Settings;
		DbProviderSetting password = s.Single(m => m.Name == "Password");
		DbProviderSetting timeout = s.Single(m => m.Name == "Timeout");

		Assert.That(password.IsSecret, Is.True);
		Assert.That(timeout.IsSecret, Is.False);
		Assert.That(timeout.Text, Is.EqualTo("Timeout"));
		Assert.That(timeout.Order, Is.EqualTo(DbSettingAttribute.DEFAULT_ORDER));
		Assert.That(s[0].Name, Is.EqualTo("Name"));
		Assert.That(s.Select(m => m.Name), Does.Not.Contain("Id").And.Not.Contain("ConnectionString").And.Not.Contain("State"));
	}


	/// <summary>Tests loading and saving with the default editor.</summary>
	[Test]
	public void Editor_LoadAndSave()
	{
		SqliteProvider p = new() { Name = "Haupt", File = "x.db", ReadOnly = true, Attachments = ["a=a.db", "b=b.db"], HistoryMode = DbHistoryMode.ENCRYPTED };
		using IProviderEditor editor = DbProviderVisuals.Find(p).CreateEditor();

		editor.LoadFrom(p);
		Assert.That(_All(editor.Control).OfType<CheckBox>().Count(), Is.EqualTo(4));
		Assert.That(_All(editor.Control).OfType<ComboBox>().Count(), Is.EqualTo(1));

		SqliteProvider q = new();
		editor.SaveTo(q);

		Assert.That(q.Name, Is.EqualTo("Haupt"));
		Assert.That(q.File, Is.EqualTo("x.db"));
		Assert.That(q.ReadOnly, Is.True);
		Assert.That(q.ForeignKeys, Is.True);
		Assert.That(q.Attachments, Is.EqualTo(new[] { "a=a.db", "b=b.db" }));
		Assert.That(q.HistoryMode, Is.EqualTo(DbHistoryMode.ENCRYPTED));

		Assert.Throws<ArgumentException>(() => editor.SaveTo(new TestProvider()));
	}


	/// <summary>Tests the inputs for secrets and numbers.</summary>
	[Test]
	public void Editor_SecretsAndNumbers()
	{
		TestProvider p = new() { Name = "T", Password = "geheim", Timeout = 42 };
		using DefaultProviderEditor editor = new();

		editor.LoadFrom(p);
		Assert.That(_All(editor.Control).OfType<TextBox>().Where(m => m.UseSystemPasswordChar).Select(m => m.Text), Is.EqualTo(new[] { "geheim" }));
		Assert.That(_All(editor.Control).OfType<NumericUpDown>().Single().Value, Is.EqualTo(42));

		TestProvider q = new();
		editor.SaveTo(q);
		Assert.That(q.Password, Is.EqualTo("geheim"));
		Assert.That(q.Timeout, Is.EqualTo(42));
	}


	/// <summary>Tests the validation of required settings.</summary>
	[Test]
	public void Editor_Validate()
	{
		using IProviderEditor editor = new DefaultProviderEditor();

		editor.LoadFrom(new SqliteProvider() { Name = "Leer" });
		Assert.That(editor.ValidateInput(out string? message), Is.False);
		Assert.That(message, Is.Not.Null.And.Not.Empty);

		editor.LoadFrom(new SqliteProvider() { Name = "Voll", File = "x.db" });
		Assert.That(editor.ValidateInput(out message), Is.True);
		Assert.That(message, Is.Null);
	}


	/// <summary>Tests that changes of the input raise InputChanged once for each change and once for loading.</summary>
	[Test]
	public void Editor_InputChanged()
	{
		using IProviderEditor editor = new DefaultProviderEditor();
		int n = 0;
		editor.InputChanged += (s, e) => n++;

		editor.LoadFrom(new SqliteProvider() { Name = "A", File = "a.db" });
		Assert.That(n, Is.EqualTo(1));

		TextBox name = _All(editor.Control).OfType<TextBox>().First(m => m.Text == "A");
		name.Text = string.Empty;
		Assert.That(n, Is.EqualTo(2));
		Assert.That(editor.ValidateInput(out _), Is.False);

		_All(editor.Control).OfType<CheckBox>().First().Checked ^= true;
		_All(editor.Control).OfType<ComboBox>().First().SelectedIndex = 0;
		Assert.That(n, Is.GreaterThanOrEqualTo(3));
	}


	/// <summary>Tests that a clone resolves relative paths against the connection file of the original.</summary>
	[Test]
	public void Clone_ResolvesRelativePaths()
	{
		ConnectionFile file = ConnectionFile.Create(Path.Combine(_Dir, "conn.rqoon"));
		SqliteProvider p = new() { Name = "Rel", File = "rel.db" };
		file.Root.Add(p);

		IDbProvider clone = p.Clone();
		Assert.That(clone.Parent, Is.Null);
		Assert.That(clone.ConnectionString, Does.Contain(Path.Combine(_Dir, "rel.db")));
	}


	/// <summary>Tests the connection test with the input of an editor.</summary>
	[Test]
	public async Task Editor_TestConnection()
	{
		string path = Path.Combine(_Dir, "test.db");
		SqliteProvider p = new() { Name = "Test", File = path };
		using IProviderEditor editor = new DefaultProviderEditor();

		editor.LoadFrom(p);
		await Assert.CatchAsync<Exception>(() => editor.TestAsync(p));
		Assert.That(File.Exists(path), Is.False);

		_All(editor.Control).OfType<CheckBox>().First().Checked = true;
		await editor.TestAsync(p);

		Assert.That(File.Exists(path), Is.True);
		Assert.That(p.CreateIfMissing, Is.False);
	}
}
