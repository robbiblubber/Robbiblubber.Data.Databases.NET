namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;

using Robbiblubber.Spellbook;



/// <summary>This class tests the SSH tunnel settings of providers and the sharing of tunnels (<see cref="DbSsh"/>) with a test
///          connector that does not connect anywhere.</summary>
[NonParallelizable]
public class SshTunnelTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Test connector.</summary>
	private SshTestConnector _Connector = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a provider that uses a tunnel.</summary>
	/// <returns>Returns the provider.</returns>
	private static SshTestProvider _CreateProvider()
	{
		return new() { Name = "Tunneled", SshEnabled = true, SshHost = "bastion.example.com", SshUser = "alex", SshPassword = "secret" };
	}


	/// <summary>Gets the setting of a provider type by name.</summary>
	/// <param name="t">Provider type.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the setting.</returns>
	private static DbProviderSetting _GetSetting(Type t, string name)
	{
		return DbProviders.Find(t)!.Settings.First(m => m.Name == name);
	}


	/// <summary>Waits until no tunnel is open, at most two seconds.</summary>
	private static async Task _WaitClosedAsync()
	{
		for(int i = 0; (i < 200) && (DbSsh.OpenTunnels > 0); i++) { await Task.Delay(10); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the providers.</summary>
	[OneTimeSetUp]
	public void OneTimeSetUp()
	{
		DbProviders.Register(new TestProviderDescriptor());
		DbProviders.Register(new SshTestProviderDescriptor());
	}


	/// <summary>Installs a new test connector and closes all tunnels.</summary>
	[SetUp]
	public async Task SetUp()
	{
		await DbSsh.CloseAllAsync();
		_Connector = new();
		DbSsh.Connector = _Connector;
		DbSsh.Linger = TimeSpan.Zero;
		SshTestConnection.OpenError = null;
		lock(SshTestProvider.Connections) { SshTestProvider.Connections.Clear(); }
	}


	/// <summary>Restores the defaults.</summary>
	[TearDown]
	public async Task TearDown()
	{
		await DbSsh.CloseAllAsync();
		DbSsh.Connector = null;
		DbSsh.Linger = TimeSpan.FromSeconds(30);
		SshTestConnection.OpenError = null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Providers without SSH support neither show nor save the SSH settings.</summary>
	[Test]
	public void Settings_NotSupported()
	{
		TestProvider p = new() { Name = "Plain", SshEnabled = true, SshHost = "bastion", SshUser = "alex" };

		Assert.That(p.SupportsSshTunnel, Is.False);
		Assert.That(p.Descriptor.Settings.Select(m => m.Name), Does.Not.Contain(nameof(DbProviderBase.SshEnabled)).And.Not.Contain(nameof(DbProviderBase.SshHost)));
		Assert.That(DbProviders.Find(typeof(SshTestProvider))!.Settings.Select(m => m.Name), Does.Contain(nameof(DbProviderBase.SshEnabled)));
		Assert.That(p.ValidateSettings().Where(m => m.Setting?.StartsWith("Ssh") ?? false), Is.Empty);

		DdnElement e = Ddn.Create();
		p.Save(e);
		Assert.That(e[nameof(DbProviderBase.SshEnabled)].Exists, Is.False);
		Assert.That(e[nameof(DbProviderBase.SshHost)].Exists, Is.False);
	}


	/// <summary>The SSH settings follow their conditions: everything depends on the switch, the password and the key file on the
	///          sign-in.</summary>
	[Test]
	public void Settings_Conditions()
	{
		Type t = typeof(SshTestProvider);
		SshTestProvider p = new() { Name = "x" };

		Assert.That(p.SupportsSshTunnel, Is.True);
		Assert.That(p.IsApplicable(_GetSetting(t, nameof(DbProviderBase.SshEnabled))), Is.True);
		Assert.That(p.IsApplicable(_GetSetting(t, nameof(DbProviderBase.SshHost))), Is.False);

		p.SshEnabled = true;
		Assert.That(p.IsApplicable(_GetSetting(t, nameof(DbProviderBase.SshHost))), Is.True);
		Assert.That(p.IsApplicable(_GetSetting(t, nameof(DbProviderBase.SshPassword))), Is.True);
		Assert.That(p.IsApplicable(_GetSetting(t, nameof(DbProviderBase.SshKeyFile))), Is.False);

		p.SshAuthentication = DbSshAuthentication.KEY_FILE;
		Assert.That(p.IsApplicable(_GetSetting(t, nameof(DbProviderBase.SshPassword))), Is.False);
		Assert.That(p.IsApplicable(_GetSetting(t, nameof(DbProviderBase.SshKeyFile))), Is.True);
		Assert.That(p.IsApplicable(_GetSetting(t, nameof(DbProviderBase.SshKeyPassphrase))), Is.True);

		p.SshAuthentication = DbSshAuthentication.AGENT;
		Assert.That(p.IsApplicable(_GetSetting(t, nameof(DbProviderBase.SshKeyFile))), Is.False);

		DbProviderSetting host = _GetSetting(t, nameof(DbProviderBase.SshHost));
		Assert.That(host.Group, Is.EqualTo("databases:group.ssh"));
		Assert.That(host.IsConnectionSetting, Is.False);
	}


	/// <summary>The SSH settings stay applicable in connection string mode.</summary>
	[Test]
	public void Settings_ConnectionStringMode()
	{
		SshTestProvider p = _CreateProvider();
		p.EnhancedConnectionString = "Host=db.internal;Port=6543";

		Assert.That(p.IsApplicable(_GetSetting(typeof(SshTestProvider), nameof(DbProviderBase.SshHost))), Is.True);
	}


	/// <summary>Required settings, a missing endpoint and missing SSH support are reported.</summary>
	[Test]
	public void Settings_Validate()
	{
		SshTestProvider p = new() { Name = "x", SshEnabled = true };
		IReadOnlyList<DbSettingIssue> issues = p.ValidateSettings();
		Assert.That(issues.Select(m => m.Setting), Does.Contain(nameof(DbProviderBase.SshHost)));
		Assert.That(issues.Select(m => m.Setting), Does.Contain(nameof(DbProviderBase.SshUser)));

		p = _CreateProvider();
		Assert.That(p.ValidateSettings(), Is.Empty);

		p.Host = "a,b";
		Assert.That(p.ValidateSettings().Any(m => (m.Setting == nameof(DbProviderBase.SshEnabled)) && (m.Severity == DbSettingIssueSeverity.ERROR)), Is.True);

		p = _CreateProvider();
		p.SshAuthentication = DbSshAuthentication.KEY_FILE;
		p.SshKeyFile = Path.Combine(Path.GetTempPath(), "does-not-exist-" + Guid.NewGuid().ToString("N"));
		Assert.That(p.ValidateSettings().Single(m => m.Setting == nameof(DbProviderBase.SshKeyFile)).Severity, Is.EqualTo(DbSettingIssueSeverity.WARNING));

		DbSsh.Connector = null;
		Assert.That(_CreateProvider().ValidateSettings().Any(m => m.Setting == nameof(DbProviderBase.SshEnabled)), Is.True);
	}


	/// <summary>The SSH settings are saved and loaded; the password only with saved secrets.</summary>
	[Test]
	public void Settings_SaveLoad()
	{
		SshTestProvider p = _CreateProvider();
		p.SshPort = 2222;
		p.SshTargetHost = "localhost";
		p.SshTargetPort = 15432;

		DdnElement e = Ddn.Create();
		p.Save(e);
		Assert.That(e[nameof(DbProviderBase.SshPassword)].Exists, Is.False);

		SshTestProvider q = new();
		q.Load(e);
		Assert.That(q.SshEnabled, Is.True);
		Assert.That(q.SshHost, Is.EqualTo("bastion.example.com"));
		Assert.That(q.SshPort, Is.EqualTo(2222));
		Assert.That(q.SshUser, Is.EqualTo("alex"));
		Assert.That(q.SshTargetHost, Is.EqualTo("localhost"));
		Assert.That(q.SshTargetPort, Is.EqualTo(15432));
		Assert.That(q.SshPassword, Is.Empty);

		SshTestProvider c = (SshTestProvider) p.Clone();
		Assert.That(c.SshPassword, Is.EqualTo("secret"));
	}


	/// <summary>The connection goes to the local endpoint of the tunnel; the tunnel goes to the endpoint of the connection.</summary>
	[Test]
	public async Task Open_ThroughTunnel()
	{
		SshTestProvider p = _CreateProvider();
		await p.OpenAsync();

		Assert.That(_Connector.Tunnels, Has.Count.EqualTo(1));
		DbSshTunnelSettings s = _Connector.Tunnels[0].Settings;
		Assert.That(s.Host, Is.EqualTo("bastion.example.com"));
		Assert.That(s.Port, Is.EqualTo(22));
		Assert.That(s.User, Is.EqualTo("alex"));
		Assert.That(s.Password, Is.EqualTo("secret"));
		Assert.That(s.Target, Is.EqualTo(new DbEndpoint("db.example.com", 5432)));

		DbConnectionStringBuilder cs = new() { ConnectionString = p.Connection.ConnectionString };
		Assert.That(cs["Host"], Is.EqualTo("127.0.0.1"));
		Assert.That(cs["Port"].ToString(), Is.EqualTo(_Connector.Tunnels[0].LocalEndpoint.Port.ToString()));
		Assert.That(cs["Original"], Is.EqualTo("db.example.com:5432"));

		Assert.That(p.ConnectionString, Does.Contain("db.example.com"));
		await p.CloseAsync();
	}


	/// <summary>The target host and port override the endpoint of the connection, also with a connection string.</summary>
	[Test]
	public async Task Open_TargetOverride()
	{
		SshTestProvider p = _CreateProvider();
		p.EnhancedConnectionString = "Host=db.internal;Port=6543";
		p.SshTargetHost = "localhost";

		await p.OpenAsync();
		Assert.That(_Connector.Tunnels[0].Settings.Target, Is.EqualTo(new DbEndpoint("localhost", 6543)));
		await p.CloseAsync();

		p.SshTargetPort = 7000;
		await p.OpenAsync();
		Assert.That(_Connector.Tunnels.Last().Settings.Target, Is.EqualTo(new DbEndpoint("localhost", 7000)));
		await p.CloseAsync();
	}


	/// <summary>Without the switch, no tunnel is used.</summary>
	[Test]
	public async Task Open_WithoutTunnel()
	{
		SshTestProvider p = _CreateProvider();
		p.SshEnabled = false;

		await p.OpenAsync();
		Assert.That(_Connector.Tunnels, Is.Empty);
		Assert.That(p.Connection.ConnectionString, Does.Contain("db.example.com"));
		await p.CloseAsync();
	}


	/// <summary>Clones and additional connections share one tunnel, which is closed after the last connection.</summary>
	[Test]
	public async Task Tunnel_Shared()
	{
		SshTestProvider p = _CreateProvider();
		SshTestProvider c = (SshTestProvider) p.Clone();

		await p.OpenAsync();
		await c.OpenAsync();
		DbConnection extra = await p.OpenConnectionAsync();

		Assert.That(_Connector.Tunnels, Has.Count.EqualTo(1));
		Assert.That(DbSsh.OpenTunnels, Is.EqualTo(1));

		await p.CloseAsync();
		await c.CloseAsync();
		Assert.That(_Connector.Tunnels[0].IsDisposed, Is.False);

		await extra.DisposeAsync();
		await _WaitClosedAsync();
		Assert.That(_Connector.Tunnels[0].IsDisposed, Is.True);
		Assert.That(DbSsh.OpenTunnels, Is.Zero);
	}


	/// <summary>Different SSH users get different tunnels.</summary>
	[Test]
	public async Task Tunnel_Separate()
	{
		SshTestProvider p = _CreateProvider();
		SshTestProvider q = _CreateProvider();
		q.SshUser = "other";

		await p.OpenAsync();
		await q.OpenAsync();
		Assert.That(_Connector.Tunnels, Has.Count.EqualTo(2));

		await p.CloseAsync();
		await q.CloseAsync();
	}


	/// <summary>An unused tunnel stays open for the linger time and is used again.</summary>
	[Test]
	public async Task Tunnel_Linger()
	{
		DbSsh.Linger = TimeSpan.FromMilliseconds(300);
		SshTestProvider p = _CreateProvider();

		await p.OpenAsync();
		await p.CloseAsync();
		await p.OpenAsync();
		Assert.That(_Connector.Tunnels, Has.Count.EqualTo(1));

		await p.CloseAsync();
		await Task.Delay(100);
		Assert.That(_Connector.Tunnels[0].IsDisposed, Is.False);

		await Task.Delay(600);
		Assert.That(_Connector.Tunnels[0].IsDisposed, Is.True);
	}


	/// <summary>A closed connection that is opened again renews its lease.</summary>
	[Test]
	public async Task Tunnel_Reopen()
	{
		DbSsh.Linger = TimeSpan.FromMilliseconds(200);
		SshTestProvider p = _CreateProvider();

		DbConnection cn = await p.OpenConnectionAsync();
		cn.Close();
		cn.Open();
		await Task.Delay(400);
		Assert.That(_Connector.Tunnels[0].IsDisposed, Is.False);

		cn.Close();
		await Task.Delay(400);
		Assert.That(_Connector.Tunnels[0].IsDisposed, Is.True);
		await cn.DisposeAsync();
	}


	/// <summary>A lost tunnel is replaced on the next use.</summary>
	[Test]
	public async Task Tunnel_Lost()
	{
		SshTestProvider p = _CreateProvider();
		await p.OpenAsync();
		_Connector.Tunnels[0].Lose(new IOException("gone"));
		await p.CloseAsync();

		await p.OpenAsync();
		Assert.That(_Connector.Tunnels, Has.Count.EqualTo(2));
		await p.CloseAsync();
	}


	/// <summary>A failing tunnel leaves the provider closed and is not kept.</summary>
	[Test]
	public async Task Tunnel_OpenError()
	{
		_Connector.OpenError = m => new DbSshException(DbSshErrorKind.AUTHENTICATION, "rejected");
		SshTestProvider p = _CreateProvider();

		DbSshException? ex = await Assert.ThrowsAsync<DbSshException>(() => p.OpenAsync());
		Assert.That(ex!.Kind, Is.EqualTo(DbSshErrorKind.AUTHENTICATION));
		Assert.That(ex.Message, Does.StartWith("SSH: "));
		Assert.That(p.State, Is.EqualTo(DbProviderState.CLOSED));
		Assert.That(DbSsh.OpenTunnels, Is.Zero);
		Assert.That(SshTestProvider.Connections, Is.Empty);

		_Connector.OpenError = null;
		await Assert.DoesNotThrowAsync(() => p.OpenAsync());
		await Assert.DoesNotThrowAsync(() => p.CloseAsync());
	}


	/// <summary>Without a connector, opening fails with <see cref="DbSshErrorKind.NOT_AVAILABLE"/>.</summary>
	[Test]
	public async Task Tunnel_NotAvailable()
	{
		DbSsh.Connector = null;
		SshTestProvider p = _CreateProvider();

		DbSshException? ex = await Assert.ThrowsAsync<DbSshException>(() => p.TestAsync());
		Assert.That(ex!.Kind, Is.EqualTo(DbSshErrorKind.NOT_AVAILABLE));
	}


	/// <summary>A connection without single endpoint cannot be opened through a tunnel.</summary>
	[Test]
	public async Task Tunnel_NoEndpoint()
	{
		SshTestProvider p = _CreateProvider();
		p.Host = "a,b";

		DbSshException? ex = await Assert.ThrowsAsync<DbSshException>(() => p.OpenAsync());
		Assert.That(ex!.Kind, Is.EqualTo(DbSshErrorKind.NO_ENDPOINT));
		Assert.That(p.State, Is.EqualTo(DbProviderState.CLOSED));
	}


	/// <summary>When the driver fails while the tunnel reports a new error, the error of the tunnel is reported.</summary>
	[Test]
	public async Task Tunnel_ForwardingError()
	{
		SshTestConnection.OpenError = m =>
		{
			_Connector.Tunnels[0].Fail(new InvalidOperationException("administratively prohibited"));
			return new IOException("connection reset");
		};
		SshTestProvider p = _CreateProvider();

		DbSshException? ex = await Assert.ThrowsAsync<DbSshException>(() => p.OpenAsync());
		Assert.That(ex!.Kind, Is.EqualTo(DbSshErrorKind.FORWARDING));
		Assert.That(ex.Message, Does.Contain("administratively prohibited"));
		Assert.That(ex.InnerException, Is.TypeOf<IOException>());

		SshTestConnection.OpenError = m => new IOException("refused");
		await Assert.ThrowsAsync<IOException>(() => p.OpenAsync());
	}


	/// <summary>Discovery registers a connector with the attribute.</summary>
	[Test]
	public void Discover()
	{
		DbSsh.Connector = null;
		Assert.That(DbSsh.Discover([typeof(string), typeof(SshTestConnector)]), Is.False);

		Assert.That(DbSsh.Discover(typeof(Ssh.SshConnector).Assembly), Is.True);
		Assert.That(DbSsh.Connector, Is.TypeOf<Ssh.SshConnector>());
		Assert.That(DbSsh.IsAvailable, Is.True);
	}


	/// <summary>The tunnel key ignores secrets and the key file of other sign-ins.</summary>
	[Test]
	public void Settings_Key()
	{
		DbSshTunnelSettings a = new() { Host = "Bastion", User = "alex", Password = "1", KeyFile = "x", Target = new("db", 5432) };
		DbSshTunnelSettings b = new() { Host = "bastion", User = "alex", Password = "2", Target = new("DB", 5432) };
		DbSshTunnelSettings c = new() { Host = "bastion", User = "alex", Target = new("db", 5433) };

		Assert.That(a.Key, Is.EqualTo(b.Key));
		Assert.That(a.Key, Is.Not.EqualTo(c.Key));
		Assert.That(c.ToString(), Is.EqualTo("alex@bastion → db:5433"));
	}
}
