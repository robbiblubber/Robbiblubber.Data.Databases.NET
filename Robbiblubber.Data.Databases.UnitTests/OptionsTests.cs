namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Spellbook;



/// <summary>This class tests <see cref="DbOptions"/>, <see cref="DbOptionsStore"/>, <see cref="DbProviderDescriptor.Options"/> and
///          the options of plug-ins (<see cref="PlugInHost.AddOptions(DbOptions, string?)"/>).</summary>
[TestFixture]
[NonParallelizable]
public class OptionsTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>File name of the store before the test.</summary>
	private string _FileName = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a temporary directory and lets the store use a file in it.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		_FileName = DbOptionsStore.FileName;
		DbOptionsStore.FileName = Path.Combine(_Dir, "sub", "rqoon.options");
	}


	/// <summary>Restores the file of the store and deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		DbOptionsStore.FileName = _FileName;
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the settings of options.</summary>
	[Test]
	public void Options_Settings()
	{
		IReadOnlyList<DbProviderSetting> s = new TestOptions().Settings;

		Assert.That(s.Select(m => m.Name), Is.EqualTo(new[] { "Label", "Enabled", "Limit", "Mode" }));
		Assert.That(s[0].IsRequired, Is.True);
		Assert.That(s[0].Text, Is.EqualTo("Label"));
		Assert.That(s[0].Description, Is.EqualTo("A text that must not be empty."));
		Assert.That(s[2].Group, Is.EqualTo("unittest:group.more"));
		Assert.That(s[2].GroupText, Is.EqualTo("More"));
		Assert.That(new TestOptions().Text, Is.Null);
	}


	/// <summary>Tests getting and setting values of options with <see cref="DbProviderSetting"/>.</summary>
	[Test]
	public void Options_Values()
	{
		TestOptions o = new() { Limit = 7, Mode = DbHistoryMode.ENCRYPTED };
		IReadOnlyList<DbProviderSetting> s = o.Settings;

		Assert.That(s[2].GetValue(o), Is.EqualTo(7));
		Assert.That(s[3].GetInvariantTexts(o), Is.EqualTo(new[] { "ENCRYPTED" }));

		s[1].SetValue(o, false);
		Assert.That(o.Enabled, Is.False);
	}


	/// <summary>Tests saving and loading options.</summary>
	[Test]
	public void Options_SaveLoad()
	{
		TestOptions o = new() { Label = "Hallo; Welt", Enabled = false, Limit = 42, Mode = DbHistoryMode.ENCRYPTED, Transient = "x" };
		DdnElement e = Ddn.Create();
		o.Save(e);

		Assert.That(e["Transient"].Exists, Is.False);

		TestOptions p = new();
		p.Load(Ddn.Create(e.ToString()));
		Assert.That(p.Label, Is.EqualTo("Hallo; Welt"));
		Assert.That(p.Enabled, Is.False);
		Assert.That(p.Limit, Is.EqualTo(42));
		Assert.That(p.Mode, Is.EqualTo(DbHistoryMode.ENCRYPTED));
		Assert.That(p.Transient, Is.Empty);
	}


	/// <summary>Tests that missing values keep their defaults when options are loaded.</summary>
	[Test]
	public void Options_LoadPartial()
	{
		DdnElement e = Ddn.Create();
		e.Set("Limit", 3);

		TestOptions p = new();
		p.Load(e);
		Assert.That(p.Limit, Is.EqualTo(3));
		Assert.That(p.Label, Is.EqualTo("default"));
		Assert.That(p.Enabled, Is.True);
	}


	/// <summary>Tests saving and loading options with the store.</summary>
	[Test]
	public void Store_SaveLoad()
	{
		Assert.That(DbOptionsStore.Load(new TestOptions(), DbOptionsStore.PROVIDERS, "x"), Is.False);

		DbOptionsStore.Save(new TestOptions() { Limit = 1 }, DbOptionsStore.PROVIDERS, "x");
		DbOptionsStore.Save(new TestOptions() { Limit = 2 }, DbOptionsStore.PROVIDERS, "y");
		DbOptionsStore.Save(new TestOptions() { Limit = 3 }, DbOptionsStore.PLUGINS, "x");
		DbOptionsStore.Save(new TestOptions() { Limit = 4, Label = "neu" }, DbOptionsStore.PROVIDERS, "x");
		Assert.That(File.Exists(DbOptionsStore.FileName), Is.True);

		TestOptions o = new();
		Assert.That(DbOptionsStore.Load(o, DbOptionsStore.PROVIDERS, "x"), Is.True);
		Assert.That(o.Limit, Is.EqualTo(4));
		Assert.That(o.Label, Is.EqualTo("neu"));

		Assert.That(DbOptionsStore.Load(o, DbOptionsStore.PROVIDERS, "y"), Is.True);
		Assert.That(o.Limit, Is.EqualTo(2));
		Assert.That(DbOptionsStore.Load(o, DbOptionsStore.PLUGINS, "x"), Is.True);
		Assert.That(o.Limit, Is.EqualTo(3));
		Assert.That(DbOptionsStore.Load(o, DbOptionsStore.PLUGINS, "y"), Is.False);
		Assert.That(o.Limit, Is.EqualTo(3));
	}


	/// <summary>Tests that the store reads a damaged file without errors and keeps the values that cannot be read.</summary>
	[Test]
	public void Store_DamagedFile()
	{
		Directory.CreateDirectory(Path.GetDirectoryName(DbOptionsStore.FileName)!);
		File.WriteAllText(DbOptionsStore.FileName, "providers { x { Limit = \"zehn\"; Label = ");

		TestOptions o = new();
		Assert.DoesNotThrow(() => DbOptionsStore.Load(o, DbOptionsStore.PROVIDERS, "x"));
		Assert.That(o.Limit, Is.EqualTo(10));

		DbOptionsStore.Save(new TestOptions() { Limit = 5 }, DbOptionsStore.PROVIDERS, "x");
		Assert.That(DbOptionsStore.Load(o, DbOptionsStore.PROVIDERS, "x"), Is.True);
		Assert.That(o.Limit, Is.EqualTo(5));
	}


	/// <summary>Tests the options of a provider type.</summary>
	[Test]
	public void Descriptor_Options()
	{
		DbOptionsStore.Save(new TestOptions() { Limit = 77 }, DbOptionsStore.PROVIDERS, TestOptionsProviderDescriptor.KEY);

		TestOptionsProviderDescriptor d = new();
		Assert.That(d.Created, Is.Zero);

		DbOptions? o = d.Options;
		Assert.That(o, Is.InstanceOf<TestOptions>());
		Assert.That(((TestOptions) o!).Limit, Is.EqualTo(77));
		Assert.That(d.Options, Is.SameAs(o));
		Assert.That(d.Created, Is.EqualTo(1));

		Assert.That(new TestProviderDescriptor().Options, Is.Null);
	}


	/// <summary>Tests the options of plug-ins.</summary>
	[Test]
	public void PlugInHost_AddOptions()
	{
		DbOptionsStore.Save(new TestOptions() { Label = "gespeichert" }, DbOptionsStore.PLUGINS, typeof(TestOptions).FullName!);

		using PlugInHost host = new("rqsh", null, _Dir);
		TestOptions all = new();
		TestOptions sqlite = new();

		host.AddOptions(all);
		host.AddOptions(sqlite, "sqlite");
		Assert.Throws<ArgumentException>(() => host.AddOptions(new TestOptions(), " "));
		Assert.Throws<ArgumentNullException>(() => host.AddOptions(null!));

		IReadOnlyList<PlugInOptions> options = host.Options;
		Assert.That(options, Has.Count.EqualTo(2));
		Assert.That(options[0].Options, Is.SameAs(all));
		Assert.That(options[0].ProviderKey, Is.Null);
		Assert.That(options[0].Name, Is.EqualTo(typeof(TestOptions).FullName));
		Assert.That(options[0].Text, Is.EqualTo(typeof(TestOptions).FullName));
		Assert.That(options[1].ProviderKey, Is.EqualTo("sqlite"));
		Assert.That(all.Label, Is.EqualTo("gespeichert"));
		Assert.That(sqlite.Label, Is.EqualTo("gespeichert"));

		all.Limit = 99;
		options[0].Save();
		TestOptions o = new();
		DbOptionsStore.Load(o, DbOptionsStore.PLUGINS, typeof(TestOptions).FullName!);
		Assert.That(o.Limit, Is.EqualTo(99));

		host.Dispose();
		Assert.That(host.Options, Is.Empty);
	}
}
