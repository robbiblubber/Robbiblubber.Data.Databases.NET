namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Shell;



/// <summary>This class tests the SSH questions of the shell (<see cref="ShellSession.AskSshHostKeyAsync"/>,
///          <see cref="ShellSession.AskSshSecretAsync"/>, <see cref="ShellSession.AskSshPromptsAsync"/>).</summary>
[NonParallelizable]
public class SshShellTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Standard output.</summary>
	private StringWriter _Output = null!;

	/// <summary>Error output.</summary>
	private StringWriter _Error = null!;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a host key.</summary>
	/// <param name="port">Port.</param>
	/// <param name="seed">Value of the key bytes.</param>
	/// <returns>Returns the key.</returns>
	private static DbSshHostKey _Key(int port = 22, byte seed = 1)
	{
		return new("bastion", port, "ssh-ed25519", Enumerable.Repeat(seed, 32).ToArray());
	}


	/// <summary>Creates tunnel settings.</summary>
	/// <param name="port">Port of the SSH server.</param>
	/// <returns>Returns the settings.</returns>
	private static DbSshTunnelSettings _Settings(int port = 22)
	{
		return new() { Host = "bastion", Port = port, User = "alex", KeyFile = Path.Combine("keys", "id_ed25519"), Target = new("db", 5432) };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a session.</summary>
	/// <param name="input">Input.</param>
	/// <returns>Returns the session.</returns>
	private ShellSession _Session(TestShellInput input)
	{
		return new(input, _Output, _Error, null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the outputs.</summary>
	[SetUp]
	public void Setup()
	{
		_Output = new();
		_Error = new();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the answers to an unknown host key.</summary>
	[Test]
	public async Task HostKey_Unknown()
	{
		DbSshHostKeyRequest request = new() { Key = _Key(), Status = DbSshHostKeyStatus.UNKNOWN };

		TestShellInput input = new(true, "maybe", "o");
		Assert.That(await _Session(input).AskSshHostKeyAsync(request, CancellationToken.None), Is.EqualTo(DbSshHostKeyDecision.ACCEPT_ONCE));
		Assert.That(input.Prompts.Count, Is.EqualTo(2));
		Assert.That(input.Prompts[0], Is.EqualTo("Trust the key? [y = always, o = once, n = no] "));
		Assert.That(_Error.ToString(), Does.Contain("The host key of bastion is unknown.").And.Contain(request.Key.Fingerprint));

		Assert.That(await _Session(new(true, "y")).AskSshHostKeyAsync(request, CancellationToken.None), Is.EqualTo(DbSshHostKeyDecision.ACCEPT_ALWAYS));
		Assert.That(await _Session(new(true, "n")).AskSshHostKeyAsync(request, CancellationToken.None), Is.EqualTo(DbSshHostKeyDecision.REJECT));
		Assert.That(await _Session(new(true)).AskSshHostKeyAsync(request, CancellationToken.None), Is.EqualTo(DbSshHostKeyDecision.REJECT));
	}


	/// <summary>Tests the warning for a changed host key.</summary>
	[Test]
	public async Task HostKey_Changed()
	{
		DbSshHostKeyRequest request = new() { Key = _Key(2222, 2), Status = DbSshHostKeyStatus.CHANGED, KnownKey = _Key(2222, 1) };

		TestShellInput input = new(true, "n");
		Assert.That(await _Session(input).AskSshHostKeyAsync(request, CancellationToken.None), Is.EqualTo(DbSshHostKeyDecision.REJECT));
		Assert.That(input.Prompts[0], Does.StartWith("Replace the known key?"));
		Assert.That(_Error.ToString(), Does.Contain("WARNING: The host key of bastion:2222 has changed.")
										   .And.Contain(request.Key.Fingerprint).And.Contain(request.KnownKey!.Fingerprint));
	}


	/// <summary>Tests that nothing is asked without interactive input.</summary>
	[Test]
	public async Task NotInteractive()
	{
		TestShellInput input = new(false, "y", "secret");

		Assert.That(await _Session(input).AskSshHostKeyAsync(new() { Key = _Key(), Status = DbSshHostKeyStatus.UNKNOWN }, CancellationToken.None),
					Is.EqualTo(DbSshHostKeyDecision.REJECT));
		Assert.That(await _Session(input).AskSshSecretAsync(new() { Settings = _Settings(), Kind = DbSshSecretKind.PASSWORD }, CancellationToken.None), Is.Null);
		Assert.That(input.Prompts, Is.Empty);
	}


	/// <summary>Tests the question for the password and the passphrase.</summary>
	[Test]
	public async Task Secret()
	{
		TestShellInput input = new(true, "pw1", "pw2", "phrase");
		ShellSession session = _Session(input);

		Assert.That(await session.AskSshSecretAsync(new() { Settings = _Settings(), Kind = DbSshSecretKind.PASSWORD }, CancellationToken.None), Is.EqualTo("pw1"));
		Assert.That(input.Prompts[0], Is.EqualTo("SSH password for alex@bastion: "));
		Assert.That(_Error.ToString(), Is.Empty);

		Assert.That(await session.AskSshSecretAsync(new() { Settings = _Settings(2222), Kind = DbSshSecretKind.PASSWORD, Retry = true }, CancellationToken.None),
					Is.EqualTo("pw2"));
		Assert.That(input.Prompts[1], Is.EqualTo("SSH password for alex@bastion:2222: "));
		Assert.That(_Error.ToString(), Does.Contain("The SSH sign-in has failed."));

		Assert.That(await session.AskSshSecretAsync(new() { Settings = _Settings(), Kind = DbSshSecretKind.PASSPHRASE }, CancellationToken.None), Is.EqualTo("phrase"));
		Assert.That(input.Prompts[2], Is.EqualTo("Passphrase for id_ed25519: "));

		Assert.That(await session.AskSshSecretAsync(new() { Settings = _Settings(), Kind = DbSshSecretKind.PASSWORD }, CancellationToken.None), Is.Null);
	}


	/// <summary>Tests the questions of the server.</summary>
	[Test]
	public async Task Prompts()
	{
		DbSshPromptRequest request = new()
		{
			Settings = _Settings(),
			Name = "Two-factor",
			Instruction = "Enter the code from your app.",
			Prompts = [("Verification code", false), ("Device:", true)]
		};

		TestShellInput input = new(true, "123456", "phone");
		IReadOnlyList<string>? answers = await _Session(input).AskSshPromptsAsync(request, CancellationToken.None);
		Assert.That(answers, Is.EqualTo(new[] { "123456", "phone" }));
		Assert.That(input.Prompts, Is.EqualTo(new[] { "Verification code: ", "Device: " }));
		Assert.That(_Error.ToString(), Does.Contain("Two-factor").And.Contain("Enter the code from your app."));

		Assert.That(await _Session(new(true, "123456")).AskSshPromptsAsync(request, CancellationToken.None), Is.Null);
	}
}
