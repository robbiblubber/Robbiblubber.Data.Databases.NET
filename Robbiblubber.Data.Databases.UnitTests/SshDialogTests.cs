namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class tests the SSH dialogs (<see cref="SshHostKeyDialog"/>, <see cref="SshSecretDialog"/>,
///          <see cref="SshPromptDialog"/>) and <see cref="SshDialogs"/>.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class SshDialogTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a host key.</summary>
	/// <param name="seed">Value of the key bytes.</param>
	/// <returns>Returns the key.</returns>
	private static DbSshHostKey _Key(byte seed = 1)
	{
		return new("bastion", 2222, "ssh-ed25519", Enumerable.Repeat(seed, 32).ToArray());
	}


	/// <summary>Creates tunnel settings.</summary>
	/// <returns>Returns the settings.</returns>
	private static DbSshTunnelSettings _Settings()
	{
		return new() { Host = "bastion", User = "alex", KeyFile = @"C:\keys\id_ed25519", Target = new("db", 5432) };
	}


	/// <summary>Shows a dialog outside the screen.</summary>
	/// <param name="form">Dialog.</param>
	private static void _Show(Form form)
	{
		form.StartPosition = FormStartPosition.Manual;
		form.Location = new(-20000, -20000);
		form.Show();
		Application.DoEvents();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the decisions of the host key dialog.</summary>
	[Test]
	public void HostKey_Unknown()
	{
		DbSshHostKeyRequest request = new() { Key = _Key(), Status = DbSshHostKeyStatus.UNKNOWN };

		using(SshHostKeyDialog d = new(request))
		{
			_Show(d);
			Assert.That(d.Decision, Is.EqualTo(DbSshHostKeyDecision.REJECT));
			Assert.That(d._KnownBox.Visible, Is.False);
			Assert.That(d.AcceptButton, Is.SameAs(d._AlwaysButton));
			d._OnceButton.PerformClick();
			Assert.That(d.Decision, Is.EqualTo(DbSshHostKeyDecision.ACCEPT_ONCE));
		}

		using(SshHostKeyDialog d = new(request))
		{
			_Show(d);
			d._AlwaysButton.PerformClick();
			Assert.That(d.Decision, Is.EqualTo(DbSshHostKeyDecision.ACCEPT_ALWAYS));
		}
	}


	/// <summary>Tests that the host key dialog warns of a changed key.</summary>
	[Test]
	public void HostKey_Changed()
	{
		DbSshHostKeyRequest request = new() { Key = _Key(2), Status = DbSshHostKeyStatus.CHANGED, KnownKey = _Key(1) };

		using SshHostKeyDialog d = new(request);
		_Show(d);
		Assert.That(d._KnownBox.Visible, Is.True);
		Assert.That(d._KnownBox.Text, Does.Contain(request.KnownKey!.Fingerprint));
		Assert.That(d.AcceptButton, Is.Not.SameAs(d._AlwaysButton));
		Assert.That(d._AlwaysButton.Text, Does.Contain("Replace"));
	}


	/// <summary>Tests the secret dialog.</summary>
	[Test]
	public void Secret()
	{
		using(SshSecretDialog d = new(new() { Settings = _Settings(), Kind = DbSshSecretKind.PASSWORD }))
		{
			Assert.That(d._ErrorText, Is.Empty);
			Assert.That(d._SecretBox.UseSystemPasswordChar, Is.True);
		}

		using(SshSecretDialog d = new(new() { Settings = _Settings(), Kind = DbSshSecretKind.PASSPHRASE, Retry = true }))
		{
			Assert.That(d._ErrorText, Is.EqualTo("The passphrase is wrong."));
		}
	}


	/// <summary>Tests the prompt dialog.</summary>
	[Test]
	public void Prompts()
	{
		DbSshPromptRequest request = new() { Settings = _Settings(), Prompts = [("Code:", false), ("Device:", true)] };

		using SshPromptDialog d = new(request);
		Assert.That(d._InputBoxes.Count, Is.EqualTo(2));
		Assert.That(d._InputBoxes[0].UseSystemPasswordChar, Is.True);
		Assert.That(d._InputBoxes[1].UseSystemPasswordChar, Is.False);

		d._InputBoxes[0].Text = "123456";
		d._InputBoxes[1].Text = "phone";
		Assert.That(d.Answers, Is.EqualTo(new[] { "123456", "phone" }));
	}


	/// <summary>Tests that nothing is asked without an owner window, and that installing sets the handlers.</summary>
	[Test]
	public async Task NoOwner()
	{
		try
		{
			SshDialogs.Install(() => null);
			Assert.That(SshDialogs.IsInstalled, Is.True);
			Assert.That(DbSsh.HostKeyHandler, Is.Not.Null);
			Assert.That(DbSsh.SecretHandler, Is.Not.Null);
			Assert.That(DbSsh.PromptHandler, Is.Not.Null);

			Assert.That(await SshDialogs.AskHostKeyAsync(new() { Key = _Key(), Status = DbSshHostKeyStatus.UNKNOWN }, CancellationToken.None),
						Is.EqualTo(DbSshHostKeyDecision.REJECT));
			Assert.That(await SshDialogs.AskSecretAsync(new() { Settings = _Settings(), Kind = DbSshSecretKind.PASSWORD }, CancellationToken.None), Is.Null);
		}
		finally { SshDialogs.Uninstall(); }

		Assert.That(SshDialogs.IsInstalled, Is.False);
		Assert.That(DbSsh.HostKeyHandler, Is.Null);
	}
}
