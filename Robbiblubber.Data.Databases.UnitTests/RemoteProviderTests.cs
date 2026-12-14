namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

using Robbiblubber.Data.Databases.Remote;
using Robbiblubber.Data.Remote.Client;



/// <summary>This class tests the robbiblubber.org Remote provider against the PHP host on the web server of PHP.</summary>
/// <remarks>The tests that need a host start <c>php -S</c> with the PHP host of the output (<c>rqhost-php</c>), a token and an
///          access rule for SQLite files in the temporary directory. They need PHP 8.2 or later with pdo_sqlite on the path;
///          otherwise they are ignored.</remarks>
[NonParallelizable]
public class RemoteProviderTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Token of the test host.</summary>
	private const string _TOKEN = "remote-test-token";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Directory of the test host.</summary>
	private string _Dir = string.Empty;

	/// <summary>Web server, NULL if it has not been started.</summary>
	private Process? _Server = null;

	/// <summary>Endpoint of the web server.</summary>
	private string _Endpoint = string.Empty;

	/// <summary>Provider, NULL if the test needs none.</summary>
	private RemoteProvider? _Provider = null;

	/// <summary>Database file of the test.</summary>
	private string _DatabaseFile = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a free TCP port.</summary>
	/// <returns>Returns the port.</returns>
	private static int _GetFreePort()
	{
		using TcpListener l = new(IPAddress.Loopback, 0);
		l.Start();
		return ((IPEndPoint) l.LocalEndpoint).Port;
	}


	/// <summary>Quotes a string for PHP.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the PHP literal.</returns>
	private static string _PhpString(string value)
	{
		return "'" + value.Replace("\\", "\\\\").Replace("'", "\\'") + "'";
	}


	/// <summary>Opens a provider and returns the exception.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the exception, NULL if the provider has been opened.</returns>
	private static async Task<Exception?> _OpenFailsAsync(RemoteProvider provider)
	{
		try { await provider.OpenAsync(); }
		catch(Exception ex) { return ex; }
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Starts the web server unless it runs, or ignores the test if PHP is not available.</summary>
	private void _RequireServer()
	{
		PdoTests._RequirePhp();
		if(_Server is not null) { return; }

		string config = Path.Combine(_Dir, "rqhost.config.php");
		File.WriteAllText(config, "<?php\nreturn ['http' => ['token' => '" + _TOKEN + "', 'sessionKey' => 'remote-test-session-key-0123456789'],\n" +
								  "        'access' => ['rules' => [['driver' => 'sqlite', 'path' => " + _PhpString(Path.Combine(_Dir, "*.db")) + "]]]];\n");

		int port = _GetFreePort();
		ProcessStartInfo info = new("php") { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
		info.ArgumentList.Add("-S");
		info.ArgumentList.Add($"127.0.0.1:{port}");
		info.ArgumentList.Add(PdoProvider.DefaultHostScript);
		info.Environment["RQHOST_CONFIG"] = config;

		_Server = Process.Start(info)!;
		_Server.ErrorDataReceived += (s, e) => {};
		_Server.OutputDataReceived += (s, e) => {};
		_Server.BeginErrorReadLine();
		_Server.BeginOutputReadLine();
		_Endpoint = $"http://127.0.0.1:{port}/";

		for(int i = 0; i < 50; i++)
		{
			try
			{
				using TcpClient c = new();
				c.Connect(IPAddress.Loopback, port);
				return;
			}
			catch(SocketException) { Thread.Sleep(100); }
		}
		Assert.Fail("The PHP web server did not start.");
	}


	/// <summary>Creates a provider for the database of the test on the test host.</summary>
	/// <returns>Returns the provider.</returns>
	private RemoteProvider _Create()
	{
		_RequireServer();
		_Provider = new() { Endpoint = _Endpoint, Token = _TOKEN, Target = "sqlite:" + _DatabaseFile.Replace('\\', '/'), TreatAs = RemoteProviderBase.TREAT_AS_GENERIC };
		return _Provider;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider and creates the directory of the host.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new RemoteProviderDescriptor());
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon_remote_" + Guid.NewGuid().ToString("N")[..12]);
		Directory.CreateDirectory(_Dir);
	}


	/// <summary>Stops the web server and deletes the directory of the host.</summary>
	[OneTimeTearDown]
	public void TearDown()
	{
		if(_Server is not null)
		{
			try { _Server.Kill(true); }
			catch(Exception) {}
			_Server.Dispose();
			_Server = null;
		}
		try { Directory.Delete(_Dir, true); }
		catch(Exception) {}
	}


	/// <summary>Gives the test a profile file and a database file of its own.</summary>
	[SetUp]
	public void SetUpTest()
	{
		string id = Guid.NewGuid().ToString("N")[..12];
		_DatabaseFile = Path.Combine(_Dir, "test_" + id + ".db");
		_RemoteProfile._FileName = Path.Combine(_Dir, "test_" + id + ".profiles");
		_RemoteProfile._Reset();
	}


	/// <summary>Closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		try
		{
			if(_Provider is not null) { await _Provider.DisposeAsync(); }
		}
		finally
		{
			_Provider = null;
			_RemoteProfile._FileName = null;
			_RemoteProfile._Reset();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the descriptor: key, name, optional.</summary>
	[Test]
	public void Descriptor()
	{
		RemoteProviderDescriptor d = new();
		Assert.That((d.Key, d.DisplayName, d.HelpPage), Is.EqualTo(("remote", "robbiblubber.org Remote", "provider-remote")));
		Assert.That(DbProviders.Create(RemoteProviderDescriptor.KEY), Is.InstanceOf<RemoteProvider>());
	}


	/// <summary>Tests the connection string built from the settings.</summary>
	[Test]
	public void ConnectionString_FromSettings()
	{
		RemoteProvider p = new() { Endpoint = " https://server/rq/ ", Token = "secret", Target = "pgsql:host=db;dbname=shop", Username = "joe", Password = "pw" };
		RemoteConnectionStringBuilder b = new(p.ConnectionString);
		Assert.That((b.Endpoint, b.Token, b.Target, b.UserId, b.Password), Is.EqualTo(("https://server/rq/", "secret", "pgsql:host=db;dbname=shop", "joe", "pw")));
		Assert.That((b.Codec, b.Command), Is.EqualTo(((string?) null, (string?) null)), "msgpack is the default and is not written.");

		p.Codec = "JSON";
		p.Target = " ";
		p.Token = string.Empty;
		b = new(p.ConnectionString);
		Assert.That((b.Codec, b.Target, b.Token), Is.EqualTo(("json", (string?) null, (string?) null)));
	}


	/// <summary>Tests that invalid settings cannot build a connection string.</summary>
	[Test]
	public void ConnectionString_Invalid()
	{
		Assert.That(() => new RemoteProvider().ConnectionString, Throws.InstanceOf<InvalidOperationException>().With.Message.Contain("endpoint"));
		Assert.That(() => new RemoteProvider() { Endpoint = "ftp://server/" }.ConnectionString, Throws.InstanceOf<InvalidOperationException>().With.Message.Contain("ftp://server/"));
		Assert.That(() => new RemoteProvider() { Endpoint = "server/rq" }.ConnectionString, Throws.InstanceOf<InvalidOperationException>());
		Assert.That(() => new RemoteProvider() { Endpoint = "http://server/", Codec = "xml" }.ConnectionString, Throws.InstanceOf<InvalidOperationException>().With.Message.Contain("\"xml\""));
	}


	/// <summary>Tests the driver name of targets.</summary>
	[Test]
	public void DriverName()
	{
		Assert.That(RemoteProvider._GetDriverNameOf("jdbc:postgresql://db/shop"), Is.EqualTo("postgresql"));
		Assert.That(RemoteProvider._GetDriverNameOf("sqlite:Data Source=a.db"), Is.EqualTo("sqlite"));
		Assert.That(RemoteProvider._GetDriverNameOf("pgsql:host=db"), Is.EqualTo("pgsql"));
		Assert.That(RemoteProvider._GetDriverNameOf(string.Empty), Is.Null);
	}


	/// <summary>Tests the codec choices.</summary>
	[Test]
	public void CodecChoices()
	{
		Assert.That(RemoteProvider.GetCodecChoices(), Is.EqualTo(new[] { "msgpack", "json" }));
	}


	/// <summary>Tests statements and the generic catalog over HTTP, with both codecs.</summary>
	/// <param name="codec">Codec.</param>
	/// <returns>Returns a task.</returns>
	[TestCase("msgpack")]
	[TestCase("json")]
	public async Task Http_Statements(string codec)
	{
		RemoteProvider p = _Create();
		p.Codec = codec;
		await p.OpenAsync();

		SqlRun run = new(string.Empty);
		await run.CollectAsync(p.CreateInterpreter().ExecuteAsync("CREATE TABLE item (id INTEGER PRIMARY KEY, name TEXT);\n" +
																  "INSERT INTO item VALUES (1, 'a');\n/set id = 1\nSELECT name FROM item WHERE id = :id"));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join(", ", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That(run.Tables.Single().Rows[0][0], Is.EqualTo("a"));

		p.Catalog.Invalidate();
		RemoteServerItem server = (RemoteServerItem) p.Catalog.Items.Single();
		IReadOnlyList<CatalogProperty> props = await server.GetPropertiesAsync();
		Assert.That(props.Single(m => m.Key == "endpoint").Value, Is.EqualTo(_Endpoint));
		Assert.That(props.Single(m => m.Key == "target").Value, Is.EqualTo(p.Target));
		Assert.That(props.Single(m => m.Key == "driver").Value, Is.EqualTo("sqlite"));
		Assert.That(props.Any(m => m.Key == "process"), Is.False, "An HTTP host has no process of the provider.");

		IReadOnlyList<ICatalogItem> tables = await (await server.GetChildrenAsync())[0].GetChildrenAsync();
		Assert.That(tables.Select(m => m.Name), Does.Contain("item"));
	}


	/// <summary>Tests that a wrong token is explained.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Http_WrongToken()
	{
		RemoteProvider p = _Create();
		p.Token = "wrong";

		Exception? ex = await _OpenFailsAsync(p);
		Assert.That(ex, Is.InstanceOf<DbException>());
		Assert.That(ex!.Message, Does.Contain("401"));
		Assert.That(ex.Message, Does.Contain("The host rejected the token"));
	}


	/// <summary>Tests that an empty target is passed to the host and its error is explained.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Http_EmptyTarget()
	{
		RemoteProvider p = _Create();
		p.Target = string.Empty;

		Exception? ex = await _OpenFailsAsync(p);
		Assert.That(ex, Is.InstanceOf<DbException>());
		Assert.That(ex!.Message, Does.Contain("No driver accepts the connection string."));
		Assert.That(ex.Message, Does.Contain("The host has no default connection"));
	}


	/// <summary>Tests that a host that cannot be reached is explained.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Http_Unreachable()
	{
		_Provider = new() { Endpoint = $"http://127.0.0.1:{_GetFreePort()}/", Target = "sqlite:x.db", Timeout = 10 };

		Exception? ex = await _OpenFailsAsync(_Provider);
		Assert.That(ex, Is.InstanceOf<DbException>());
		Assert.That(ex!.Message, Does.Contain("Check the address and that the host is running"));
	}


	/// <summary>Tests that the access rules of the host apply.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Http_AccessDenied()
	{
		RemoteProvider p = _Create();
		p.Target = "sqlite::memory:";

		Exception? ex = await _OpenFailsAsync(p);
		Assert.That(p.IsAuthenticationError(ex!), Is.True);
	}
}
