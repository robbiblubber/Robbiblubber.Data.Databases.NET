namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This class tests Joey's sources: listing, searching and reading the files, the tools and the question before the
///          first read, storage, the instructions and the tab of the sources.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class JoeySourcesTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Folder of the sources in the temporary directory.</summary>
	private string _Root = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the temporary directory with a small project.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), $"rqoon-sources-{Guid.NewGuid():N}");
		_Root = Path.Combine(_Dir, "Shop");
		_Write("Shop/a.cs", "class A\n{\n    int customer_id;\n}\n");
		_Write("Shop/b.sql", "SELECT * FROM orders WHERE Customer_ID = 1;\n");
		_Write("Shop/readme.txt", "customer_id is the key\n");
		_Write("Shop/sub/c.cs", "// customer_id\n");
		_Write("Shop/bin/x.cs", "customer_id\n");
		_Write("Shop/.git/y.cs", "customer_id\n");
		_Write("Shop/data.cs", "customer_id\0binary");
		_Write("outside.cs", "customer_id\n");
		_Write("Other/Shop/z.sql", "SELECT 1;\n");
	}


	/// <summary>Deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		try { Directory.Delete(_Dir, true); }
		catch(Exception) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes a file in the temporary directory.</summary>
	/// <param name="name">Relative name.</param>
	/// <param name="text">Text.</param>
	private void _Write(string name, string text)
	{
		string path = Path.Combine(_Dir, name.Replace('/', Path.DirectorySeparatorChar));
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, text);
	}


	/// <summary>Creates the files of the folder Shop with the filter <c>*.cs; *.sql</c>.</summary>
	/// <returns>Returns the files.</returns>
	private _SourceFiles _CreateFiles()
	{
		return new _SourceFiles([new _Source(_Root, "*.cs; *.sql", "Shop application")]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The files of a folder are listed with the filter; build output, version control and other files are left out.</summary>
	[Test]
	public void SourceFiles_List()
	{
		_SourceFiles files = _CreateFiles();
		Assert.That(files._GetFiles().Select(m => m.Name), Is.EqualTo(new[] { "Shop/a.cs", "Shop/b.sql", "Shop/data.cs", "Shop/sub/c.cs" }));

		string list = files._List(null);
		Assert.That(list, Does.StartWith("Shop/a.cs (1 KB)\n"));
		Assert.That(list, Does.Not.Contain("bin").And.Not.Contain(".git").And.Not.Contain("readme"));
		Assert.That(files._List("*.sql"), Is.EqualTo("Shop/b.sql (1 KB)\n"));
		Assert.That(files._List("SUB"), Is.EqualTo("Shop/sub/c.cs (1 KB)\n"));
		Assert.That(files._List("Shop/sub/*"), Is.EqualTo("Shop/sub/c.cs (1 KB)\n"));
		Assert.That(files._List("*.java"), Is.EqualTo("No file found."));
		Assert.That(new _SourceFiles([new _Source(Path.Combine(_Dir, "missing"))])._List(null), Is.EqualTo("No file found."));
	}


	/// <summary>A search returns the lines with file name and line number; binary files are left out.</summary>
	[Test]
	public void SourceFiles_Search()
	{
		_SourceFiles files = _CreateFiles();
		Assert.That(files._Search("customer_id", null), Is.EqualTo("Shop/a.cs:3: int customer_id;\nShop/b.sql:1: SELECT * FROM orders WHERE Customer_ID = 1;\n" +
																   "Shop/sub/c.cs:1: // customer_id\n"));
		Assert.That(files._Search("customer_id", "*.cs"), Does.Not.Contain("b.sql"));
		Assert.That(files._Search("nothing like this", null), Is.EqualTo("Not found."));
		Assert.That(files._Search("  ", null), Is.EqualTo("No text given."));
	}


	/// <summary>Only files of the sources can be read, by their name or full path; lines are numbered and limited.</summary>
	[Test]
	public void SourceFiles_Read()
	{
		_SourceFiles files = _CreateFiles();
		Assert.That(files._Read("Shop/a.cs"), Is.EqualTo("Shop/a.cs, lines 1-4 of 4:\n1: class A\n2: {\n3:     int customer_id;\n4: }\n"));
		Assert.That(files._Read("shop\\a.cs", 3, 1), Is.EqualTo("Shop/a.cs, lines 3-3 of 4:\n3:     int customer_id;\n(more lines follow; read on with start 4)\n"));
		Assert.That(files._Read(Path.Combine(_Root, "sub", "c.cs")), Does.StartWith("Shop/sub/c.cs, lines 1-1 of 1:"));
		Assert.That(files._Read("Shop/a.cs", 9), Is.EqualTo("The file Shop/a.cs has only 4 lines."));
		Assert.That(files._Read("Shop/data.cs"), Does.Contain("not a text file"));

		Assert.That(files._Read("Shop/../outside.cs"), Does.StartWith("Not a file of the sources"));
		Assert.That(files._Read(Path.Combine(_Dir, "outside.cs")), Does.StartWith("Not a file of the sources"));
		Assert.That(files._Read("Shop/bin/x.cs"), Does.StartWith("Not a file of the sources"));
		Assert.That(files._Read("Shop/readme.txt"), Does.StartWith("Not a file of the sources"));
		Assert.That(files._Read("Shop/missing.cs"), Does.StartWith("Not a file of the sources"));

		string many = string.Join("\n", Enumerable.Range(1, 1000).Select(m => "line " + m));
		_Write("Shop/long.cs", many);
		Assert.That(files._Read("Shop/long.cs", 1, 5000), Does.Contain("lines 1-" + _SourceFiles._MAX_LINES + " of 1000"));
		Assert.That(files._Read("Shop/long.cs"), Does.Contain("lines 1-" + _SourceFiles._DEFAULT_LINES + " of 1000"));
	}


	/// <summary>Labels are unique; a file source is named by its file name.</summary>
	[Test]
	public void SourceFiles_Labels()
	{
		_SourceFiles files = new([new _Source(_Root, "*.cs"), new _Source(Path.Combine(_Dir, "Other", "Shop"), "*.sql"),
								  new _Source(Path.Combine(_Dir, "outside.cs"), string.Empty, "Line 1\nline 2")]);
		Assert.That(files._GetFiles().Select(m => m.Name), Is.EqualTo(new[] { "Shop/a.cs", "Shop/data.cs", "Shop/sub/c.cs", "Shop~2/z.sql", "outside.cs" }));
		Assert.That(files._Read("Shop~2/z.sql"), Does.Contain("1: SELECT 1;"));
		Assert.That(files._Read("outside.cs"), Does.Contain("1: customer_id"));
		Assert.That(files._Describe(), Is.EqualTo("- Shop (folder, files *.cs)\n- Shop~2 (folder, files *.sql)\n- outside.cs (file): Line 1 line 2\n"));
		Assert.That(new _SourceFiles([new _Source(Path.Combine(_Dir, "missing"), string.Empty, "Gone")])._Describe(), Is.EqualTo("- missing (not found): Gone\n"));
	}


	/// <summary>The tools of the sources are offered without the structure; the user is asked once per question.</summary>
	[Test]
	public void ChatTools_Sources()
	{
		int asked = 0;
		bool allow = false;
		using _ChatTools tools = new(null, null) { _Sources = _CreateFiles(), _AllowSources = m => { asked++; return Task.FromResult(allow); } };
		Assert.That(tools._HasSources, Is.True);
		Assert.That(tools._HasSchema, Is.False);
		Assert.That(tools._CanQuery, Is.False);
		Assert.That(tools._Create().Select(m => m.Name), Is.EqualTo(new[] { _ChatTools._LIST_FILES, _ChatTools._SEARCH_FILES, _ChatTools._READ_FILE }));

		Assert.That(tools._ListFilesAsync().GetAwaiter().GetResult(), Does.StartWith("Not allowed"));
		Assert.That(tools._ReadFileAsync("Shop/a.cs").GetAwaiter().GetResult(), Does.StartWith("Not allowed"));
		Assert.That(asked, Is.EqualTo(1));
		Assert.That(tools._Log, Does.Contain("list_files()").And.Contain("read_file(Shop/a.cs, 1, 0)"));

		allow = true;
		using _ChatTools next = new(null, null) { _Sources = _CreateFiles(), _AllowSources = m => { asked++; return Task.FromResult(allow); } };
		Assert.That(next._SearchFilesAsync("customer_id", "*.sql").GetAwaiter().GetResult(), Does.StartWith("Shop/b.sql:1:"));
		Assert.That(next._ReadFileAsync("Shop/a.cs", 3, 1).GetAwaiter().GetResult(), Does.Contain("3:     int customer_id;"));
		Assert.That(asked, Is.EqualTo(2));

		using _ChatTools none = new(null, null) { _Sources = new _SourceFiles([]) };
		Assert.That(none._HasSources, Is.False);
		Assert.That(none._Create(), Is.Empty);
	}


	/// <summary>Sources and the permission to read them without asking are stored with the connection.</summary>
	[Test]
	public void Store_Sources()
	{
		_ConnectionStore store = new(Path.Combine(_Dir, "store"));
		_ConnectionData data = new();
		data._Sources.Add(new _Source(_Root, " *.cs; *.sql ", "Shop\napplication"));
		data._Sources.Add(new _Source(Path.Combine(_Dir, "outside.cs")));
		data._SourcesAllowed = true;
		store._Save("k", data);

		_ConnectionData read = store._Load("k");
		Assert.That(read._SourcesAllowed, Is.True);
		Assert.That(read._Sources.Select(m => (m._Path, m._Filter, m._Description)),
					Is.EqualTo(new[] { (_Root, "*.cs; *.sql", "Shop\napplication"), (Path.Combine(_Dir, "outside.cs"), "", "") }));
		Assert.That(store._Load("other")._Sources, Is.Empty);
		Assert.That(store._Load("other")._SourcesAllowed, Is.False);
	}


	/// <summary>The sources are added to the instructions only if there are any.</summary>
	[Test]
	public void Prompts_Sources()
	{
		Assert.That(_Prompts._AddSources("Rules.", string.Empty), Is.EqualTo("Rules."));

		string instructions = _Prompts._AddSources("Rules.", _CreateFiles()._Describe());
		Assert.That(instructions, Does.StartWith("Rules.\n\nSources that the user has added"));
		Assert.That(instructions, Does.Contain("list_files, search_files and read_file").And.EndWith("- Shop (folder, files *.cs, *.sql): Shop application\n"));
	}


	/// <summary>The tab of the sources adds folders and files, edits and removes them; duplicates are left out.</summary>
	[Test]
	public void ManagerWindow_Sources()
	{
		_ConnectionData data = new();
		using _ChatManagerWindow w = new(data, "Test");
		w._SelectSources();
		Assert.That(w._ListedSources, Is.Empty);

		w._PickFolderForTest = () => null;
		Assert.That(w._AddFolder(), Is.False);

		w._PickFolderForTest = () => _Root + Path.DirectorySeparatorChar;
		w._EditSourceForTest = m => false;
		Assert.That(w._AddFolder(), Is.False);
		w._EditSourceForTest = m => { m._Filter = "*.cs"; m._Description = "Shop"; return true; };
		Assert.That(w._AddFolder(), Is.True);
		Assert.That(data._Sources.Single()._Path, Is.EqualTo(_Root));
		Assert.That(data._Sources.Single()._Filter, Is.EqualTo("*.cs"));
		Assert.That(w._Changed, Is.True);
		Assert.That(w._AddFolder(), Is.False, "duplicate");

		w._PickFilesForTest = () => [Path.Combine(_Dir, "outside.cs"), Path.Combine(_Root, "readme.txt")];
		Assert.That(w._AddFiles(), Is.True);
		Assert.That(w._ListedSources, Has.Count.EqualTo(3));
		Assert.That(w._SelectedSources.Select(m => m._Path), Is.EqualTo(new[] { Path.Combine(_Dir, "outside.cs"), Path.Combine(_Root, "readme.txt") }));

		w._SelectSourceItems(data._Sources[0]);
		w._EditSourceForTest = m => { m._Filter = "*.sql"; return true; };
		Assert.That(w._EditSource(), Is.True);
		Assert.That(data._Sources[0]._Filter, Is.EqualTo("*.sql"));
		Assert.That(data._Sources[0]._Description, Is.EqualTo("Shop"));

		w._SelectSourceItems(data._Sources[1], data._Sources[2]);
		w._ConfirmForTest = m => false;
		Assert.That(w._RemoveSources(), Is.False);
		w._ConfirmForTest = m => true;
		Assert.That(w._RemoveSources(), Is.True);
		Assert.That(w._ListedSources, Is.EqualTo(new[] { data._Sources[0] }));
		Assert.That(File.Exists(Path.Combine(_Dir, "outside.cs")), Is.True);
	}
}
