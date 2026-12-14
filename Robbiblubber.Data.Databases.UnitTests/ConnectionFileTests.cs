namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Spellbook;



/// <summary>This class tests <see cref="ConnectionFile"/> and <see cref="ConnectionFolder"/>.</summary>
[TestFixture]
public class ConnectionFileTests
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
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a file with a folder structure.</summary>
	/// <param name="name">File name.</param>
	/// <returns>Returns the file.</returns>
	private ConnectionFile _CreateFile(string name)
	{
		ConnectionFile rval = ConnectionFile.Create(Path.Combine(_Dir, name + ".rqoon"));

		rval.Root.Add(new TestProvider() { Name = "Lokal", Timeout = 5 });
		ConnectionFolder prod = rval.Root.AddFolder("Produktion");
		prod.Add(new TestProvider() { Name = "Haupt", Password = "geheim", SaveSecrets = true });
		prod.AddFolder("Leer");

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that an unencrypted file survives saving and loading.</summary>
	[Test]
	public async Task SaveLoad_Plain()
	{
		ConnectionFile file = _CreateFile("plain");
		string id = file.GetProviders().First().Id;

		Assert.That(file.IsModified, Is.True);
		await file.SaveAsync();
		Assert.That(file.IsModified, Is.False);
		Assert.That(File.Exists(file.Path + ".tmp"), Is.False);

		ConnectionFile loaded = await ConnectionFile.LoadAsync(file.Path);
		Assert.That(loaded.IsEncrypted, Is.False);
		Assert.That(loaded.IsLocked, Is.False);
		Assert.That(loaded.IsModified, Is.False);
		Assert.That(loaded.Root.Items, Has.Count.EqualTo(2));

		TestProvider lokal = (TestProvider) loaded.Root.Items[0];
		Assert.That(lokal.Name, Is.EqualTo("Lokal"));
		Assert.That(lokal.Timeout, Is.EqualTo(5));
		Assert.That(lokal.Id, Is.EqualTo(id));
		Assert.That(lokal.Parent, Is.SameAs(loaded.Root));

		ConnectionFolder prod = (ConnectionFolder) loaded.Root.Items[1];
		Assert.That(prod.Name, Is.EqualTo("Produktion"));
		Assert.That(prod.File, Is.SameAs(loaded));
		Assert.That(((TestProvider) prod.Items[0]).Password, Is.EqualTo("geheim"));
		Assert.That(((ConnectionFolder) prod.Items[1]).Items, Is.Empty);
	}


	/// <summary>Tests that an encrypted file is locked after loading and can be unlocked with the right secret only.</summary>
	[Test]
	public async Task SaveLoad_Encrypted()
	{
		ConnectionFile file = _CreateFile("encrypted");
		file.SetSecret("Sesam öffne dich");
		await file.SaveAsync();

		string text = await File.ReadAllTextAsync(file.Path);
		Assert.That(text, Does.Not.Contain("geheim"));
		Assert.That(text, Does.Not.Contain("Produktion"));

		ConnectionFile loaded = await ConnectionFile.LoadAsync(file.Path);
		Assert.That(loaded.IsEncrypted, Is.True);
		Assert.That(loaded.IsLocked, Is.True);
		Assert.That(loaded.IsSingleConnection, Is.False);
		Assert.Throws<InvalidOperationException>(() => _ = loaded.Root);

		Assert.That(await loaded.UnlockAsync("falsch"), Is.False);
		Assert.That(loaded.IsLocked, Is.True);

		Assert.That(await loaded.UnlockAsync("Sesam öffne dich"), Is.True);
		Assert.That(loaded.IsLocked, Is.False);
		Assert.That(loaded.Root.Find("Produktion/Haupt"), Is.InstanceOf<TestProvider>());

		loaded.Lock();
		Assert.That(loaded.IsLocked, Is.True);
	}


	/// <summary>Tests that derived keys depend on the purpose and the secret and are stable.</summary>
	[Test]
	public async Task DeriveKey_IsStablePerPurpose()
	{
		ConnectionFile file = _CreateFile("keys");
		Assert.Throws<InvalidOperationException>(() => file.DeriveKey("history"));

		file.SetSecret("abc");
		byte[] history = file.DeriveKey("history");
		byte[] other = file.DeriveKey("other");
		await file.SaveAsync();

		ConnectionFile loaded = await ConnectionFile.LoadAsync(file.Path);
		await loaded.UnlockAsync("abc");

		Assert.That(history, Has.Length.EqualTo(32));
		Assert.That(other, Is.Not.EqualTo(history));
		Assert.That(loaded.DeriveKey("history"), Is.EqualTo(history));

		loaded.SetSecret("abc");
		Assert.That(loaded.DeriveKey("history"), Is.Not.EqualTo(history));
	}


	/// <summary>Tests removing the encryption.</summary>
	[Test]
	public async Task SetSecret_Null_RemovesEncryption()
	{
		ConnectionFile file = _CreateFile("decrypt");
		file.SetSecret("abc");
		await file.SaveAsync();

		file.SetSecret(null);
		await file.SaveAsync();

		ConnectionFile loaded = await ConnectionFile.LoadAsync(file.Path);
		Assert.That(loaded.IsEncrypted, Is.False);
		Assert.That(loaded.IsLocked, Is.False);
	}


	/// <summary>Tests that a damaged file is rejected.</summary>
	[Test]
	public async Task Load_Damaged_Throws()
	{
		string path = Path.Combine(_Dir, "damaged.rqoon");
		DdnElement doc = Ddn.Create();
		doc.Set("version", 1);
		doc.Set("encrypted", true);
		doc.Set("salt", "%%%");
		doc.Set("data", string.Empty);
		await File.WriteAllTextAsync(path, doc.ToString());

		await Assert.ThrowsAsync<InvalidDataException>(() => ConnectionFile.LoadAsync(path));
	}


	/// <summary>Tests the detection of single connections.</summary>
	[Test]
	public void IsSingleConnection()
	{
		ConnectionFile file = ConnectionFile.Create(Path.Combine(_Dir, "single.rqoon"));
		Assert.That(file.IsSingleConnection, Is.False);

		file.Root.Add(new TestProvider() { Name = "Einzel" });
		Assert.That(file.IsSingleConnection, Is.True);

		file.Root.AddFolder("Ordner");
		Assert.That(file.IsSingleConnection, Is.False);
	}


	/// <summary>Tests finding providers by path.</summary>
	[Test]
	public void Find_ByPath()
	{
		ConnectionFile file = _CreateFile("find");

		Assert.That(file.Root.Find("lokal")?.Name, Is.EqualTo("Lokal"));
		Assert.That(file.Root.Find("PRODUKTION/haupt")?.Name, Is.EqualTo("Haupt"));
		Assert.That(file.Root.Find("Produktion/Fehlt"), Is.Null);
		Assert.That(file.Root.Find("Produktion"), Is.Null);
		Assert.That(file.Root.Find(string.Empty), Is.Null);
	}


	/// <summary>Tests moving items.</summary>
	[Test]
	public void Move_Items()
	{
		ConnectionFile file = _CreateFile("move");
		ConnectionFolder prod = (ConnectionFolder) file.Root.Items[1];
		ConnectionFolder leer = (ConnectionFolder) prod.Items[1];
		IDbProvider lokal = (IDbProvider) file.Root.Items[0];
		int changed = 0;
		file.Root.ItemsChanged += (_, _) => changed++;

		file.Root.Move(lokal, 99);
		Assert.That(file.Root.Items, Is.EqualTo(new IConnectionItem[] { prod, lokal }));

		file.Root.Move(lokal, -5);
		Assert.That(file.Root.Items, Is.EqualTo(new IConnectionItem[] { lokal, prod }));

		leer.Move(lokal, 0);
		Assert.That(lokal.Parent, Is.SameAs(leer));
		Assert.That(file.Root.Items, Is.EqualTo(new IConnectionItem[] { prod }));
		Assert.That(file.Root.Find("Produktion/Leer/Lokal"), Is.SameAs(lokal));
		Assert.That(changed, Is.EqualTo(3));

		Assert.Throws<InvalidOperationException>(() => leer.Move(prod, 0));
		Assert.Throws<InvalidOperationException>(() => prod.Move(file.Root, 0));
	}


	/// <summary>Tests that providers can be part of one file only.</summary>
	[Test]
	public void Add_ProviderTwice_Throws()
	{
		ConnectionFile file = _CreateFile("twice");
		IDbProvider lokal = (IDbProvider) file.Root.Items[0];

		Assert.Throws<InvalidOperationException>(() => file.Root.Add(lokal));
		Assert.That(file.Root.Remove(lokal), Is.True);
		Assert.That(lokal.Parent, Is.Null);
		Assert.DoesNotThrow(() => file.Root.Add(lokal));
	}


	/// <summary>Tests that unknown providers survive saving and loading.</summary>
	[Test]
	public async Task SaveLoad_KeepsUnknownProviders()
	{
		string path = Path.Combine(_Dir, "unknown.rqoon");
		DdnElement doc = Ddn.Create();
		DdnElement cn = doc.Element("content").Element("items").Element("0").Element("connection");
		doc.Set("version", 1);
		cn.Set("provider", "does.not.exist");
		cn.Set("id", "x1");
		cn.Set("Name", "Fremd");
		cn.Set("server", "db.example.org");
		await File.WriteAllTextAsync(path, doc.ToString());

		ConnectionFile file = await ConnectionFile.LoadAsync(path);
		Assert.That(file.Root.Items, Has.Count.EqualTo(1));
		Assert.That(file.Root.Find("Fremd")?.Descriptor.IsAvailable, Is.False);

		file.Root.AddFolder("Neu");
		await file.SaveAsync();

		ConnectionFile loaded = await ConnectionFile.LoadAsync(path);
		IDbProvider p = loaded.Root.Find("Fremd")!;
		Assert.That(p.Id, Is.EqualTo("x1"));
		Assert.That(await File.ReadAllTextAsync(path), Does.Contain("db.example.org"));
	}
}
