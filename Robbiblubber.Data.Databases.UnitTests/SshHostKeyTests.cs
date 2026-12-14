namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Ssh;



/// <summary>This class tests host keys: fingerprints, the ddn store and the <c>known_hosts</c> file of OpenSSH.</summary>
[NonParallelizable]
public class SshHostKeyTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>A public ed25519 key in Base64.</summary>
	private const string _KEY = "AAAAC3NzaC1lZDI1NTE5AAAAIN3Ab5HmzLYKH1U3t4lyeWfYpnNfNg/8ZGpJNjp2GjqQ";

	/// <summary>Fingerprint of <see cref="_KEY"/> as <c>ssh-keygen -l</c> shows it.</summary>
	private const string _FINGERPRINT = "SHA256:AoKRfJvhO1okaSF1oi4B16+Vq0c9oOgdMDlUkNrYW7k";

	/// <summary>Another public ed25519 key in Base64.</summary>
	private const string _OTHER = "AAAAC3NzaC1lZDI1NTE5AAAAIKqjAyifd4HRmwR1NQ6RYFaeodLS2CnnkQkeaWe64hHt";

	/// <summary>Hashed entry for <c>[hashed.example.com]:2222</c>.</summary>
	private const string _HASHED = "|1|AAECAwQFBgcICQoLDA0ODxAREhM=|XJLEd5NQ0siyJdQHu57Ej6vSlNI=";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the temporary directory.</summary>
	[SetUp]
	public void SetUp()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon-ssh-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);
	}


	/// <summary>Removes the temporary directory.</summary>
	[TearDown]
	public void TearDown()
	{
		try { Directory.Delete(_Dir, true); } catch(IOException) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The fingerprint is the one OpenSSH shows.</summary>
	[Test]
	public void Fingerprint()
	{
		DbSshHostKey k = new("Server.Example.com", 22, "ssh-ed25519", Convert.FromBase64String(_KEY));

		Assert.That(k.Fingerprint, Is.EqualTo(_FINGERPRINT));
		Assert.That(k.Host, Is.EqualTo("server.example.com"));
		Assert.That(k.Matches(new("x", 1, "ssh-ed25519", Convert.FromBase64String(_KEY))), Is.True);
		Assert.That(k.Matches(new("x", 1, "ssh-ed25519", Convert.FromBase64String(_OTHER))), Is.False);
	}


	/// <summary>The ddn store saves, replaces per algorithm, finds per host and port, and removes keys.</summary>
	[Test]
	public void DdnStore()
	{
		DdnSshHostKeyStore s = new(Path.Combine(_Dir, "keys"));
		Assert.That(s.Find("a", 22), Is.Empty);

		s.Save(new("a", 22, "ssh-ed25519", Convert.FromBase64String(_KEY)));
		s.Save(new("a", 2222, "ssh-ed25519", Convert.FromBase64String(_KEY)));
		s.Save(new("a", 22, "ecdsa-sha2-nistp256", [1, 2, 3]));
		s.Save(new("A", 22, "ssh-ed25519", Convert.FromBase64String(_OTHER)));

		DdnSshHostKeyStore t = new(s.FileName);
		IReadOnlyList<DbSshHostKey> keys = t.Find("A", 22);
		Assert.That(keys, Has.Count.EqualTo(2));
		Assert.That(keys.Single(m => m.Algorithm == "ssh-ed25519").Key, Is.EqualTo(Convert.FromBase64String(_OTHER)));
		Assert.That(t.Find("a", 2222), Has.Count.EqualTo(1));

		Assert.That(t.Remove("a", 22), Is.True);
		Assert.That(t.Remove("a", 22), Is.False);
		Assert.That(s.Find("a", 22), Is.Empty);
		Assert.That(s.Find("a", 2222), Has.Count.EqualTo(1));
	}


	/// <summary>The <c>known_hosts</c> reader understands lists, ports, wildcards, negation and hashed names.</summary>
	[Test]
	public void KnownHosts()
	{
		string file = Path.Combine(_Dir, "known_hosts");
		File.WriteAllLines(file,
		[
			"# comment",
			"plain.example.com,10.0.0.1 ssh-ed25519 " + _KEY + " comment",
			"[ported.example.com]:2222 ssh-ed25519 " + _KEY,
			"*.wild.example.com,!secret.wild.example.com ssh-ed25519 " + _KEY,
			_HASHED + " ssh-ed25519 " + _OTHER,
			"@revoked plain.example.com ssh-ed25519 " + _OTHER,
			"broken.example.com ssh-ed25519 not-base64!"
		]);

		Assert.That(_KnownHosts._Find(file, "PLAIN.example.com", 22), Has.Count.EqualTo(1));
		Assert.That(_KnownHosts._Find(file, "10.0.0.1", 22), Has.Count.EqualTo(1));
		Assert.That(_KnownHosts._Find(file, "plain.example.com", 2222), Is.Empty);
		Assert.That(_KnownHosts._Find(file, "ported.example.com", 2222), Has.Count.EqualTo(1));
		Assert.That(_KnownHosts._Find(file, "ported.example.com", 22), Is.Empty);
		Assert.That(_KnownHosts._Find(file, "db.wild.example.com", 22), Has.Count.EqualTo(1));
		Assert.That(_KnownHosts._Find(file, "secret.wild.example.com", 22), Is.Empty);
		Assert.That(_KnownHosts._Find(file, "broken.example.com", 22), Is.Empty);

		IReadOnlyList<DbSshHostKey> hashed = _KnownHosts._Find(file, "hashed.example.com", 2222);
		Assert.That(hashed, Has.Count.EqualTo(1));
		Assert.That(hashed[0].Algorithm, Is.EqualTo("ssh-ed25519"));
		Assert.That(hashed[0].Key, Is.EqualTo(Convert.FromBase64String(_OTHER)));

		Assert.That(_KnownHosts._Find(Path.Combine(_Dir, "missing"), "plain.example.com", 22), Is.Empty);
	}
}
