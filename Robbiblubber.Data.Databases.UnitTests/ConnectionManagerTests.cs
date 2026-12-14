namespace Robbiblubber.Data.Databases.UnitTests;



/// <summary>This class tests <see cref="ConnectionManager"/> and <see cref="DdnConnectionListStore"/>.</summary>
[TestFixture]
public class ConnectionManagerTests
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

	/// <summary>Creates and saves a file with one connection.</summary>
	/// <param name="name">File name.</param>
	/// <returns>Returns the file.</returns>
	private async Task<ConnectionFile> _CreateFileAsync(string name)
	{
		ConnectionFile rval = ConnectionFile.Create(Path.Combine(_Dir, name + ".rqoon"));

		rval.Root.Add(new TestProvider() { Name = name });
		await rval.SaveAsync();

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the ddn store keeps the list in its order.</summary>
	[Test]
	public void DdnStore_SaveLoad()
	{
		DdnConnectionListStore store = new(Path.Combine(_Dir, "sub", "connection.files"));

		Assert.That(store.Load(), Is.Empty);

		store.Save(new[] { "c:/b.rqoon", "/home/a.rqoon" });
		Assert.That(store.Load(), Is.EqualTo(new[] { "c:/b.rqoon", "/home/a.rqoon" }));

		store.Save(Array.Empty<string>());
		Assert.That(store.Load(), Is.Empty);
	}


	/// <summary>Tests adding, moving and removing files.</summary>
	[Test]
	public async Task AddMoveRemove_UpdatesStore()
	{
		_MemoryStore store = new();
		ConnectionManager mgr = new(store);
		ConnectionFile a = await _CreateFileAsync("a");
		ConnectionFile b = await _CreateFileAsync("b");
		ConnectionFile c = await _CreateFileAsync("c");
		int changed = 0;
		mgr.FilesChanged += (_, _) => changed++;

		mgr.Add(a);
		mgr.Add(b);
		mgr.Add(c, 0);
		Assert.That(mgr.Files, Is.EqualTo(new[] { c, a, b }));
		Assert.That(store.Paths, Is.EqualTo(new[] { c.Path, a.Path, b.Path }));
		Assert.Throws<InvalidOperationException>(() => mgr.Add(a));

		mgr.Move(c, 99);
		Assert.That(mgr.Files, Is.EqualTo(new[] { a, b, c }));
		mgr.Move(c, 1);
		Assert.That(mgr.Files, Is.EqualTo(new[] { a, c, b }));
		Assert.That(store.Paths, Is.EqualTo(new[] { a.Path, c.Path, b.Path }));

		Assert.That(mgr.Remove(a), Is.True);
		Assert.That(mgr.Remove(a), Is.False);
		Assert.That(mgr.Files, Is.EqualTo(new[] { c, b }));
		Assert.That(store.Paths, Is.EqualTo(new[] { c.Path, b.Path }));
		Assert.That(File.Exists(a.Path), Is.True);

		Assert.That(changed, Is.EqualTo(6));
	}


	/// <summary>Tests renaming files: the file is moved on disk and keeps its position in the list.</summary>
	[Test]
	public async Task MoveFile_RenamesFile()
	{
		_MemoryStore store = new();
		ConnectionManager mgr = new(store);
		ConnectionFile a = await _CreateFileAsync("a");
		ConnectionFile b = await _CreateFileAsync("b");
		string old = a.Path;
		int changed = 0;

		mgr.Add(a);
		mgr.Add(b);
		a.Changed += (_, _) => changed++;

		mgr.MoveFile(a, Path.Combine(_Dir, "renamed.rqoon"));
		Assert.That(a.Path, Is.EqualTo(Path.Combine(_Dir, "renamed.rqoon")));
		Assert.That(a.Name, Is.EqualTo("renamed"));
		Assert.That(File.Exists(old), Is.False);
		Assert.That(File.Exists(a.Path), Is.True);
		Assert.That(mgr.Files, Is.EqualTo(new[] { a, b }));
		Assert.That(store.Paths, Is.EqualTo(new[] { a.Path, b.Path }));
		Assert.That(changed, Is.EqualTo(1));

		mgr.MoveFile(a, Path.Combine(_Dir, "Renamed.rqoon"));
		Assert.That(a.Name, Is.EqualTo("Renamed"));
		Assert.That(store.Paths, Is.EqualTo(new[] { a.Path, b.Path }));

		Assert.Throws<InvalidOperationException>(() => mgr.MoveFile(a, b.Path));
		File.WriteAllText(Path.Combine(_Dir, "taken.rqoon"), string.Empty);
		Assert.Throws<IOException>(() => mgr.MoveFile(a, Path.Combine(_Dir, "taken.rqoon")));
		Assert.That(a.Name, Is.EqualTo("Renamed"));

		ConnectionFile c = await _CreateFileAsync("c");
		Assert.Throws<ArgumentException>(() => mgr.MoveFile(c, Path.Combine(_Dir, "d.rqoon")));

		ConnectionFile loaded = await ConnectionFile.LoadAsync(a.Path);
		Assert.That(loaded.Root.Items[0].Name, Is.EqualTo("a"));
	}


	/// <summary>Tests that files that cannot be loaded are reported and kept in the store.</summary>
	[Test]
	public async Task Load_KeepsMissingFiles()
	{
		ConnectionFile a = await _CreateFileAsync("a");
		ConnectionFile b = await _CreateFileAsync("b");
		string missing = Path.Combine(_Dir, "missing.rqoon");
		_MemoryStore store = new() { Paths = new[] { a.Path, missing, b.Path, a.Path } };
		ConnectionManager mgr = new(store);

		IReadOnlyList<(string Path, Exception Error)> errors = await mgr.LoadAsync();

		Assert.That(errors, Has.Count.EqualTo(1));
		Assert.That(errors[0].Path, Is.EqualTo(missing));
		Assert.That(mgr.Files.Select(m => m.Path), Is.EqualTo(new[] { a.Path, b.Path }));

		ConnectionFile c = await _CreateFileAsync("c");
		mgr.Add(c, 1);
		Assert.That(store.Paths, Is.EqualTo(new[] { a.Path, missing, c.Path, b.Path }));

		mgr.Move(mgr.Files[0], 2);
		Assert.That(store.Paths, Is.EqualTo(new[] { missing, c.Path, b.Path, a.Path }));
	}


	/// <summary>Tests finding providers across files.</summary>
	[Test]
	public async Task Find_AcrossFiles()
	{
		ConnectionManager mgr = new(new _MemoryStore());
		ConnectionFile single = await _CreateFileAsync("Einzel");
		ConnectionFile multi = ConnectionFile.Create(Path.Combine(_Dir, "Mehrere.rqoon"));
		multi.Root.AddFolder("Ordner").Add(new TestProvider() { Name = "Tief" });
		multi.Root.Add(new TestProvider() { Name = "Flach" });

		mgr.Add(single);
		mgr.Add(multi);

		Assert.That(mgr.Find("einzel")?.Name, Is.EqualTo("Einzel"));
		Assert.That(mgr.Find("Einzel/Einzel")?.Name, Is.EqualTo("Einzel"));
		Assert.That(mgr.Find("mehrere/ordner/tief")?.Name, Is.EqualTo("Tief"));
		Assert.That(mgr.Find("Mehrere/Flach")?.Name, Is.EqualTo("Flach"));
		Assert.That(mgr.Find("Mehrere"), Is.Null);
		Assert.That(mgr.Find("Fehlt/Flach"), Is.Null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _MemoryStore                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a connection list store in memory.</summary>
	private sealed class _MemoryStore: IConnectionListStore
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets the stored paths.</summary>
		public IReadOnlyList<string> Paths
		{
			get; set;
		} = Array.Empty<string>();



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IConnectionListStore                                                                             //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public IReadOnlyList<string> Load()
		{
			return Paths;
		}


		/// <inheritdoc/>
		public void Save(IReadOnlyList<string> paths)
		{
			Paths = paths.ToArray();
		}
	}
}
