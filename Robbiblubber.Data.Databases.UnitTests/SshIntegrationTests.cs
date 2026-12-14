namespace Robbiblubber.Data.Databases.UnitTests;

using System.Net.Sockets;
using System.Text;

using Robbiblubber.Data.Databases.Ssh;



/// <summary>This class tests SSH tunnels against a real SSH server.</summary>
/// <remarks><para>The tests with a server run only if the environment variable <c>RQOON_TEST_SSH</c> holds
///          <c>user:password@host[:port]</c>; otherwise they are ignored. The tunnel forwards to the SSH port of the server itself
///          (as <c>127.0.0.1</c> from the server's view), so no database is needed: the test reads the SSH banner through the
///          tunnel. The server must allow TCP forwarding.</para>
///          <para>The key file tests also need <c>RQOON_TEST_SSH_KEY</c> (path of a private key the user accepts) and
///          <c>RQOON_TEST_SSH_KEY_PASSPHRASE</c> (its passphrase, the key must have one). The agent test needs an SSH agent
///          (OpenSSH agent or Pageant) with a key the user accepts; without one it is ignored.</para>
///          <para>Known host keys are kept in a temporary store; the <c>known_hosts</c> file of the user is not read.</para></remarks>
[NonParallelizable]
public class SshIntegrationTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Server user, NULL if no server is configured.</summary>
	private string? _User = null;

	/// <summary>Password.</summary>
	private string _Password = string.Empty;

	/// <summary>Server host.</summary>
	private string _Host = string.Empty;

	/// <summary>Server port.</summary>
	private int _Port = 22;

	/// <summary>Temporary host key store file.</summary>
	private string _StoreFile = null!;

	/// <summary>Number of host key questions.</summary>
	private int _HostKeyQuestions = 0;

	/// <summary>Secret questions.</summary>
	private List<DbSshSecretRequest> _SecretQuestions = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Ignores the test if no server is configured.</summary>
	private void _RequireServer()
	{
		if(_User is null) { Assert.Ignore("RQOON_TEST_SSH is not set."); }
	}


	/// <summary>Creates tunnel settings for the server.</summary>
	/// <param name="password">Password, NULL for the configured one.</param>
	/// <returns>Returns the settings.</returns>
	private DbSshTunnelSettings _CreateSettings(string? password = null)
	{
		return new() { Host = _Host, Port = _Port, User = _User!, Password = (password ?? _Password), Target = new("127.0.0.1", _Port) };
	}


	/// <summary>Reads the first bytes the target sends through a tunnel.</summary>
	/// <param name="tunnel">Tunnel.</param>
	/// <returns>Returns the text.</returns>
	private static async Task<string> _ReadBannerAsync(IDbSshTunnel tunnel)
	{
		using TcpClient c = new();
		await c.ConnectAsync(tunnel.LocalEndpoint.Host, tunnel.LocalEndpoint.Port);

		byte[] buf = new byte[64];
		using CancellationTokenSource cts = new(TimeSpan.FromSeconds(10));
		int n = await c.GetStream().ReadAsync(buf, cts.Token);
		return Encoding.ASCII.GetString(buf, 0, n);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the configuration.</summary>
	[OneTimeSetUp]
	public void OneTimeSetUp()
	{
		string? v = Environment.GetEnvironmentVariable("RQOON_TEST_SSH");
		if(string.IsNullOrWhiteSpace(v)) { return; }

		int at = v.LastIndexOf('@');
		string cred = v.Substring(0, at);
		string server = v.Substring(at + 1);
		int colon = cred.IndexOf(':');

		_User = ((colon < 0) ? cred : cred.Substring(0, colon));
		_Password = ((colon < 0) ? string.Empty : cred.Substring(colon + 1));
		colon = server.LastIndexOf(':');
		_Host = ((colon < 0) ? server : server.Substring(0, colon));
		_Port = ((colon < 0) ? 22 : int.Parse(server.Substring(colon + 1)));
	}


	/// <summary>Installs the connector, a temporary store and counting handlers.</summary>
	[SetUp]
	public async Task SetUp()
	{
		await DbSsh.CloseAllAsync();
		SshConnector._Reset();

		_StoreFile = Path.Combine(Path.GetTempPath(), "rqoon-ssh-" + Guid.NewGuid().ToString("N") + ".knownhosts");
		DbSsh.HostKeyStore = new DdnSshHostKeyStore(_StoreFile);
		DbSsh.Connector = new SshConnector() { KnownHostsFile = null };
		DbSsh.HostKeyHandler = (m, n) => { _HostKeyQuestions++; return Task.FromResult(DbSshHostKeyDecision.ACCEPT_ALWAYS); };
		DbSsh.SecretHandler = null;
		DbSsh.PromptHandler = null;
		DbSsh.ConnectTimeout = TimeSpan.FromSeconds(10);

		_HostKeyQuestions = 0;
		_SecretQuestions = new();
	}


	/// <summary>Removes the handlers and the store.</summary>
	[TearDown]
	public async Task TearDown()
	{
		await DbSsh.CloseAllAsync();
		DbSsh.Connector = null;
		DbSsh.HostKeyHandler = null;
		DbSsh.SecretHandler = null;
		DbSsh.HostKeyStore = new DdnSshHostKeyStore();
		DbSsh.ConnectTimeout = TimeSpan.FromSeconds(15);
		SshConnector._Reset();

		try { File.Delete(_StoreFile); } catch(IOException) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>A server that cannot be reached is a connection error; no server is needed for this test.</summary>
	[Test]
	public async Task Unreachable()
	{
		DbSshTunnelSettings s = new() { Host = "127.0.0.1", Port = 1, User = "x", Password = "y", Target = new("127.0.0.1", 5432) };

		DbSshException? ex = await Assert.ThrowsAsync<DbSshException>(() => DbSsh.Connector!.OpenAsync(s));
		Assert.That(ex!.Kind, Is.EqualTo(DbSshErrorKind.CONNECTION));
		Assert.That(ex.Message, Does.StartWith("SSH: "));
	}


	/// <summary>A missing key file is reported before connecting; no server is needed for this test.</summary>
	[Test]
	public async Task KeyFile_Missing()
	{
		DbSshTunnelSettings s = new()
		{
			Host = "127.0.0.1", Port = 1, User = "x", Authentication = DbSshAuthentication.KEY_FILE,
			KeyFile = Path.Combine(Path.GetTempPath(), "missing-" + Guid.NewGuid().ToString("N")), Target = new("127.0.0.1", 5432)
		};

		DbSshException? ex = await Assert.ThrowsAsync<DbSshException>(() => DbSsh.Connector!.OpenAsync(s));
		Assert.That(ex!.Kind, Is.EqualTo(DbSshErrorKind.KEY_FILE));
	}


	/// <summary>The tunnel forwards to the target; the host key is asked once and saved.</summary>
	[Test]
	public async Task Password_Tunnel()
	{
		_RequireServer();

		await using(IDbSshTunnel t = await DbSsh.Connector!.OpenAsync(_CreateSettings()))
		{
			Assert.That(t.IsConnected, Is.True);
			Assert.That(t.LocalEndpoint.Host, Is.EqualTo("127.0.0.1"));
			Assert.That(await _ReadBannerAsync(t), Does.StartWith("SSH-2.0"));
		}
		Assert.That(_HostKeyQuestions, Is.EqualTo(1));
		Assert.That(DbSsh.HostKeyStore.Find(_Host, _Port), Has.Count.EqualTo(1));

		SshConnector._Reset();
		await using(IDbSshTunnel t = await DbSsh.Connector!.OpenAsync(_CreateSettings()))
		{
			Assert.That(t.IsConnected, Is.True);
		}
		Assert.That(_HostKeyQuestions, Is.EqualTo(1));
	}


	/// <summary>An unknown host key is rejected without handler; a key accepted once is not saved.</summary>
	[Test]
	public async Task HostKey_Unknown()
	{
		_RequireServer();

		DbSsh.HostKeyHandler = null;
		DbSshException? ex = await Assert.ThrowsAsync<DbSshException>(() => DbSsh.Connector!.OpenAsync(_CreateSettings()));
		Assert.That(ex!.Kind, Is.EqualTo(DbSshErrorKind.HOST_KEY_REJECTED));
		Assert.That(ex.Message, Does.Contain("SHA256:"));

		DbSshHostKeyRequest? asked = null;
		DbSsh.HostKeyHandler = (m, n) => { asked = m; return Task.FromResult(DbSshHostKeyDecision.ACCEPT_ONCE); };
		await using(IDbSshTunnel t = await DbSsh.Connector!.OpenAsync(_CreateSettings()))
		{
			Assert.That(t.IsConnected, Is.True);
		}
		Assert.That(asked!.Status, Is.EqualTo(DbSshHostKeyStatus.UNKNOWN));
		Assert.That(asked.Key.Port, Is.EqualTo(_Port));
		Assert.That(DbSsh.HostKeyStore.Find(_Host, _Port), Is.Empty);
	}


	/// <summary>A changed host key is reported as changed and rejected unless it is accepted.</summary>
	[Test]
	public async Task HostKey_Changed()
	{
		_RequireServer();

		await (await DbSsh.Connector!.OpenAsync(_CreateSettings())).DisposeAsync();
		DbSshHostKey known = DbSsh.HostKeyStore.Find(_Host, _Port).Single();
		byte[] other = (byte[]) known.Key.Clone();
		other[^1] ^= 0xFF;
		DbSsh.HostKeyStore.Save(new(_Host, _Port, known.Algorithm, other));
		SshConnector._Reset();

		DbSshHostKeyRequest? asked = null;
		DbSsh.HostKeyHandler = (m, n) => { asked = m; return Task.FromResult(DbSshHostKeyDecision.REJECT); };
		DbSshException? ex = await Assert.ThrowsAsync<DbSshException>(() => DbSsh.Connector!.OpenAsync(_CreateSettings()));
		Assert.That(ex!.Kind, Is.EqualTo(DbSshErrorKind.HOST_KEY_CHANGED));
		Assert.That(asked!.Status, Is.EqualTo(DbSshHostKeyStatus.CHANGED));
		Assert.That(asked.KnownKey!.Key, Is.EqualTo(other));

		DbSsh.HostKeyHandler = (m, n) => Task.FromResult(DbSshHostKeyDecision.ACCEPT_ALWAYS);
		await (await DbSsh.Connector!.OpenAsync(_CreateSettings())).DisposeAsync();
		Assert.That(DbSsh.HostKeyStore.Find(_Host, _Port).Single().Matches(known), Is.True);
	}


	/// <summary>A missing password is asked for, a wrong one asked again; the answer is kept for the session.</summary>
	[Test]
	public async Task Password_Asked()
	{
		_RequireServer();

		DbSsh.SecretHandler = (m, n) =>
		{
			_SecretQuestions.Add(m);
			return Task.FromResult<string?>((_SecretQuestions.Count == 1) ? "wrong" : _Password);
		};

		await (await DbSsh.Connector!.OpenAsync(_CreateSettings(string.Empty))).DisposeAsync();
		Assert.That(_SecretQuestions, Has.Count.EqualTo(2));
		Assert.That(_SecretQuestions[0].Kind, Is.EqualTo(DbSshSecretKind.PASSWORD));
		Assert.That(_SecretQuestions[0].Retry, Is.False);
		Assert.That(_SecretQuestions[1].Retry, Is.True);

		await (await DbSsh.Connector!.OpenAsync(_CreateSettings(string.Empty))).DisposeAsync();
		Assert.That(_SecretQuestions, Has.Count.EqualTo(2));
	}


	/// <summary>A wrong configured password is an authentication error without handler; cancelling the question cancels.</summary>
	[Test]
	public async Task Password_Wrong()
	{
		_RequireServer();

		DbSshException? ex = await Assert.ThrowsAsync<DbSshException>(() => DbSsh.Connector!.OpenAsync(_CreateSettings("wrong")));
		Assert.That(ex!.Kind, Is.EqualTo(DbSshErrorKind.AUTHENTICATION));

		DbSsh.SecretHandler = (m, n) => Task.FromResult<string?>(null);
		Assert.That(async () => await DbSsh.Connector!.OpenAsync(_CreateSettings("wrong")), Throws.InstanceOf<OperationCanceledException>());
	}


	/// <summary>A key file with passphrase: the passphrase is asked for, a wrong one asked again.</summary>
	[Test]
	public async Task KeyFile_Passphrase()
	{
		_RequireServer();
		string? key = Environment.GetEnvironmentVariable("RQOON_TEST_SSH_KEY");
		string? phrase = Environment.GetEnvironmentVariable("RQOON_TEST_SSH_KEY_PASSPHRASE");
		if(string.IsNullOrWhiteSpace(key) || string.IsNullOrEmpty(phrase)) { Assert.Ignore("RQOON_TEST_SSH_KEY is not set."); }

		DbSshTunnelSettings s = new()
		{
			Host = _Host, Port = _Port, User = _User!, Authentication = DbSshAuthentication.KEY_FILE, KeyFile = key, Target = new("127.0.0.1", _Port)
		};

		DbSshException? ex = await Assert.ThrowsAsync<DbSshException>(() => DbSsh.Connector!.OpenAsync(s));
		Assert.That(ex!.Kind, Is.EqualTo(DbSshErrorKind.KEY_FILE));

		DbSsh.SecretHandler = (m, n) =>
		{
			_SecretQuestions.Add(m);
			return Task.FromResult<string?>((_SecretQuestions.Count == 1) ? "wrong" : phrase);
		};
		await using(IDbSshTunnel t = await DbSsh.Connector!.OpenAsync(s))
		{
			Assert.That(await _ReadBannerAsync(t), Does.StartWith("SSH-2.0"));
		}
		Assert.That(_SecretQuestions.Select(m => m.Kind), Is.All.EqualTo(DbSshSecretKind.PASSPHRASE));
		Assert.That(_SecretQuestions.Select(m => m.Retry), Is.EqualTo(new[] { false, true }));
	}


	/// <summary>The keys of an SSH agent are used; the test is ignored if no agent with keys can be reached.</summary>
	[Test]
	public async Task Agent()
	{
		_RequireServer();
		DbSshTunnelSettings s = new() { Host = _Host, Port = _Port, User = _User!, Authentication = DbSshAuthentication.AGENT, Target = new("127.0.0.1", _Port) };

		IDbSshTunnel t;
		try
		{
			t = await DbSsh.Connector!.OpenAsync(s);
		}
		catch(DbSshException ex) when (ex.Kind == DbSshErrorKind.AGENT)
		{
			Assert.Ignore(ex.Message);
			return;
		}

		await using(t)
		{
			Assert.That(await _ReadBannerAsync(t), Does.StartWith("SSH-2.0"));
		}
	}


	/// <summary>A provider opens its connections through the tunnel; clones share it.</summary>
	[Test]
	public async Task Provider_Shared()
	{
		_RequireServer();
		DbProviders.Register(new SshTestProviderDescriptor());
		DbSsh.Linger = TimeSpan.Zero;

		SshTestProvider p = new() { Name = "x", Host = "127.0.0.1", Port = _Port, SshEnabled = true, SshHost = _Host, SshPort = _Port, SshUser = _User!, SshPassword = _Password };
		SshTestProvider c = (SshTestProvider) p.Clone();

		await p.OpenAsync();
		await c.OpenAsync();
		Assert.That(DbSsh.OpenTunnels, Is.EqualTo(1));
		Assert.That(p.Connection.ConnectionString, Is.EqualTo(c.Connection.ConnectionString));

		await p.CloseAsync();
		await c.CloseAsync();
		for(int i = 0; (i < 200) && (DbSsh.OpenTunnels > 0); i++) { await Task.Delay(10); }
		Assert.That(DbSsh.OpenTunnels, Is.Zero);
		DbSsh.Linger = TimeSpan.FromSeconds(30);
	}
}
