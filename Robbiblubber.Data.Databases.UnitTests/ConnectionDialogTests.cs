namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.MariaDb;
using Robbiblubber.Data.Databases.MySql;
using Robbiblubber.Data.Databases.MySqlBase;
using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests <see cref="ConnectionDialog"/>, <see cref="ConnectionSecretDialog"/> and
///          <see cref="DbProviderBase.SetBaseFile"/>.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class ConnectionDialogTests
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
		DbProviders.Register(new MariaDbProviderDescriptor());
		DbProviders.Register(new MySqlProviderDescriptor());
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


	/// <summary>Waits for a task and processes messages meanwhile.</summary>
	/// <typeparam name="T">Result type.</typeparam>
	/// <param name="task">Task.</param>
	/// <returns>Returns the result.</returns>
	private static T _Wait<T>(Task<T> task)
	{
		DateTime end = DateTime.Now.AddSeconds(30);

		while((!task.IsCompleted) && (DateTime.Now < end))
		{
			Application.DoEvents();
			Thread.Sleep(5);
		}
		return task.GetAwaiter().GetResult();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that a provider without connection file resolves relative paths against its base file, also in clones.</summary>
	[Test]
	public void SetBaseFile_ResolvesRelativePaths()
	{
		ConnectionFile file = ConnectionFile.Create(Path.Combine(_Dir, "conn" + ConnectionFile.FILE_EXTENSION));
		SqliteProvider p = new() { Name = "Rel", File = "rel.db" };

		Assert.That(p.ConnectionString, Does.Not.Contain(Path.Combine(_Dir, "rel.db")));

		p.SetBaseFile(file);
		Assert.That(p.ConnectionString, Does.Contain(Path.Combine(_Dir, "rel.db")));
		Assert.That(p.Clone().ConnectionString, Does.Contain(Path.Combine(_Dir, "rel.db")));

		ConnectionFile other = ConnectionFile.Create(Path.Combine(_Dir, "sub", "other" + ConnectionFile.FILE_EXTENSION));
		other.Root.Add(p);
		Assert.That(p.ConnectionString, Does.Contain(Path.Combine(_Dir, "sub", "rel.db")));
	}


	/// <summary>Tests the defaults of a new connection and the change of the type.</summary>
	[Test]
	public void New_DefaultsAndType()
	{
		ConnectionFile file = ConnectionFile.Create(Path.Combine(_Dir, "secret" + ConnectionFile.FILE_EXTENSION));
		file.SetSecret("geheim");

		using ConnectionDialog d = new(file, "sqlite");
		Assert.That(d.IsNew, Is.True);
		Assert.That(d.Provider, Is.InstanceOf<SqliteProvider>());
		Assert.That(d._TypeList.Enabled, Is.True);
		Assert.That(d._TypeList.Items.Count, Is.GreaterThanOrEqualTo(2));
		Assert.That(d.Provider!.SaveSecrets, Is.True);
		Assert.That(d.Provider.HistoryMode, Is.EqualTo(DbHistoryMode.ENCRYPTED));

		d.Provider.Name = "Kept";
		d._CurrentEditor!.LoadFrom(d.Provider);

		d._TypeList.SelectedItem = DbProviders.Find(TestProviderDescriptor.KEY);
		Assert.That(d.Provider, Is.InstanceOf<TestProvider>());
		Assert.That(d.Provider.Name, Is.EqualTo("Kept"));
		Assert.That(d.Provider.SaveSecrets, Is.True);

		((TestProvider) d.Provider).Timeout = 7;
		d._CurrentEditor.LoadFrom(d.Provider);
		((TestProvider) d.Provider).Timeout = 1;
		Assert.That(d._Accept(), Is.True);
		Assert.That(((TestProvider) d.Provider).Timeout, Is.EqualTo(7));

		using ConnectionDialog plain = new((ConnectionFile?) null, "sqlite");
		Assert.That(plain.Provider!.SaveSecrets, Is.False);
		Assert.That(plain.Provider.HistoryMode, Is.EqualTo(DbHistoryMode.PLAIN));
	}


	/// <summary>Tests that the settings that have been entered are taken over when the type changes.</summary>
	[Test]
	public void New_TypeChangeKeepsSettings()
	{
		MariaDbProvider maria = new() { Host = "db", Port = 3307, Username = "alex", SslMode = MySqlBaseSslMode.REQUIRED, ServerSpn = "mysql/db" };
		MySqlProvider my = new();
		ConnectionDialog._TakeOverSettings(maria, my);
		Assert.That(my.Host, Is.EqualTo("db"));
		Assert.That(my.Port, Is.EqualTo(3307));
		Assert.That(my.Username, Is.EqualTo("alex"));
		Assert.That(my.SslMode, Is.EqualTo(MySqlBaseSslMode.REQUIRED));

		my = new() { Port = 3310 };
		ConnectionDialog._TakeOverSettings(new MariaDbProvider() { Host = "x" }, my);
		Assert.That(my.Port, Is.EqualTo(3310));

		TestProvider t = new() { Timeout = 7 };
		ConnectionDialog._TakeOverSettings(maria, t);
		Assert.That(t.Timeout, Is.EqualTo(7));

		using ConnectionDialog d = new((ConnectionFile?) null, "sqlite");
		d._TypeList.SelectedItem = DbProviders.Find(MariaDbProviderDescriptor.KEY);
		d.Provider!.Name = "Kept";
		((MariaDbProvider) d.Provider).Host = "db";
		((MariaDbProvider) d.Provider).Port = 3307;
		d._CurrentEditor!.LoadFrom(d.Provider);

		d._TypeList.SelectedItem = DbProviders.Find(MySqlProviderDescriptor.KEY);
		Assert.That(d.Provider, Is.InstanceOf<MySqlProvider>());
		Assert.That(d.Provider.Name, Is.EqualTo("Kept"));
		Assert.That(((MySqlProvider) d.Provider).Host, Is.EqualTo("db"));
		Assert.That(((MySqlProvider) d.Provider).Port, Is.EqualTo(3307));
	}


	/// <summary>Tests that the type list draws the images of the providers.</summary>
	[Test]
	public void New_TypeImages()
	{
		using ConnectionDialog d = new((ConnectionFile?) null, "sqlite");
		d.CreateControl();

		Assert.That(d._TypeList.DrawMode, Is.EqualTo(DrawMode.OwnerDrawFixed));
		Assert.That(d._TypeList.ItemHeight, Is.GreaterThanOrEqualTo(d.LogicalToDeviceUnits(18)));

		using Bitmap b = new(200, d._TypeList.ItemHeight);
		using Graphics g = Graphics.FromImage(b);
		Assert.DoesNotThrow(() => d._DrawTypeItem(new DrawItemEventArgs(g, d._TypeList.Font, new Rectangle(0, 0, 200, b.Height), 0, DrawItemState.Selected)));
		Assert.DoesNotThrow(() => d._DrawTypeItem(new DrawItemEventArgs(g, d._TypeList.Font, new Rectangle(0, 0, 200, b.Height), -1, DrawItemState.None)));
	}


	/// <summary>Tests editing an existing connection.</summary>
	[Test]
	public void Edit_ChangesProviderOnAccept()
	{
		SqliteProvider p = new() { Name = "Alt", File = "alt.db" };

		using ConnectionDialog d = new(p);
		Assert.That(d.IsNew, Is.False);
		Assert.That(d.Provider, Is.SameAs(p));
		Assert.That(d._TypeList.Enabled, Is.False);
		Assert.That(d._TypeList.Items.Count, Is.EqualTo(1));

		SqliteProvider input = new() { Name = "Neu", File = "neu.db" };
		d._CurrentEditor!.LoadFrom(input);
		Assert.That(p.Name, Is.EqualTo("Alt"));

		Assert.That(d._Accept(), Is.True);
		Assert.That(p.Name, Is.EqualTo("Neu"));
		Assert.That(p.File, Is.EqualTo("neu.db"));
	}


	/// <summary>Tests that OK is enabled only for a valid input and the status tells what is missing.</summary>
	[Test]
	public void New_OKOnlyForValidInput()
	{
		using ConnectionDialog d = new((ConnectionFile?) null, "sqlite");
		Assert.That(d._OKButton.Enabled, Is.False);
		Assert.That(d._StatusText, Is.Not.Empty);

		d._CurrentEditor!.LoadFrom(new SqliteProvider() { Name = "A", File = "a.db" });
		Assert.That(d._OKButton.Enabled, Is.True);
		Assert.That(d._StatusText, Is.Empty);

		TextBox name = _All(d._CurrentEditor.Control).OfType<TextBox>().First(m => m.Text == "A");
		name.Text = "  ";
		Assert.That(d._OKButton.Enabled, Is.False);
		Assert.That(d._StatusText, Is.Not.Empty);
		Assert.That(d._Accept(), Is.False);

		name.Text = "B";
		Assert.That(d._OKButton.Enabled, Is.True);
	}


	/// <summary>Tests the input of a new password.</summary>
	[Test]
	public void Secret_Set()
	{
		ConnectionFile file = ConnectionFile.Create(Path.Combine(_Dir, "conn" + ConnectionFile.FILE_EXTENSION));
		using ConnectionSecretDialog d = new(file, false);
		Assert.That(d._OKButton.Enabled, Is.False);

		d._PasswordBox.Text = "geheim";
		Assert.That(d._OKButton.Enabled, Is.False);
		d._ConfirmBox.Text = "geh";
		Assert.That(d._OKButton.Enabled, Is.False);
		Assert.That(d._ErrorText, Is.Empty);
		d._ConfirmBox.Text = "gex";
		Assert.That(d._OKButton.Enabled, Is.False);
		Assert.That(d._ErrorText, Is.Not.Empty);
		d._ConfirmBox.Text = "geheim";
		Assert.That(d._OKButton.Enabled, Is.True);
		Assert.That(d._ErrorText, Is.Empty);

		d._PasswordBox.Text = d._ConfirmBox.Text = string.Empty;
		Assert.That(_Wait(d._AcceptAsync()), Is.False);
		Assert.That(d._ErrorText, Is.Not.Empty);

		d._PasswordBox.Text = "geheim";
		d._ConfirmBox.Text = "anders";
		Assert.That(_Wait(d._AcceptAsync()), Is.False);
		Assert.That(d.Secret, Is.Null);

		d._ConfirmBox.Text = "geheim";
		Assert.That(_Wait(d._AcceptAsync()), Is.True);
		Assert.That(d.Secret, Is.EqualTo("geheim"));
		Assert.That(file.IsEncrypted, Is.False);
	}


	/// <summary>Tests unlocking a file with a wrong and a correct password.</summary>
	[Test]
	public void Secret_Unlock()
	{
		ConnectionFile file = ConnectionFile.Create(Path.Combine(_Dir, "conn" + ConnectionFile.FILE_EXTENSION));
		file.Root.Add(new SqliteProvider() { Name = "X", File = "x.db" });
		file.SetSecret("geheim");
		file.SaveAsync().GetAwaiter().GetResult();

		ConnectionFile locked = ConnectionFile.LoadAsync(file.Path).GetAwaiter().GetResult();
		using ConnectionSecretDialog d = new(locked, true);
		Assert.That(d._OKButton.Enabled, Is.False);

		d._PasswordBox.Text = "falsch";
		Assert.That(d._OKButton.Enabled, Is.True);
		Assert.That(_Wait(d._AcceptAsync()), Is.False);
		Assert.That(locked.IsLocked, Is.True);
		Assert.That(d._ErrorText, Is.Not.Empty);
		Assert.That(d._PasswordBox.Enabled, Is.True);

		d._PasswordBox.Text = "geheim";
		Assert.That(_Wait(d._AcceptAsync()), Is.True);
		Assert.That(locked.IsLocked, Is.False);
		Assert.That(locked.Root.Find("X"), Is.Not.Null);
	}
}
