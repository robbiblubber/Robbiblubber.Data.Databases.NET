namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Data.Databases.PlugIns.CsvSupport;
using Robbiblubber.Data.Databases.PlugIns.CsvSupport.Controls;
using Robbiblubber.Data.Databases.PlugIns.GuidSupport;
using Robbiblubber.Data.Databases.PlugIns.GuidSupport.Controls;
using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the plug-in management.</summary>
[TestFixture]
public class PlugInTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constants                                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>File name of the plug-in GUID Support.</summary>
	private const string _SAMPLE = "Robbiblubber.Data.Databases.PlugIns.GuidSupport.dll";

	/// <summary>File name of the Windows extension of the plug-in GUID Support.</summary>
	private const string _SAMPLE_EXTENSION = "Robbiblubber.Data.Databases.PlugIns.GuidSupport.Controls.dll";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Plug-in directory.</summary>
	private string _PlugInDir = string.Empty;

	/// <summary>Plug-in list file.</summary>
	private string _ListFile = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the SQLite provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new SqliteProviderDescriptor());
	}


	/// <summary>Creates the temporary directories.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		_PlugInDir = Path.Combine(_Dir, "plugins");
		_ListFile = Path.Combine(_Dir, "config", "rqoon.plugins");
		Directory.CreateDirectory(_PlugInDir);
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
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Copies the plug-in GUID Support.</summary>
	/// <param name="directory">Target directory.</param>
	/// <returns>Returns the path of the copy.</returns>
	private static string _CopySample(string directory)
	{
		Directory.CreateDirectory(directory);
		string rval = Path.Combine(directory, _SAMPLE);
		File.Copy(Path.Combine(AppContext.BaseDirectory, _SAMPLE), rval, true);
		return rval;
	}


	/// <summary>Runs a script on a new SQLite interpreter.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the messages.</returns>
	private async Task<List<SqlMessage>> _RunAsync(string script)
	{
		await using SqliteProvider provider = new() { File = Path.Combine(_Dir, "test.db"), CreateIfMissing = true };
		await provider.OpenAsync();
		ISqlInterpreter interpreter = provider.Descriptor.CreateInterpreter(provider);

		List<SqlMessage> rval = [];
		await foreach(SqlResult i in interpreter.ExecuteAsync(script))
		{
			if(i is SqlMessage m) { rval.Add(m); }
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the compatibility rule.</summary>
	[Test]
	public void Compatibility()
	{
		Assert.Multiple(() =>
		{
			Assert.That(PlugInManager.IsCompatible(new Version(1, 0), new Version(1, 0)), Is.True);
			Assert.That(PlugInManager.IsCompatible(new Version(1, 0, 5), new Version(1, 2)), Is.True);
			Assert.That(PlugInManager.IsCompatible(new Version(1, 3), new Version(1, 2)), Is.False);
			Assert.That(PlugInManager.IsCompatible(new Version(2, 0), new Version(1, 9)), Is.False);
			Assert.That(PlugInManager.IsCompatible(new Version(1, 0), new Version(2, 0)), Is.False);
		});
	}


	/// <summary>Tests loading the plug-in GUID Support from the plug-in directory.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Load_Sample()
	{
		string path = _CopySample(_PlugInDir);

		using(PlugInHost host = new("test", new Version(1, 0), _Dir))
		using(PlugInManager manager = new(_ListFile, _PlugInDir))
		{
			Assert.That(manager.Entries, Has.Count.EqualTo(1));
			PlugInEntry entry = manager.Entries[0];
			Assert.Multiple(() =>
			{
				Assert.That(entry.Path, Is.EqualTo(Path.GetFullPath(path)));
				Assert.That(entry.IsUserAdded, Is.False);
				Assert.That(entry.State, Is.EqualTo(PlugInState.NOT_LOADED));
				Assert.That(entry.InterfaceVersion, Is.EqualTo(PlugInManager.InterfaceVersion));
			});

			Assert.That(manager.Load(host), Is.Empty);
			Assert.Multiple(() =>
			{
				Assert.That(entry.State, Is.EqualTo(PlugInState.LOADED));
				Assert.That(entry.Name, Is.EqualTo("GUID Support"));
				Assert.That(entry.Description, Does.Contain("/guid"));
				Assert.That(entry.PlugIns, Has.Count.EqualTo(1));
				Assert.That(entry.Vendor, Is.EqualTo("robbiblubber.org"));
				Assert.That(entry.HelpUrl, Is.Null);
				Assert.That(host.MenuCommands, Has.Count.EqualTo(2));
				Assert.That(host.MenuCommands.All(m => (m.Path == PlugInMenuPaths.TOOLS) && (m.Entry == entry) && m.Command.IsSubmenu), Is.True);
				Assert.That(host.MenuCommands[0].Command.Items.Select(m => m.Shortcut), Is.EqualTo(new[] { "Ctrl+Shift+G", "Ctrl+Alt+G" }));
			});

			List<SqlMessage> messages = await _RunAsync("/guid 3");
			Assert.That(messages, Has.Count.EqualTo(3));
			Assert.That(messages.All(m => Guid.TryParse(m.Text, out _)), Is.True);
		}

		List<SqlMessage> after = await _RunAsync("/guid");
		Assert.That(after.Any(m => Guid.TryParse(m.Text, out _)), Is.False);
	}


	/// <summary>Tests the menu commands of the plug-in GUID Support.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task GuidSupport_Commands()
	{
		File.WriteAllText(Path.Combine(_Dir, "guidsupport.settings"), "length = 10;");

		using PlugInHost host = new("test", new Version(1, 0), _Dir);
		GuidSupportPlugIn plugin = new();
		plugin.Initialize(host);

		PlugInCommand guid = host.MenuCommands[0].Command;
		PlugInCommand unique = host.MenuCommands[1].Command;
		PlugInCommand insertGuid = guid.Items[0];
		PlugInCommand copyGuid = guid.Items[1];
		PlugInCommand insertUnique = unique.Items[0];
		PlugInCommand copyUnique = unique.Items[1];
		Assert.Multiple(() =>
		{
			Assert.That(guid.ToString(), Is.EqualTo("GUID"));
			Assert.That(unique.ToString(), Is.EqualTo("Unique String"));
			Assert.That(guid.Items.Select(m => m.ToString()), Is.EqualTo(new[] { "Insert", "Copy" }));
			Assert.That(unique.Items.Take(2).Select(m => m.ToString()), Is.EqualTo(new[] { "Insert", "Copy" }));
			Assert.That(unique.Items.Select(m => m.Shortcut).Take(2), Is.EqualTo(new[] { "Ctrl+Shift+U", "Ctrl+Alt+U" }));
			Assert.That(unique.Items, Has.Count.EqualTo(3));
			Assert.That(unique.Items[2].IsVisible(new _TestContext(null)), Is.False);
			Assert.That(plugin._Settings!._Length, Is.EqualTo(10));
		});

		_TestContext none = new(null);
		_TestContext readOnly = new(new _TestEditor() { IsReadOnly = true });
		_TestContext context = new(new _TestEditor());
		Assert.Multiple(() =>
		{
			Assert.That(insertGuid.IsVisible(none), Is.True);
			Assert.That(insertGuid.IsEnabled(none), Is.False);
			Assert.That(insertGuid.IsEnabled(readOnly), Is.False);
			Assert.That(insertGuid.IsEnabled(context), Is.True);
			Assert.That(insertUnique.IsEnabled(none), Is.False);
			Assert.That(insertUnique.IsEnabled(context), Is.True);
			Assert.That(copyGuid.IsEnabled(none), Is.True);
			Assert.That(copyUnique.IsEnabled(none), Is.True);
		});

		await insertGuid.ExecuteAsync(context);
		await insertUnique.ExecuteAsync(context);
		await copyGuid.ExecuteAsync(none);
		string copied = none.Clipboard!;
		await copyUnique.ExecuteAsync(none);

		_TestEditor editor = (_TestEditor) context.Editor!;
		Assert.Multiple(() =>
		{
			Assert.That(editor.Inserted, Has.Count.EqualTo(2));
			Assert.That(Guid.TryParseExact(editor.Inserted[0], "D", out _), Is.True);
			Assert.That(editor.Inserted[0], Is.EqualTo(editor.Inserted[0].ToLowerInvariant()));
			Assert.That(editor.Inserted[1], Has.Length.EqualTo(10));
			Assert.That(editor.Inserted[1].All(char.IsAsciiLetterOrDigit), Is.True);
			Assert.That(Guid.TryParseExact(copied, "D", out _), Is.True);
			Assert.That(none.Clipboard, Has.Length.EqualTo(10));
			Assert.That(none.Messages, Has.Count.EqualTo(2));
		});

		plugin._Settings!._Length = 300;
		plugin._Settings._Save();
		using PlugInHost otherHost = new("test", new Version(1, 0), _Dir);
		GuidSupportPlugIn other = new();
		other.Initialize(otherHost);
		Assert.That(other._Settings!._Length, Is.EqualTo(256));

		new GuidSupportExtension().Initialize(plugin, host);
		Assert.That(unique.Items[2].IsVisible(none), Is.True);
	}


	/// <summary>Tests submenus of plug-in commands.</summary>
	[Test]
	public void Command_Submenu()
	{
		PlugInCommand sub = new("&Sub", new PlugInCommand("&A", m => {}), new PlugInCommand("&B", m => {}));
		PlugInCommand plain = new("&C", m => {});
		Assert.Multiple(() =>
		{
			Assert.That(sub.IsSubmenu, Is.True);
			Assert.That(sub.Items, Has.Count.EqualTo(2));
			Assert.That(plain.IsSubmenu, Is.False);
			Assert.That(plain.Items, Is.Empty);
			Assert.Throws<ArgumentException>(() => _ = new PlugInCommand("&D", Array.Empty<PlugInCommand>()));
			Assert.That(sub.ExecuteAsync(new _TestContext(null)).IsCompletedSuccessfully, Is.True);
		});
	}


	/// <summary>Tests writing CSV.</summary>
	[Test]
	public void Csv_Write()
	{
		SqlStatement statement = new("SELECT", 0, 6, SqlStatementKind.QUERY, "SELECT");
		SqlColumn[] columns = [ new(0, "id", "INTEGER", typeof(long)), new(1, "name", "TEXT", typeof(string)), new(2, "value", "REAL", typeof(double)),
								new(3, "created", "DATE", typeof(DateTime)), new(4, "data", "BLOB", typeof(byte[])) ];
		object?[][] rows = [ [ 1L, "Alice", 1234.5, new DateTime(2026, 11, 4), new byte[] { 0xAB, 0x01 } ],
							 [ 2L, "Bob; \"B\"", null, new DateTime(2026, 11, 4, 6, 30, 15, 250), null ],
							 [ null, " x", 0.25, null, Array.Empty<byte>() ],
							 [ 4L, "a\nb", -1.0, null, null ] ];
		SqlTable table = new(statement, columns, rows, false);

		StringWriter w = new();
		Assert.That(_CsvWriter._Write(w, table, new _CsvOptions() { _Delimiter = ';' }), Is.EqualTo(4));
		Assert.That(w.ToString(), Is.EqualTo("id;name;value;created;data\r\n" +
											  "1;Alice;1234.5;2026-11-04;0xAB01\r\n" +
											  "2;\"Bob; \"\"B\"\"\";;2026-11-04 06:30:15.25;\r\n" +
											  ";\" x\";0.25;;0x\r\n" +
											  "4;\"a\nb\";-1;;\r\n"));

		w = new();
		_CsvWriter._Write(w, table, new _CsvOptions() { _ColumnNames = false });
		Assert.That(w.ToString(), Does.StartWith("1,Alice,1234.5,2026-11-04,0xAB01\r\n2,\"Bob; \"\"B\"\"\",,"));

		w = new();
		_CsvWriter._Write(w, table, new _CsvOptions() { _Delimiter = '\t', _ColumnNames = false });
		Assert.That(w.ToString(), Does.StartWith("1\tAlice\t1234.5\t"));

		w = new();
		_CsvWriter._Write(w, table, new _CsvOptions() { _Quoting = _CsvQuoting.TEXTS });
		Assert.That(w.ToString(), Does.StartWith("\"id\",\"name\",\"value\",\"created\",\"data\"\r\n" +
												  "1,\"Alice\",1234.5,2026-11-04,0xAB01\r\n" +
												  "2,\"Bob; \"\"B\"\"\",,2026-11-04 06:30:15.25,\r\n"));

		w = new();
		_CsvWriter._Write(w, ["a", "b"], [ [ 1L, null ], [ null, string.Empty ] ], new _CsvOptions() { _Quoting = _CsvQuoting.ALL });
		Assert.That(w.ToString(), Is.EqualTo("\"a\",\"b\"\r\n\"1\",\r\n,\"\"\r\n"));

		System.Globalization.CultureInfo culture = System.Globalization.CultureInfo.CurrentCulture;
		try
		{
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
			Assert.That(_CsvWriter._Format(1234.5, true), Is.EqualTo("1234,5"));
			Assert.That(_CsvWriter._Format(1234.5, false), Is.EqualTo("1234.5"));
			Assert.That(_CsvWriter._Format(new DateTime(2026, 1, 2, 3, 4, 5), true), Is.EqualTo("2026-01-02 03:04:05"));
		}
		finally { System.Globalization.CultureInfo.CurrentCulture = culture; }

		Assert.Multiple(() =>
		{
			Assert.That(_CsvWriter._Format(true, false), Is.EqualTo("true"));
			Assert.That(_CsvWriter._Format(DBNull.Value, false), Is.Empty);
			Assert.That(_CsvWriter._Format(Guid.Empty, false), Is.EqualTo("00000000-0000-0000-0000-000000000000"));
			Assert.That(_CsvWriter._Quote("a,b", ';'), Is.EqualTo("a,b"));
			Assert.That(_CsvWriter._Quote("a,b", ','), Is.EqualTo("\"a,b\""));
			Assert.That(_CsvWriter._Quote("a", ';', true), Is.EqualTo("\"a\""));
			Assert.Throws<ArgumentException>(() => _CsvWriter._Write(new StringWriter(), table, new _CsvOptions() { _Delimiter = '|' }));
		});

		string file = Path.Combine(_Dir, "out.csv");
		_CsvWriter._Write(file, table, new _CsvOptions());
		byte[] bytes = File.ReadAllBytes(file);
		Assert.That(bytes[..3], Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }));

		SqlTable umlaut = new(statement, [ new(0, "n", "TEXT", typeof(string)) ], [ [ "Ä€" ] ], false);
		_CsvWriter._Write(file, umlaut, new _CsvOptions() { _ColumnNames = false, _Encoding = _CsvEncoding.UTF8 });
		Assert.That(File.ReadAllBytes(file), Is.EqualTo(new byte[] { 0xC3, 0x84, 0xE2, 0x82, 0xAC, 0x0D, 0x0A }));

		System.Globalization.CultureInfo before = System.Globalization.CultureInfo.CurrentCulture;
		try
		{
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
			Assert.That(_CsvOptions._GetAnsiCodePage(), Is.EqualTo(1252));
			_CsvWriter._Write(file, umlaut, new _CsvOptions() { _ColumnNames = false, _Encoding = _CsvEncoding.ANSI });
			Assert.That(File.ReadAllBytes(file), Is.EqualTo(new byte[] { 0xC4, 0x80, 0x0D, 0x0A }));
		}
		finally { System.Globalization.CultureInfo.CurrentCulture = before; }
	}


	/// <summary>Tests writing all rows of a table of the explorer as CSV, and which contexts can be exported.</summary>
	[Test]
	public async Task Csv_WriteItem()
	{
		await using Robbiblubber.Data.Databases.Sqlite.SqliteProvider provider = new() { Name = "csv", File = Path.Combine(_Dir, "csv.db"), CreateIfMissing = true };
		await provider.OpenAsync();
		await using(System.Data.Common.DbCommand cmd = provider.Connection.CreateCommand())
		{
			cmd.CommandText = "CREATE TABLE fruits (id INTEGER, name TEXT, price REAL); INSERT INTO fruits VALUES (1, 'Apple', 0.5), (2, NULL, 1.25), (3, 'Pear, ripe', NULL);\n" +
							  "CREATE TABLE numbers (n INTEGER); WITH RECURSIVE r(n) AS (SELECT 1 UNION ALL SELECT n + 1 FROM r WHERE n < 2500) INSERT INTO numbers SELECT n FROM r;";
			await cmd.ExecuteNonQueryAsync();
		}
		ICatalogItem folder = (await provider.Catalog.Items[0].GetChildrenAsync())[0];
		ICatalogItem fruits = (await folder.GetChildrenAsync()).Single(m => m.Name == "fruits");
		ICatalogItem numbers = (await folder.GetChildrenAsync()).Single(m => m.Name == "numbers");

		_TestContext context = new(null, null, fruits, provider);
		SqlTable table = new(new SqlStatement("SELECT", 0, 6, SqlStatementKind.QUERY, "SELECT"), [ new(0, "a", "INTEGER", typeof(long)) ], [ [ 1L ] ], false);
		Assert.Multiple(() =>
		{
			Assert.That(CsvSupportPlugIn._GetItem(context), Is.SameAs(fruits));
			Assert.That(CsvSupportPlugIn._CanExport(context), Is.True);
			Assert.That(CsvSupportPlugIn._GetItem(new _TestContext(null, table, fruits)), Is.Null);
			Assert.That(CsvSupportPlugIn._CanExport(new _TestContext(null, table, folder, provider)), Is.False);
			Assert.That(CsvSupportPlugIn._CanExport(new _TestContext(null, table)), Is.True);
			Assert.That(CsvSupportPlugIn._CanExport(new _TestContext(null)), Is.False);
		});

		string file = Path.Combine(_Dir, "fruits.csv");
		Assert.That(await _CsvWriter._WriteAsync(file, context, fruits, new _CsvOptions(), null), Is.EqualTo(3));
		Assert.That(File.ReadAllText(file), Is.EqualTo("id,name,price\r\n1,Apple,0.5\r\n2,,1.25\r\n3,\"Pear, ripe\",\r\n"));
		Assert.That(File.ReadAllBytes(file)[..3], Is.EqualTo(new byte[] { 0xEF, 0xBB, 0xBF }));

		List<int> reported = [];
		string all = Path.Combine(_Dir, "numbers.csv");
		Assert.That(await _CsvWriter._WriteAsync(all, new _TestContext(null, null, numbers, provider), numbers, new _CsvOptions() { _ColumnNames = false },
												 new _SyncProgress(reported.Add)), Is.EqualTo(2500));
		Assert.That(reported, Is.EqualTo(new[] { 1000, 2000 }));
		Assert.That(File.ReadAllLines(all), Has.Length.EqualTo(2500));

		string cancelled = Path.Combine(_Dir, "cancelled.csv");
		using(CancellationTokenSource cts = new())
		{
			_SyncProgress progress = new(m => cts.Cancel());
			Assert.That(async () => await _CsvWriter._WriteAsync(cancelled, new _TestContext(null, null, numbers, provider), numbers, new _CsvOptions(), progress, cts.Token),
						Throws.InstanceOf<OperationCanceledException>());
		}
		Assert.That(File.Exists(cancelled), Is.False);

		Assert.That(async () => await _CsvWriter._WriteAsync(cancelled, new _TestContext(null, null, folder, provider), folder, new _CsvOptions(), null),
					Throws.ArgumentException);
		Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
	}


	/// <summary>Tests reading CSV: quotes, line breaks, NULL and empty texts, detection of the delimiter and the encoding.</summary>
	[Test]
	public void Csv_Read()
	{
		using(_CsvReader r = new(new StringReader("a,\"b,\"\"c\"\"\",,\"\"\r\n\r\n1,\"x\r\ny\",z\n2\r3"), ','))
		{
			Assert.That(r._Read(), Is.EqualTo(new string?[] { "a", "b,\"c\"", null, string.Empty }));
			Assert.That(r._RecordLine, Is.EqualTo(1));
			Assert.That(r._Read(), Is.EqualTo(new string?[] { "1", "x\r\ny", "z" }));
			Assert.That(r._RecordLine, Is.EqualTo(3));
			Assert.That(r._Read(), Is.EqualTo(new string?[] { "2" }));
			Assert.That(r._RecordLine, Is.EqualTo(5));
			Assert.That(r._Read(), Is.EqualTo(new string?[] { "3" }));
			Assert.That(r._Read(), Is.Null);
		}

		Assert.Multiple(() =>
		{
			Assert.That(_CsvReader._DetectDelimiter("a;b;\"c,d,e\""), Is.EqualTo(';'));
			Assert.That(_CsvReader._DetectDelimiter("a\tb\tc,d"), Is.EqualTo('\t'));
			Assert.That(_CsvReader._DetectDelimiter("abc"), Is.EqualTo(','));
			Assert.That(_CsvReader._DetectEncoding(new byte[] { 0xEF, 0xBB, 0xBF, 0x41 }), Is.EqualTo(_CsvEncoding.UTF8_BOM));
			Assert.That(_CsvReader._DetectEncoding(System.Text.Encoding.UTF8.GetBytes("Äpfel")), Is.EqualTo(_CsvEncoding.UTF8));
			Assert.That(_CsvReader._DetectEncoding(new byte[] { 0x41, 0xC3 }), Is.EqualTo(_CsvEncoding.UTF8));
			Assert.That(_CsvReader._DetectEncoding(new byte[] { 0xC4, 0x70, 0x66 }), Is.EqualTo(_CsvEncoding.ANSI));

			Assert.That(_CsvImporter._Convert(null, typeof(long), false), Is.EqualTo(DBNull.Value));
			Assert.That(_CsvImporter._Convert(string.Empty, typeof(string), false), Is.EqualTo(string.Empty));
			Assert.That(_CsvImporter._Convert(" ", typeof(long), false), Is.EqualTo(DBNull.Value));
			Assert.That(_CsvImporter._Convert("42", typeof(long), false), Is.EqualTo(42L));
			Assert.That(_CsvImporter._Convert("1234.5", typeof(double), false), Is.EqualTo(1234.5));
			Assert.That(_CsvImporter._Convert("0xAB01", typeof(byte[]), false), Is.EqualTo(new byte[] { 0xAB, 0x01 }));
			Assert.That(_CsvImporter._Convert("true", typeof(bool), false), Is.True);
			Assert.That(_CsvImporter._Convert("2026-11-04 06:30:15.25", typeof(DateTime), false), Is.EqualTo(new DateTime(2026, 11, 4, 6, 30, 15, 250)));
			Assert.Throws<FormatException>(() => _CsvImporter._Convert("abc", typeof(long), false));
			Assert.Throws<FormatException>(() => _CsvImporter._Convert("99999999999", typeof(int), false));
			Assert.That(_CsvImporter._Convert("18446744073709551615", typeof(ulong), false), Is.EqualTo(ulong.MaxValue));
			Assert.Throws<FormatException>(() => _CsvImporter._Convert("-1", typeof(ushort), false));
			Assert.That(_CsvImporter._Convert("-12:30:00", typeof(TimeSpan), false), Is.EqualTo(new TimeSpan(-12, -30, 0)));
			Assert.That(_CsvImporter._Convert("100:00:01", typeof(TimeSpan), false), Is.EqualTo("100:00:01"), "MySQL times beyond a day are converted by the server.");
		});

		System.Globalization.CultureInfo culture = System.Globalization.CultureInfo.CurrentCulture;
		try
		{
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
			Assert.That(_CsvImporter._Convert("1.234,5", typeof(double), true), Is.EqualTo(1234.5));
		}
		finally { System.Globalization.CultureInfo.CurrentCulture = culture; }

		string file = Path.Combine(_Dir, "in.csv");
		File.WriteAllText(file, "Name;ID;Extra\r\nAlice;1;x\r\nBob;2;y\r\n", new System.Text.UTF8Encoding(true));
		_CsvPreview preview = _CsvImporter._Preview(file, new _CsvImportOptions());
		Assert.Multiple(() =>
		{
			Assert.That(preview._Delimiter, Is.EqualTo(';'));
			Assert.That(preview._Encoding, Is.EqualTo(_CsvEncoding.UTF8_BOM));
			Assert.That(preview._Columns, Is.EqualTo(new[] { "Name", "ID", "Extra" }));
			Assert.That(preview._Rows, Has.Count.EqualTo(2));
			Assert.That(_CsvImporter._Map(["id", "name", "created"], preview, true), Is.EqualTo(new[] { 1, 0, -1 }));
			Assert.That(_CsvImporter._Map(["id", "name", "created", "more"], preview, false), Is.EqualTo(new[] { 0, 1, 2, -1 }));
		});

		preview = _CsvImporter._Preview(file, new _CsvImportOptions() { _ColumnNames = false }, 1);
		Assert.That(preview._Columns, Is.EqualTo(new[] { "Column 1", "Column 2", "Column 3" }));
		Assert.That(preview._Rows.Single(), Is.EqualTo(new string?[] { "Name", "ID", "Extra" }));
	}


	/// <summary>Tests importing CSV files into a table: assigned columns, types, rollback with the line of the error, cancelling,
	///          the commit interval and explicit commit.</summary>
	[Test]
	public async Task Csv_Import()
	{
		await using Robbiblubber.Data.Databases.Sqlite.SqliteProvider provider = new() { Name = "csv", File = Path.Combine(_Dir, "import.db"), CreateIfMissing = true };
		await provider.OpenAsync();
		async Task<object?> scalar(string sql)
		{
			await using System.Data.Common.DbCommand cmd = provider.Connection.CreateCommand();
			cmd.CommandText = sql;
			return await cmd.ExecuteScalarAsync();
		}
		await scalar("CREATE TABLE people (id INTEGER NOT NULL, name TEXT, score REAL, note TEXT DEFAULT 'none'); CREATE VIEW people_view AS SELECT * FROM people;");

		ICatalogItem folder = (await provider.Catalog.Items[0].GetChildrenAsync())[0];
		ICatalogItem people = (await folder.GetChildrenAsync()).Single(m => m.Name == "people");
		ICatalogItem view = (await (await provider.Catalog.Items[0].GetChildrenAsync())[1].GetChildrenAsync()).Single(m => m.Name == "people_view");
		_TestContext context = new(null, null, people, provider);

		Assert.Multiple(() =>
		{
			Assert.That(CsvSupportPlugIn._GetTable(context), Is.SameAs(people));
			Assert.That(CsvSupportPlugIn._GetTable(new _TestContext(null, null, view, provider)), Is.Null);
			Assert.That(CsvSupportPlugIn._GetTable(new _TestContext(null, null, people)), Is.Null);
		});

		IReadOnlyList<(string Name, Type Type)> columns = await _CsvImporter._GetColumnsAsync(context, people);
		Assert.That(columns.Select(m => m.Name), Is.EqualTo(new[] { "id", "name", "score", "note" }));

		string file = Path.Combine(_Dir, "people.csv");
		File.WriteAllText(file, "ID;Name;Score\r\n1;Alice;1.5\r\n2;;\r\n3;\"\";-2\r\n");
		_CsvImportOptions options = new();
		(string, int)[] map = [ ("id", 0), ("name", 1), ("score", 2), ("note", -1) ];
		Assert.That(await _CsvImporter._ImportAsync(file, context, people, options, map, null), Is.EqualTo(3));
		Assert.Multiple(async () =>
		{
			Assert.That(await scalar("SELECT COUNT(*) FROM people"), Is.EqualTo(3L));
			Assert.That(await scalar("SELECT COUNT(*) FROM people WHERE name IS NULL AND score IS NULL AND id = 2"), Is.EqualTo(1L));
			Assert.That(await scalar("SELECT COUNT(*) FROM people WHERE name = '' AND score = -2 AND note = 'none'"), Is.EqualTo(1L));
			Assert.That(await scalar("SELECT typeof(score) FROM people WHERE id = 1"), Is.EqualTo("real"));
		});

		File.WriteAllText(file, "ID;Name;Score\r\n4;Dora;1\r\n5;Emil;abc\r\n");
		_CsvImportException? ex = await Assert.ThrowsAsync<_CsvImportException>(async () => await _CsvImporter._ImportAsync(file, context, people, options, map, null));
		Assert.That(ex!._Line, Is.EqualTo(3));
		Assert.That(ex.Message, Does.Contain("score").And.Contain("abc"));
		Assert.That(await scalar("SELECT COUNT(*) FROM people"), Is.EqualTo(3L));

		File.WriteAllText(file, "1;x\r\n;y\r\n");
		ex = await Assert.ThrowsAsync<_CsvImportException>(async () => await _CsvImporter._ImportAsync(file, context, people, new _CsvImportOptions() { _ColumnNames = false }, [ ("id", 0), ("name", 1) ], null));
		Assert.That(ex!._Line, Is.EqualTo(2));
		Assert.That(await scalar("SELECT COUNT(*) FROM people"), Is.EqualTo(3L));

		File.WriteAllLines(file, Enumerable.Range(10, 2500).Select(m => m.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",n"));
		using(CancellationTokenSource cts = new())
		{
			_SyncProgress progress = new(m => cts.Cancel());
			Assert.That(async () => await _CsvImporter._ImportAsync(file, context, people, new _CsvImportOptions() { _ColumnNames = false }, [ ("id", 0), ("name", 1) ], progress, null, cts.Token),
						Throws.InstanceOf<OperationCanceledException>());
		}
		Assert.That(await scalar("SELECT COUNT(*) FROM people"), Is.EqualTo(3L));

		List<int> reported = [];
		Assert.That(await _CsvImporter._ImportAsync(file, context, people, new _CsvImportOptions() { _ColumnNames = false }, [ ("id", 0), ("name", 1) ], new _SyncProgress(reported.Add)),
					Is.EqualTo(2500));
		Assert.That(reported, Is.EqualTo(new[] { 1000, 2000 }));
		Assert.That(await scalar("SELECT COUNT(*) FROM people"), Is.EqualTo(2503L));
		await Assert.ThrowsAsync<ArgumentException>(async () => await _CsvImporter._ImportAsync(file, context, people, options, [ ("id", -1) ], null));

		File.WriteAllLines(file, ["5000,a", "5001,b", "5002,c", "x,d"]);
		_CsvImportResult result = new();
		ex = await Assert.ThrowsAsync<_CsvImportException>(async () => await _CsvImporter._ImportAsync(file, context, people, new _CsvImportOptions() { _ColumnNames = false, _CommitInterval = 2 },
																									 [ ("id", 0), ("name", 1) ], null, result));
		Assert.Multiple(async () =>
		{
			Assert.That(ex!._Line, Is.EqualTo(4));
			Assert.That(result._Rows, Is.EqualTo(3));
			Assert.That(result._Committed, Is.EqualTo(2));
			Assert.That(await scalar("SELECT COUNT(*) FROM people"), Is.EqualTo(2505L));
		});

		File.WriteAllLines(file, ["7000,t1", "7001,t2"]);
		result = new();
		Assert.That(await _CsvImporter._ImportAsync(file, context, people, new _CsvImportOptions() { _ColumnNames = false, _ExplicitCommit = true, _CommitInterval = 1 },
													[ ("id", 0), ("name", 1) ], null, result), Is.EqualTo(2));
		Assert.That(result._Pending, Is.Not.Null);
		Assert.That(result._Committed, Is.Zero);
		await result._Pending!.DisposeAsync();
		Assert.That(await scalar("SELECT COUNT(*) FROM people"), Is.EqualTo(2505L));

		result = new();
		await _CsvImporter._ImportAsync(file, context, people, new _CsvImportOptions() { _ColumnNames = false, _ExplicitCommit = true }, [ ("id", 0), ("name", 1) ], null, result);
		Assert.That(await result._Pending!.CompleteAsync(), Is.EqualTo(2L));
		await result._Pending.DisposeAsync();
		Assert.That(await scalar("SELECT COUNT(*) FROM people"), Is.EqualTo(2507L));

		File.WriteAllText(file, "Nummer,Name\r\n8000,p\r\n");
		_CsvPreview preview = _CsvImporter._Preview(file, new _CsvImportOptions());
		Assert.That(_CsvImporter._Map(["id", "name"], preview, true), Is.EqualTo(new[] { -1, 1 }));
		Assert.That(_CsvImporter._Map(["id", "name"], preview, false), Is.EqualTo(new[] { 0, 1 }));
		Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
	}


	/// <summary>Tests the settings and the commands of the plug-in CSV Support.</summary>
	[Test]
	public void CsvSupport_Settings()
	{
		using PlugInHost host = new("test", new Version(1, 0), _Dir);
		CsvSupportPlugIn plugin = new();
		plugin.Initialize(host);

		_CsvSettings settings = plugin._Settings!;
		Assert.That(host.MenuCommands, Is.Empty);

		new CsvSupportExtension().Initialize(plugin, host);
		Assert.Multiple(() =>
		{
			Assert.That(settings._Delimiter, Is.EqualTo(','));
			Assert.That(settings._ColumnNames, Is.True);
			Assert.That(settings._RegionalFormat, Is.False);
			Assert.That(settings._Directory, Is.Null);
			Assert.That(settings._Quoting, Is.EqualTo(_CsvQuoting.AS_NEEDED));
			Assert.That(settings._Encoding, Is.EqualTo(_CsvEncoding.UTF8_BOM));
			Assert.That(host.MenuCommands.Select(m => m.Path), Is.EqualTo(new[] { "data/export", "result", "explorer/table", "explorer/view", "data/import", "explorer/table" }));
		});

		settings._Delimiter = '\t';
		settings._ColumnNames = false;
		settings._RegionalFormat = true;
		settings._Quoting = _CsvQuoting.ALL;
		settings._Encoding = _CsvEncoding.ANSI;
		settings._Import._Delimiter = ';';
		settings._Import._ColumnNames = false;
		settings._Directory = _Dir;
		settings._Save();

		_CsvSettings other = new(_Dir);
		Assert.Multiple(() =>
		{
			Assert.That(other._Delimiter, Is.EqualTo('\t'));
			Assert.That(other._ColumnNames, Is.False);
			Assert.That(other._RegionalFormat, Is.True);
			Assert.That(other._Directory, Is.EqualTo(_Dir));
			Assert.That(other._Quoting, Is.EqualTo(_CsvQuoting.ALL));
			Assert.That(other._Encoding, Is.EqualTo(_CsvEncoding.ANSI));
			Assert.That(other._Import._Delimiter, Is.EqualTo(';'));
			Assert.That(other._Import._Encoding, Is.Null);
			Assert.That(other._Import._ColumnNames, Is.False);
		});

		SqlTable table = new(new SqlStatement("SELECT", 0, 6, SqlStatementKind.QUERY, "SELECT"), [ new(0, "a", "INTEGER", typeof(long)) ], [ [ 1L ] ], false);
		PlugInCommand export = host.MenuCommands[0].Command;
		Assert.That(export.IsEnabled(new _TestContext(null)), Is.False);
		Assert.That(export.IsEnabled(new _TestContext(null, table)), Is.True);
		PlugInCommand result = host.MenuCommands[1].Command;
		Assert.That(result.IsVisible(new _TestContext(null)), Is.False);
		Assert.That(result.IsVisible(new _TestContext(null, table)), Is.True);
	}


	/// <summary>Tests that the Windows extension of a plug-in is loaded only by a host with windows.</summary>
	/// <param name="hasWindows">Determines if the host shows windows.</param>
	[TestCase(true)]
	[TestCase(false)]
	public void Load_Extension(bool hasWindows)
	{
		_CopySample(_PlugInDir);
		File.Copy(Path.Combine(AppContext.BaseDirectory, _SAMPLE_EXTENSION), Path.Combine(_PlugInDir, _SAMPLE_EXTENSION), true);

		using(PlugInHost host = new("test", new Version(1, 0), _Dir) { HasWindows = hasWindows })
		using(PlugInManager manager = new(_ListFile, _PlugInDir))
		{
			Assert.That(manager.Entries, Has.Count.EqualTo(1));
			Assert.That(manager.Load(host), Is.Empty);

			PlugInCommand unique = host.MenuCommands[1].Command;
			Assert.Multiple(() =>
			{
				Assert.That(manager.Entries[0].State, Is.EqualTo(PlugInState.LOADED));
				Assert.That(unique.Items, Has.Count.EqualTo(3));
				Assert.That(unique.Items[2].IsVisible(new _TestContext(null)), Is.EqualTo(hasWindows));
			});
		}
	}


	/// <summary>Tests the commands that plug-ins add to menus.</summary>
	[Test]
	public void Host_MenuCommands()
	{
		PlugInHost host = new("test", new Version(1, 0));
		int executed = 0;
		PlugInCommand a = new("&A", m => { executed++; }) { Visible = m => throw new InvalidOperationException() };
		PlugInCommand b = new("&B", m => { executed++; return Task.CompletedTask; }) { Enabled = m => m.IsConnected, Symbol = "test:unknown" };

		host.AddMenuCommand(PlugInMenu.TOOLS, a);
		host.AddMenuCommand(" Own/Sub/ ", b);
		host.AddMenuCommand(PlugInMenu.DATA, a);
		host.DefineMenu("own", "&Own", "test:own");
		Assert.Throws<ArgumentOutOfRangeException>(() => host.AddMenuCommand((PlugInMenu) 99, a));
		Assert.Throws<ArgumentException>(() => host.AddMenuCommand(" ", a));
		Assert.Throws<ArgumentException>(() => host.AddMenuCommand("&Own", a));
		Assert.Throws<ArgumentException>(() => host.AddMenuCommand("own//sub", a));
		Assert.Throws<ArgumentException>(() => host.DefineMenu("own", " "));

		_TestContext context = new(null);
		Assert.Multiple(() =>
		{
			Assert.That(host.MenuCommands, Has.Count.EqualTo(3));
			Assert.That(host.MenuCommands.Select(m => m.Path), Is.EqualTo(new[] { "tools", "own/sub", "data" }));
			Assert.That(host.MenuCommands[1].Entry, Is.Null);
			Assert.That(host.MenuDefinitions, Has.Count.EqualTo(1));
			Assert.That(host.MenuDefinitions[0].Path, Is.EqualTo("own"));
			Assert.That(host.MenuDefinitions[0].Text, Is.EqualTo("&Own"));
			Assert.That(host.MenuDefinitions[0].Symbol, Is.EqualTo("test:own"));
			Assert.That(PlugInMenuPaths.GetParent("data/export"), Is.EqualTo("data"));
			Assert.That(PlugInMenuPaths.GetParent("data"), Is.Null);
			Assert.That(PlugInMenuPaths.Normalize("/Data/Export.CSV/"), Is.EqualTo("data/export.csv"));
			Assert.That(PlugInMenuPaths.Defined, Does.Contain("data/import").And.Contain("result").And.Contain("explorer/table").And.Contain("explorer/view").And.Contain("explorer/schema"));
			Assert.That(a.IsVisible(context), Is.False);
			Assert.That(b.IsVisible(context), Is.True);
			Assert.That(b.IsEnabled(context), Is.False);
			Assert.That(b.Text, Is.EqualTo("&B"));
		});

		host.Dispose();
		Assert.That(host.MenuCommands, Is.Empty);
		Assert.That(host.MenuDefinitions, Is.Empty);
	}


	/// <summary>Tests the panels that plug-ins add (interface 1.1).</summary>
	[Test]
	public void Host_Panels()
	{
		PlugInHost host = new("test", new Version(1, 0));
		PlugInEntry entry = new(Path.Combine(Path.GetTempPath(), "panel.dll"), true);
		PlugInPanel a = new("test.chat", "&Chat && More", w => new object()) { Shortcut = "Ctrl+Shift+J", ShowByDefault = true, Symbol = "test:unknown" };
		PlugInPanel b = new("test.notes", "Notes", w => null!) { Position = PlugInPanelPosition.LAST };

		host._Entry = entry;
		host.AddPanel(a);
		host._Entry = null;
		host.AddPanel(b);
		Assert.Throws<ArgumentException>(() => host.AddPanel(new PlugInPanel("TEST.CHAT", "Other", w => new object())));
		Assert.Throws<ArgumentException>(() => new PlugInPanel("test chat", "Chat", w => new object()));
		Assert.Throws<ArgumentException>(() => new PlugInPanel("test.empty", " ", w => new object()));
		Assert.Throws<ArgumentOutOfRangeException>(() => a.Position = (PlugInPanelPosition) 9);
		Assert.Throws<InvalidOperationException>(() => b.CreateControl(new _TestWindow()));

		int changes = 0;
		a.Changed += (s, e) => changes++;
		a.Position = PlugInPanelPosition.AFTER_SCRIPTS;
		a.IsDocked = true;
		a.Position = PlugInPanelPosition.BEFORE_SCRIPTS;
		a.IsDocked = false;

		Assert.Multiple(() =>
		{
			Assert.That(host.Panels, Is.EqualTo(new[] { a, b }));
			Assert.That(a.Entry, Is.SameAs(entry));
			Assert.That(b.Entry, Is.Null);
			Assert.That(a.Text, Is.EqualTo("&Chat && More"), "An unknown symbol keeps the text.");
			Assert.That(a.ToString(), Is.EqualTo("Chat & More"));
			Assert.That(b.Position, Is.EqualTo(PlugInPanelPosition.LAST));
			Assert.That(changes, Is.EqualTo(2), "Only real changes raise the event.");
			Assert.That(a.CreateControl(new _TestWindow()), Is.Not.Null);
			Assert.That(PlugInMenuPaths.Defined, Does.Contain(PlugInMenuPaths.EDITOR));
			Assert.That(host.HelpDirectory, Is.Null);
		});

		host.Dispose();
		Assert.That(host.Panels, Is.Empty);
	}


	/// <summary>Tests options with an editor of the plug-in (interface 1.1).</summary>
	[Test]
	public void Host_OptionsEditor()
	{
		using PlugInHost host = new("test", new Version(1, 0)) { HelpDirectory = "help" };
		object editor = new();

		host.AddOptions(new TestOptions());
		host.AddOptions(new TestOptions(), () => editor, "sqlite");
		Assert.Throws<ArgumentNullException>(() => host.AddOptions(new TestOptions(), (Func<object>) null!));
		Assert.Throws<ArgumentException>(() => host.AddOptions(new TestOptions(), () => editor, " "));

		object? created = host.Options[1].EditorFactory?.Invoke();
		Assert.Multiple(() =>
		{
			Assert.That(host.Options, Has.Count.EqualTo(2));
			Assert.That(host.Options[0].EditorFactory is null, Is.True);
			Assert.That(created, Is.SameAs(editor));
			Assert.That(host.Options[1].ProviderKey, Is.EqualTo("sqlite"));
			Assert.That(host.HelpDirectory, Is.EqualTo("help"));
		});
	}


	/// <summary>Tests the event arguments of finished runs (interface 1.1).</summary>
	[Test]
	public void RunEventArgs()
	{
		SqlRun run = new("SELECT 1");
		PlugInRunEventArgs ok = new(run, true);
		PlugInRunEventArgs failed = new(run, false, new InvalidOperationException());

		Assert.Multiple(() =>
		{
			Assert.That(ok.Run, Is.SameAs(run));
			Assert.That(ok.IsExplain, Is.True);
			Assert.That(ok.HasErrors, Is.False);
			Assert.That(failed.IsExplain, Is.False);
			Assert.That(failed.HasErrors, Is.True);
		});
		Assert.Throws<ArgumentNullException>(() => new PlugInRunEventArgs(null!, false));
	}


	/// <summary>Tests the event of opened windows and the entries of the run log.</summary>
	[Test]
	public void WindowOpened_LogEntry()
	{
		PlugInHost host = new("rqoon", new Version(4, 0));
		List<IPlugInWindow> opened = [];
		host.WindowOpened += (s, e) => throw new InvalidOperationException("Ignored.");
		host.WindowOpened += (s, e) => opened.Add(e.Window);
		_TestWindow window = new();
		host.OnWindowOpened(window);

		SqlStatement statement = new("SELECT x", 0, 8, SqlStatementKind.QUERY, "SELECT");
		List<SqlResult> results = [ new SqlMessage(statement, SqlMessageSeverity.INFO, "a") ];
		PlugInLogEntry ok = new(statement, results);
		results.Add(new SqlError(statement, new InvalidOperationException("b")));
		PlugInLogEntry failed = new(statement, results);

		Assert.Multiple(() =>
		{
			Assert.That(opened, Is.EqualTo(new[] { window }), "A failing handler does not stop the others.");
			Assert.That(ok.Statement, Is.SameAs(statement));
			Assert.That(ok.Results, Has.Count.EqualTo(1), "The entry keeps a copy of the results.");
			Assert.That(ok.HasErrors, Is.False);
			Assert.That(failed.HasErrors, Is.True);
			Assert.That(PlugInMenuPaths.Defined, Does.Contain(PlugInMenuPaths.LOG));
		});
		Assert.Throws<ArgumentNullException>(() => host.OnWindowOpened(null!));
		Assert.Throws<ArgumentNullException>(() => new PlugInLogEntry(null!, []));
	}


	/// <summary>Tests a plug-in in a subdirectory of the plug-in directory.</summary>
	[Test]
	public void Scan_Subdirectory()
	{
		string sub = Path.Combine(_PlugInDir, Path.GetFileNameWithoutExtension(_SAMPLE));
		string path = _CopySample(sub);
		_CopySample(Path.Combine(_PlugInDir, "other"));

		using PlugInManager manager = new(_ListFile, _PlugInDir);
		Assert.That(manager.Entries.Select(m => m.Path), Is.EqualTo(new[] { Path.GetFullPath(path) }));
	}


	/// <summary>Tests that only assemblies with plug-ins are taken directly from the plug-in directory, which is the application
	///          directory with all its assemblies.</summary>
	[Test]
	public void Scan_OnlyPlugIns()
	{
		string path = _CopySample(_PlugInDir);
		File.WriteAllText(Path.Combine(_PlugInDir, "text.dll"), "This is not an assembly.");
		File.Copy(typeof(SqlMessage).Assembly.Location, Path.Combine(_PlugInDir, "core.dll"));
		File.Copy(typeof(IPlugIn).Assembly.Location, Path.Combine(_PlugInDir, "interface.dll"));

		using PlugInManager manager = new(_ListFile, _PlugInDir);
		Assert.That(manager.Entries.Select(m => m.Path), Is.EqualTo(new[] { Path.GetFullPath(path) }));
		using PlugInManager app = new(_ListFile);
		Assert.That(app.Directory, Is.EqualTo(Path.GetFullPath(AppContext.BaseDirectory)));
	}


	/// <summary>Tests adding, disabling, saving and removing entries.</summary>
	[Test]
	public void List_SaveAndReload()
	{
		_CopySample(_PlugInDir);
		string user = _CopySample(Path.Combine(_Dir, "elsewhere"));

		using(PlugInManager manager = new(_ListFile, _PlugInDir))
		{
			PlugInEntry added = manager.Add(user);
			Assert.Multiple(() =>
			{
				Assert.That(added.IsUserAdded, Is.True);
				Assert.That(manager.Add(user), Is.SameAs(added));
			});
			manager.Entries[0].IsEnabled = false;
			Assert.That(manager.Entries[0].State, Is.EqualTo(PlugInState.DISABLED));
			manager.Save();
		}

		using(PlugInManager manager = new(_ListFile, _PlugInDir))
		{
			Assert.That(manager.Entries, Has.Count.EqualTo(2));
			PlugInEntry dir = manager.Entries.Single(m => !m.IsUserAdded);
			PlugInEntry user2 = manager.Entries.Single(m => m.IsUserAdded);
			Assert.Multiple(() =>
			{
				Assert.That(dir.IsEnabled, Is.False);
				Assert.That(dir.State, Is.EqualTo(PlugInState.DISABLED));
				Assert.That(user2.Path, Is.EqualTo(Path.GetFullPath(user)));
				Assert.That(user2.IsEnabled, Is.True);
				Assert.That(manager.Remove(dir), Is.False);
				Assert.That(manager.Remove(user2), Is.True);
			});
			manager.Save();
		}

		using(PlugInManager manager = new(_ListFile, _PlugInDir))
		{
			Assert.That(manager.Entries, Has.Count.EqualTo(1));
			Assert.That(manager.Entries[0].IsEnabled, Is.False);
		}
	}


	/// <summary>Tests that disabled entries are not loaded.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Load_Disabled()
	{
		_CopySample(_PlugInDir);

		using PlugInHost host = new("test", new Version(1, 0), _Dir);
		using PlugInManager manager = new(_ListFile, _PlugInDir);
		manager.Entries[0].IsEnabled = false;

		Assert.That(manager.Load(host), Is.Empty);
		Assert.That(manager.Entries[0].State, Is.EqualTo(PlugInState.DISABLED));

		List<SqlMessage> messages = await _RunAsync("/guid");
		Assert.That(messages.Any(m => Guid.TryParse(m.Text, out _)), Is.False);
	}


	/// <summary>Tests entries that cannot be loaded.</summary>
	[Test]
	public void Load_Errors()
	{
		File.WriteAllText(Path.Combine(_Dir, "text.dll"), "This is not an assembly.");
		File.Copy(typeof(SqlMessage).Assembly.Location, Path.Combine(_Dir, "core.dll"));

		using PlugInHost host = new("test", new Version(1, 0), _Dir);
		using PlugInManager manager = new(_ListFile, _PlugInDir);
		manager.Add(Path.Combine(_Dir, "text.dll"));
		manager.Add(Path.Combine(_Dir, "core.dll"));
		PlugInEntry missing = manager.Add(Path.Combine(_Dir, "missing.dll"));
		Assert.That(missing.State, Is.EqualTo(PlugInState.MISSING));

		IReadOnlyList<PlugInEntry> failed = manager.Load(host);
		Assert.That(failed, Has.Count.EqualTo(3));

		PlugInEntry text = manager.Entries.Single(m => m.Path.EndsWith("text.dll"));
		PlugInEntry core = manager.Entries.Single(m => m.Path.EndsWith("core.dll"));
		Assert.Multiple(() =>
		{
			Assert.That(text.State, Is.EqualTo(PlugInState.FAILED));
			Assert.That(text.Message, Is.Not.Empty);
			Assert.That(core.State, Is.EqualTo(PlugInState.FAILED));
			Assert.That(core.InterfaceVersion, Is.Null);
			Assert.That(core.Message, Is.Not.Empty);
			Assert.That(missing.State, Is.EqualTo(PlugInState.MISSING));
		});
	}




	/// <summary>Tests importing a CSV file into an Oracle table with the bulk insert of Oracle (array binding): numbers, dates,
	///          time stamps, intervals, binary values, CLOB values and NULL, and a failed batch that is rolled back. The test
	///          needs a database; its connection string is read from the environment variable <c>RQOON_TEST_ORACLE</c>.</summary>
	[Test]
	public async Task Csv_ImportOracle()
	{
		string? cs = Environment.GetEnvironmentVariable("RQOON_TEST_ORACLE");
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set RQOON_TEST_ORACLE to the ODP.NET connection string of a test database."); }

		DbProviders.Register(new Robbiblubber.Data.Databases.Oracle.OracleProviderDescriptor());
		await using Robbiblubber.Data.Databases.Oracle.OracleProvider provider = new() { EnhancedConnectionString = cs! };
		await provider.OpenAsync();
		string t = "RQ_" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant() + "_CSV";
		ISqlInterpreter ip = provider.CreateInterpreter();
		async Task<List<object?[]>> run(string sql)
		{
			SqlRun r = new(sql);
			await r.CollectAsync(ip.ExecuteAsync(sql));
			Assert.That(r.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
			return r.Tables.SelectMany(m => m.Rows).ToList();
		}

		await run("CREATE TABLE " + t + " (id NUMBER(10) NOT NULL, name VARCHAR2(20), score NUMBER(5,2), d DATE, ts TIMESTAMP, iv INTERVAL DAY TO SECOND, b RAW(4), c CLOB)");
		try
		{
			ICatalogItem table = (await provider.Catalog.FindAsync(t, CatalogKind.Table))!;
			_TestContext context = new(null, null, table, provider);
			IReadOnlyList<(string Name, Type Type)> columns = await _CsvImporter._GetColumnsAsync(context, table);
			Assert.That(columns.Select(m => m.Name), Is.EqualTo(new[] { "ID", "NAME", "SCORE", "D", "TS", "IV", "B", "C" }));

			string file = Path.Combine(_Dir, "oracle.csv");
			File.WriteAllText(file, "ID;NAME;SCORE;D;TS;IV;B;C\r\n1;Alice;1.5;2024-02-29;2024-01-02 03:04:05.678;1.05:00:00;0x0102;long text\r\n2;;;;;;;\r\n3;\"O'Hara\";-2;;;;;\r\n");
			(string, int)[] map = [ ("ID", 0), ("NAME", 1), ("SCORE", 2), ("D", 3), ("TS", 4), ("IV", 5), ("B", 6), ("C", 7) ];
			Assert.That(await _CsvImporter._ImportAsync(file, context, table, new _CsvImportOptions(), map, null), Is.EqualTo(3));

			Assert.That(await run("SELECT id, name, score, TO_CHAR(d, 'YYYY-MM-DD'), TO_CHAR(ts, 'YYYY-MM-DD HH24:MI:SS.FF3'), TO_CHAR(iv), RAWTOHEX(b), TO_CHAR(c) FROM " + t + " ORDER BY id"),
						Is.EqualTo(new List<object?[]> { new object?[] { 1m, "Alice", 1.5m, "2024-02-29", "2024-01-02 03:04:05.678", "+01 05:00:00.000000", "0102", "long text" },
														 new object?[] { 2m, null, null, null, null, null, null, null },
														 new object?[] { 3m, "O'Hara", -2m, null, null, null, null, null } }));

			File.WriteAllText(file, "ID;NAME\r\n4;Dora\r\n;Emil\r\n");
			_CsvImportException? ex = await Assert.ThrowsAsync<_CsvImportException>(async () => await _CsvImporter._ImportAsync(file, context, table, new _CsvImportOptions(), [ ("ID", 0), ("NAME", 1) ], null));
			Assert.That(ex!._Line, Is.EqualTo(2), "Array binding reports the lines of the batch.");
			Assert.That(ex.Message, Does.Contain("2–3").And.Contain("ORA-01400"));
			Assert.That((await run("SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(3m));
		}
		finally { await run("DROP TABLE " + t + " PURGE"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _TestEditor                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements an editor for tests.</summary>
	private sealed class _TestEditor: IPlugInEditor
	{
		/// <summary>Gets the inserted texts.</summary>
		public List<string> Inserted { get; } = [];

		/// <inheritdoc/>
		public string Text { get { return string.Concat(Inserted); } }

		/// <inheritdoc/>
		public string SelectedText { get { return string.Empty; } }

		/// <inheritdoc/>
		public bool IsReadOnly { get; init; }

		/// <inheritdoc/>
		public int SelectionStart { get { return Text.Length; } }

		/// <inheritdoc/>
		public int SelectionLength { get { return 0; } }

		/// <inheritdoc/>
		public SqlStatement? CurrentStatement { get { return null; } }

		/// <inheritdoc/>
		public void Insert(string text) { Inserted.Add(text); }

		/// <inheritdoc/>
		public void Replace(int start, int length, string text) { Inserted.Add(text); }

		/// <inheritdoc/>
		public void Select(int start, int length) {}

		/// <inheritdoc/>
		public string GetExecutionText(out int offset)
		{
			offset = 0;
			return Text;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _TestWindow                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a window for tests.</summary>
	private sealed class _TestWindow: IPlugInWindow
	{
		/// <inheritdoc/>
		public event EventHandler? ConnectionChanged { add {} remove {} }

		/// <inheritdoc/>
		public event EventHandler? ScriptTabChanged { add {} remove {} }

		/// <inheritdoc/>
		public event EventHandler<PlugInRunEventArgs>? RunCompleted { add {} remove {} }

		/// <inheritdoc/>
		public event EventHandler? Closed { add {} remove {} }

		/// <inheritdoc/>
		public object Owner { get { return this; } }

		/// <inheritdoc/>
		public string? ConnectionName { get { return null; } }

		/// <inheritdoc/>
		public string? ConnectionKey { get { return null; } }

		/// <inheritdoc/>
		public bool IsConnected { get { return false; } }

		/// <inheritdoc/>
		public ISqlLanguage? Language { get { return null; } }

		/// <inheritdoc/>
		public string? ProviderName { get { return null; } }

		/// <inheritdoc/>
		public bool IsClosed { get { return false; } }

		/// <inheritdoc/>
		public IPlugInContext CreateContext() { return new _TestContext(null); }

		/// <inheritdoc/>
		public bool UsesInterpreter(ISqlInterpreter interpreter) { return false; }

		/// <inheritdoc/>
		public bool IsPanelVisible(string key) { return false; }

		/// <inheritdoc/>
		public object? ShowPanel(string key) { return null; }

		/// <inheritdoc/>
		public void HidePanel(string key) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _SyncProgress                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class reports progress synchronously.</summary>
	/// <param name="report">Function that receives the progress.</param>
	private sealed class _SyncProgress(Action<int> report): IProgress<int>
	{
		/// <inheritdoc/>
		public void Report(int value) { report(value); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _TestContext                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a plug-in context for tests.</summary>
	/// <param name="editor">Editor.</param>
	/// <param name="table">Table.</param>
	/// <param name="item">Catalog item.</param>
	/// <param name="provider">Connection of the window, NULL if the context is not connected; separate connections are clones of it.</param>
	/// <param name="scriptTab">Interpreter of the script tab, NULL for none.</param>
	private sealed class _TestContext(IPlugInEditor? editor, SqlTable? table = null, ICatalogItem? item = null, IDbProvider? provider = null,
									  ISqlInterpreter? scriptTab = null): IPlugInContext
	{
		/// <summary>Gets the messages.</summary>
		public List<string> Messages { get; } = [];

		/// <summary>Gets the clipboard text.</summary>
		public string? Clipboard { get; private set; }

		/// <inheritdoc/>
		public string? ConnectionName { get { return null; } }

		/// <inheritdoc/>
		public bool IsConnected { get { return (provider is not null); } }

		/// <inheritdoc/>
		public ISqlLanguage? Language { get { return provider?.Descriptor.Language; } }

		/// <inheritdoc/>
		public string? ProviderName { get { return provider?.Descriptor.DisplayName; } }

		/// <inheritdoc/>
		public string? ServerVersion { get { return null; } }

		/// <inheritdoc/>
		public ICatalog? Catalog { get { return null; } }

		/// <inheritdoc/>
		public IPlugInWindow? Window { get { return null; } }

		/// <summary>Gets the texts of the opened script tabs.</summary>
		public List<string> OpenedTabs { get; } = [];

		/// <inheritdoc/>
		public void OpenScriptTab(string text) { OpenedTabs.Add(text); }

		/// <inheritdoc/>
		public IPlugInEditor? Editor { get; } = editor;

		/// <inheritdoc/>
		public SqlTable? Table { get; } = table;

		/// <inheritdoc/>
		public ICatalogItem? CatalogItem { get; } = item;

		/// <inheritdoc/>
		public PlugInLogEntry? LogEntry { get { return null; } }

		/// <inheritdoc/>
		public object? Owner { get { return null; } }

		/// <inheritdoc/>
		public bool HasScriptTab { get { return (scriptTab is not null); } }

		/// <inheritdoc/>
		public void ShowMessage(string text) { Messages.Add(text); }

		/// <inheritdoc/>
		public void ShowError(string text) { Messages.Add(text); }

		/// <inheritdoc/>
		public void SetClipboardText(string text) { Clipboard = text; }

		/// <summary>Gets the interpreter for a connection.</summary>
		/// <param name="connection">Connection.</param>
		/// <param name="cancellationToken">Cancellation token.</param>
		/// <returns>Returns the interpreter and the separate connection, NULL for the script tab.</returns>
		private async Task<(ISqlInterpreter Interpreter, IDbProvider? Separate)> _GetAsync(PlugInConnection connection, CancellationToken cancellationToken)
		{
			if(provider is null) { throw new InvalidOperationException("The context is not connected."); }
			if(connection == PlugInConnection.SCRIPT_TAB) { return ((scriptTab ?? throw new InvalidOperationException("There is no script tab.")), null); }

			IDbProvider p = provider.Clone();
			await p.OpenAsync(cancellationToken);
			return (p.Descriptor.CreateInterpreter(p), p);
		}

		/// <inheritdoc/>
		public async Task<ISqlRowReader> OpenReaderAsync(string query, PlugInConnection connection = PlugInConnection.SEPARATE, CancellationToken cancellationToken = default)
		{
			(ISqlInterpreter interpreter, IDbProvider? separate) = await _GetAsync(connection, cancellationToken);
			try
			{
				ISqlRowReader rval = await interpreter.OpenReaderAsync(query, cancellationToken);
				return ((separate is null) ? rval : new _OwnedReader(rval, separate));
			}
			catch(Exception)
			{
				if(separate is not null) { await separate.DisposeAsync(); }
				throw;
			}
		}

		/// <summary>Gets how often the catalog has been refreshed.</summary>
		public int Refreshes { get; private set; }

		/// <inheritdoc/>
		public async IAsyncEnumerable<SqlResult> ExecuteAsync(string script, PlugInConnection connection = PlugInConnection.SEPARATE, SqlExecutionOptions? options = null,
															  [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
		{
			(ISqlInterpreter interpreter, IDbProvider? separate) = await _GetAsync(connection, cancellationToken);
			try
			{
				await foreach(SqlResult i in interpreter.ExecuteAsync(script, options, cancellationToken)) { yield return i; }
			}
			finally
			{
				if(separate is not null) { await separate.DisposeAsync(); }
			}
		}

		/// <inheritdoc/>
		public Task<SqlRun?> RunInScriptTabAsync(string script) { return Task.FromResult<SqlRun?>(null); }

		/// <inheritdoc/>
		public void RefreshCatalog() { Refreshes++; }

		/// <inheritdoc/>
		public async Task<ISqlBulkInsert> BeginBulkInsertAsync(string table, IReadOnlyList<string> columns, SqlBulkOptions? options = null,
															   PlugInConnection connection = PlugInConnection.SEPARATE, CancellationToken cancellationToken = default)
		{
			(ISqlInterpreter interpreter, IDbProvider? separate) = await _GetAsync(connection, cancellationToken);
			try
			{
				ISqlBulkInsert rval = await interpreter.BeginBulkInsertAsync(table, columns, options, cancellationToken);
				return ((separate is null) ? rval : new _OwnedBulkInsert(rval, separate));
			}
			catch(Exception)
			{
				if(separate is not null) { await separate.DisposeAsync(); }
				throw;
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _OwnedReader                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a reader that closes its connection when it is disposed.</summary>
	/// <param name="reader">Reader.</param>
	/// <param name="connection">Connection.</param>
	private sealed class _OwnedReader(ISqlRowReader reader, IDbProvider connection): ISqlRowReader
	{
		/// <inheritdoc/>
		public IReadOnlyList<SqlColumn> Columns { get { return reader.Columns; } }

		/// <inheritdoc/>
		public long RowCount { get { return reader.RowCount; } }

		/// <inheritdoc/>
		public ValueTask<object?[]?> ReadAsync(CancellationToken cancellationToken = default) { return reader.ReadAsync(cancellationToken); }

		/// <inheritdoc/>
		public async ValueTask DisposeAsync()
		{
			await reader.DisposeAsync();
			await connection.DisposeAsync();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _OwnedBulkInsert                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a bulk insert that closes its connection when it is disposed.</summary>
	/// <param name="insert">Bulk insert.</param>
	/// <param name="connection">Connection.</param>
	private sealed class _OwnedBulkInsert(ISqlBulkInsert insert, IDbProvider connection): ISqlBulkInsert
	{
		/// <inheritdoc/>
		public string Table { get { return insert.Table; } }

		/// <inheritdoc/>
		public IReadOnlyList<SqlColumn> Columns { get { return insert.Columns; } }

		/// <inheritdoc/>
		public bool OwnsTransaction { get { return insert.OwnsTransaction; } }

		/// <inheritdoc/>
		public long RowCount { get { return insert.RowCount; } }

		/// <inheritdoc/>
		public long CommittedCount { get { return insert.CommittedCount; } }

		/// <inheritdoc/>
		public ValueTask WriteAsync(IReadOnlyList<object?> values, CancellationToken cancellationToken = default) { return insert.WriteAsync(values, cancellationToken); }

		/// <inheritdoc/>
		public Task<long> FlushAsync(CancellationToken cancellationToken = default) { return insert.FlushAsync(cancellationToken); }

		/// <inheritdoc/>
		public Task<long> CompleteAsync(CancellationToken cancellationToken = default) { return insert.CompleteAsync(cancellationToken); }

		/// <inheritdoc/>
		public async ValueTask DisposeAsync()
		{
			await insert.DisposeAsync();
			await connection.DisposeAsync();
		}
	}
}
