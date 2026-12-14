namespace Robbiblubber.Data.Databases.UnitTests;

using System.Reflection;
using System.Runtime.Loader;

using Robbiblubber.Data.Databases.PlugIns.GuidSupport;
using Robbiblubber.Data.Databases.Sqlite;
using Robbiblubber.Data.Databases.Sqlite.Controls;



/// <summary>This class tests <see cref="DbProviderLoader"/> and <see cref="ComponentLoadContext"/>.</summary>
[TestFixture][NonParallelizable]
public class DbProviderLoaderTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>File name of the SQLite provider.</summary>
	private const string _SQLITE = "Robbiblubber.Data.Databases.Sqlite.dll";

	/// <summary>File name of the Windows extension of the SQLite provider.</summary>
	private const string _SQLITE_CONTROLS = "Robbiblubber.Data.Databases.Sqlite.Controls.dll";

	/// <summary>File name of the plug-in GUID Support.</summary>
	private const string _PLUGIN = "Robbiblubber.Data.Databases.PlugIns.GuidSupport.dll";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary application directory.</summary>
	private string _Dir = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Copies an assembly of the test directory.</summary>
	/// <param name="file">File name.</param>
	/// <param name="directory">Target directory.</param>
	/// <returns>Returns the path of the copy.</returns>
	private static string _Copy(string file, string directory)
	{
		Directory.CreateDirectory(directory);
		string rval = Path.Combine(directory, file);
		File.Copy(Path.Combine(AppContext.BaseDirectory, file), rval, true);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the temporary directory and makes sure that the SQLite assemblies are loaded.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);

		Assert.That(typeof(SqliteProviderDescriptor).Assembly, Is.Not.Null);
		Assert.That(typeof(SqliteVisuals).Assembly, Is.Not.Null);
		Assert.That(typeof(GuidSupportPlugIn).Assembly, Is.Not.Null);
	}


	/// <summary>Deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		try
		{
			Directory.Delete(_Dir, true);
		}
		catch(Exception) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that an assembly in the application directory whose name has been loaded is taken from the default
	///          context and searched.</summary>
	[Test]
	public void Load_Flat_UsesLoadedAssembly()
	{
		string path = _Copy(_SQLITE, _Dir);
		List<Assembly> discovered = [];

		IReadOnlyList<DbProviderAssembly> rval = DbProviderLoader.Load(_Dir, false, m => discovered.Add(m));
		Assert.Multiple(() =>
		{
			Assert.That(rval, Has.Count.EqualTo(1));
			Assert.That(rval[0].Path, Is.EqualTo(Path.GetFullPath(path)).IgnoreCase);
			Assert.That(rval[0].Package, Is.Null);
			Assert.That(rval[0].State, Is.EqualTo(DbProviderAssemblyState.LOADED));
			Assert.That(rval[0].Assembly, Is.SameAs(typeof(SqliteProviderDescriptor).Assembly));
			Assert.That(discovered, Is.EqualTo(new[] { typeof(SqliteProviderDescriptor).Assembly }));
			Assert.That(DbProviderLoader.Assemblies, Does.Contain(rval[0]));
			Assert.That(DbProviders.Find("sqlite"), Is.Not.Null);
		});
	}


	/// <summary>Tests that assemblies that have been found are not loaded again.</summary>
	[Test]
	public void Load_Twice()
	{
		_Copy(_SQLITE, _Dir);

		Assert.That(DbProviderLoader.Load(_Dir), Has.Count.EqualTo(1));
		Assert.That(DbProviderLoader.Load(_Dir), Is.Empty);
	}


	/// <summary>Tests that plug-ins are left to the plug-in manager.</summary>
	[Test]
	public void Load_SkipsPlugIns()
	{
		_Copy(_PLUGIN, _Dir);
		_Copy(_PLUGIN, Path.Combine(_Dir, DbProviderLoader.DIRECTORY_NAME, "Guid"));

		Assert.That(DbProviderLoader.Load(_Dir), Is.Empty);
	}


	/// <summary>Tests that assemblies for Windows are loaded only if extensions are requested.</summary>
	/// <param name="extensions">Determines if extensions are requested.</param>
	[TestCase(true)]
	[TestCase(false)]
	public void Load_Extensions(bool extensions)
	{
		_Copy(_SQLITE, _Dir);
		_Copy(_SQLITE_CONTROLS, _Dir);

		IReadOnlyList<DbProviderAssembly> rval = DbProviderLoader.Load(_Dir, extensions);
		Assert.That(rval.Select(m => Path.GetFileName(m.Path)), Is.EqualTo(extensions ? new[] { _SQLITE, _SQLITE_CONTROLS } : new[] { _SQLITE }));
		Assert.That(rval.All(m => m.State == DbProviderAssemblyState.LOADED), Is.True);
	}


	/// <summary>Tests that an assembly in a package whose name has been loaded already is skipped.</summary>
	[Test]
	public void Load_Package_Duplicate()
	{
		_Copy(_SQLITE, Path.Combine(_Dir, DbProviderLoader.DIRECTORY_NAME, "Sqlite"));

		IReadOnlyList<DbProviderAssembly> rval = DbProviderLoader.Load(_Dir);
		Assert.Multiple(() =>
		{
			Assert.That(rval, Has.Count.EqualTo(1));
			Assert.That(rval[0].Package, Is.EqualTo("Sqlite"));
			Assert.That(rval[0].State, Is.EqualTo(DbProviderAssemblyState.DUPLICATE));
			Assert.That(rval[0].Assembly, Is.Null);
			Assert.That(rval[0].Message, Is.Not.Null.And.Not.Empty);
		});
	}


	/// <summary>Tests that a file that is no .NET assembly fails without an exception.</summary>
	[Test]
	public void Load_Package_NotNet()
	{
		string dir = Path.Combine(_Dir, DbProviderLoader.DIRECTORY_NAME, "Broken");
		Directory.CreateDirectory(dir);
		File.WriteAllBytes(Path.Combine(dir, "Robbiblubber.Data.Databases.Broken.dll"), [ 1, 2, 3, 4 ]);
		File.WriteAllText(Path.Combine(dir, "other.dll"), "not searched");

		IReadOnlyList<DbProviderAssembly> rval = DbProviderLoader.Load(_Dir);
		Assert.Multiple(() =>
		{
			Assert.That(rval, Has.Count.EqualTo(1));
			Assert.That(rval[0].State, Is.EqualTo(DbProviderAssemblyState.FAILED));
			Assert.That(rval[0].Message, Is.Not.Null.And.Not.Empty);
		});
	}


	/// <summary>Tests that a component load context loads its own copy of an assembly and shares the assemblies of the
	///          application.</summary>
	[Test]
	public void Context_SharesApplicationAssemblies()
	{
		string path = _Copy(_SQLITE, Path.Combine(_Dir, "component"));
		ComponentLoadContext context = new("test", Path.GetDirectoryName(path)!, [ path ], _Dir);

		Assembly a = context.LoadFromAssemblyPath(path);
		Type? t = a.GetType(typeof(SqliteProviderDescriptor).FullName!);
		Assert.Multiple(() =>
		{
			Assert.That(a, Is.Not.SameAs(typeof(SqliteProviderDescriptor).Assembly));
			Assert.That(AssemblyLoadContext.GetLoadContext(a), Is.SameAs(context));
			Assert.That(context.Find(a.GetName().Name!), Is.SameAs(a));
			Assert.That(context.Directory, Is.EqualTo(Path.GetFullPath(Path.GetDirectoryName(path)!)));
			Assert.That(t, Is.Not.Null);
			Assert.That(typeof(DbProviderDescriptor).IsAssignableFrom(t), Is.True);
			Assert.That(t, Is.Not.SameAs(typeof(SqliteProviderDescriptor)));
		});
	}
}
