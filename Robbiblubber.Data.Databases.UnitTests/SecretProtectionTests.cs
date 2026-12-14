namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Spellbook;



/// <summary>This class tests the protection of secrets in unencrypted connection files.</summary>
[TestFixture][SupportedOSPlatform("windows")]
public class SecretProtectionTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the test provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new TestProviderDescriptor());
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
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that saved secrets are protected and read again.</summary>
	[Test]
	public void Save_ProtectsSecrets()
	{
		TestProvider p = new() { Password = "geheim", SaveSecrets = true };
		DdnElement e = Ddn.Create();

		p.Save(e);
		Assert.That(e["Password"]["dpapi"].Exists, Is.True);
		Assert.That(e["Password"]["dpapi"].Value, Does.Not.Contain("geheim"));

		TestProvider q = (TestProvider) DbProviders.Load(e);
		Assert.That(q.Password, Is.EqualTo("geheim"));
	}


	/// <summary>Tests that empty secrets and other settings are not protected.</summary>
	[Test]
	public void Save_EmptyAndOtherSettings_Plain()
	{
		TestProvider p = new() { DataSource = "a.db", Password = string.Empty, SaveSecrets = true };
		DdnElement e = Ddn.Create();

		p.Save(e);
		Assert.That(e["Password"]["dpapi"].Exists, Is.False);
		Assert.That(e["DataSource"]["dpapi"].Exists, Is.False);
		Assert.That(e["DataSource"].Value, Is.EqualTo("a.db"));
	}


	/// <summary>Tests that the enhanced connection string is only protected if it contains secrets.</summary>
	[Test]
	public void Save_EnhancedConnectionString()
	{
		TestProvider p = new() { EnhancedConnectionString = "Data Source=b.db;Default Timeout=5", SaveSecrets = true };
		DdnElement e = Ddn.Create();

		p.Save(e);
		Assert.That(e["EnhancedConnectionString"]["dpapi"].Exists, Is.False);

		p.EnhancedConnectionString = "Data Source=b.db;Password=geheim";
		p.Save(e);
		Assert.That(e["EnhancedConnectionString"]["dpapi"].Exists, Is.True);
		Assert.That(((TestProvider) DbProviders.Load(e)).EnhancedConnectionString, Is.EqualTo("Data Source=b.db;Password=geheim"));

		p.SaveSecrets = false;
		p.Save(e);
		Assert.That(e["EnhancedConnectionString"]["dpapi"].Exists, Is.False);
		Assert.That(e["EnhancedConnectionString"].Value, Does.Contain("b.db").And.Not.Contain("geheim"));
	}


	/// <summary>Tests that plain secrets of older files are still read.</summary>
	[Test]
	public void Load_PlainSecret()
	{
		DdnElement e = Ddn.Create();
		e.Set("provider", "UnitTest");
		e.Set("Password", "alt");

		TestProvider p = (TestProvider) DbProviders.Load(e);
		Assert.That(p.Password, Is.EqualTo("alt"));

		p.SaveSecrets = true;
		p.Save(e);
		Assert.That(e["Password"]["dpapi"].Exists, Is.True);
	}


	/// <summary>Tests that a secret that cannot be read is loaded empty and saved again unchanged.</summary>
	[Test]
	public void Load_UnreadableSecret_IsKept()
	{
		TestProvider p = new() { Password = "geheim", SaveSecrets = true };
		DdnElement e = Ddn.Create();
		p.Save(e);
		e["Password"].Set("dpapi", "AAAA");

		TestProvider q = (TestProvider) DbProviders.Load(e);
		Assert.That(q.Password, Is.Empty);

		DdnElement f = Ddn.Create();
		q.Save(f);
		Assert.That(f["Password"]["dpapi"].Value, Is.EqualTo("AAAA"));

		q.Password = "neu";
		q.Save(f);
		Assert.That(f["Password"]["dpapi"].Value, Is.Not.EqualTo("AAAA"));
		Assert.That(((TestProvider) DbProviders.Load(f)).Password, Is.EqualTo("neu"));
	}


	/// <summary>Tests that secrets are not protected in encrypted connection files.</summary>
	[Test]
	public void Save_EncryptedFile_Plain()
	{
		ConnectionFile file = ConnectionFile.Create(Path.Combine(_Dir, "enc.rqoon"));
		file.SetSecret("abc");

		TestProvider p = new() { Password = "geheim", SaveSecrets = true };
		file.Root.Add(p);

		DdnElement e = Ddn.Create();
		p.Save(e);
		Assert.That(e["Password"]["dpapi"].Exists, Is.False);
		Assert.That(e["Password"].Value, Is.EqualTo("geheim"));
	}


	/// <summary>Tests that an unencrypted file does not contain saved secrets in plain text.</summary>
	[Test]
	public async Task SaveLoad_PlainFile()
	{
		ConnectionFile file = ConnectionFile.Create(Path.Combine(_Dir, "plain.rqoon"));
		file.Root.Add(new TestProvider() { Name = "Haupt", Password = "geheim", SaveSecrets = true });
		await file.SaveAsync();

		Assert.That(File.ReadAllText(file.Path), Does.Not.Contain("geheim"));

		ConnectionFile loaded = await ConnectionFile.LoadAsync(file.Path);
		Assert.That(((TestProvider) loaded.Root.Items[0]).Password, Is.EqualTo("geheim"));
	}
}
