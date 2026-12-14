namespace Robbiblubber.Data.Databases.Shell;

using Robbiblubber.Localization;



/// <remarks>SSH tunnels: the session answers the questions of SSH tunnels on the console (<see cref="AskSshHostKeyAsync"/>,
///          <see cref="AskSshSecretAsync"/>, <see cref="AskSshPromptsAsync"/>). The shell sets them as handlers of
///          <see cref="DbSsh"/>. Questions are asked one after the other; without interactive input they are not asked.</remarks>
public sealed partial class ShellSession
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock that lets SSH questions be asked one after the other.</summary>
	private readonly SemaphoreSlim _SshLock = new(1, 1);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the display name of an SSH server.</summary>
	/// <param name="host">Host.</param>
	/// <param name="port">Port.</param>
	/// <returns>Returns the host, followed by the port if it is not the default port.</returns>
	private static string _SshServer(string host, int port)
	{
		return (host + ((port == DbSsh.DEFAULT_PORT) ? string.Empty : (":" + port.ToString())));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Asks if an unknown or changed host key of an SSH server is trusted (see <see cref="DbSsh.HostKeyHandler"/>).</summary>
	/// <param name="request">Question.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the decision; <see cref="DbSshHostKeyDecision.REJECT"/> if the input is not interactive or has ended.</returns>
	public async Task<DbSshHostKeyDecision> AskSshHostKeyAsync(DbSshHostKeyRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		if(!Input.IsInteractive) { return DbSshHostKeyDecision.REJECT; }

		await _SshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			string server = _SshServer(request.Key.Host, request.Key.Port);
			if(request.Status == DbSshHostKeyStatus.CHANGED)
			{
				Error.WriteLine("dbshell:ssh.hostkey.changed".LookUp("WARNING: The host key of $server has changed. Someone could be intercepting the connection.", ("server", server)));
				if(request.KnownKey is not null) { Error.WriteLine("  " + "dbshell:ssh.hostkey.known".LookUp("Known key:") + " " + request.KnownKey.Fingerprint); }
				Error.WriteLine("  " + "dbshell:ssh.hostkey.new".LookUp("New key:") + "   " + request.Key.Algorithm + " " + request.Key.Fingerprint);
			}
			else
			{
				Error.WriteLine("dbshell:ssh.hostkey.unknown".LookUp("The host key of $server is unknown.", ("server", server)));
				Error.WriteLine("  " + request.Key.Algorithm + " " + request.Key.Fingerprint);
			}

			string question = ((request.Status == DbSshHostKeyStatus.CHANGED) ? "dbshell:ssh.hostkey.replace".LookUp("Replace the known key? [y = always, o = once, n = no]")
																			   : "dbshell:ssh.hostkey.trust".LookUp("Trust the key? [y = always, o = once, n = no]"));
			string yes = "dbshell:answer.yes".LookUp("y");
			string once = "dbshell:answer.once".LookUp("o");
			string no = "dbshell:answer.no".LookUp("n");

			while(true)
			{
				cancellationToken.ThrowIfCancellationRequested();

				string? answer = Input.ReadLine(question + " ")?.Trim();
				if(answer is null) { return DbSshHostKeyDecision.REJECT; }
				if(_IsAnswer(answer, "n", no)) { return DbSshHostKeyDecision.REJECT; }
				if(_IsAnswer(answer, "o", once)) { return DbSshHostKeyDecision.ACCEPT_ONCE; }
				if(_IsAnswer(answer, "y", yes)) { return DbSshHostKeyDecision.ACCEPT_ALWAYS; }
			}
		}
		finally { _SshLock.Release(); }
	}


	/// <summary>Asks for the password on an SSH server or the passphrase of a key file (see <see cref="DbSsh.SecretHandler"/>).</summary>
	/// <param name="request">Question.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the input, NULL if the input is not interactive or has ended.</returns>
	public async Task<string?> AskSshSecretAsync(DbSshSecretRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		if(!Input.IsInteractive) { return null; }

		await _SshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			DbSshTunnelSettings s = request.Settings;
			if(request.Kind == DbSshSecretKind.PASSPHRASE)
			{
				if(request.Retry) { Error.WriteLine("dbshell:ssh.passphrase.wrong".LookUp("The passphrase is wrong.")); }
				return Input.ReadSecret("dbshell:ssh.passphrase".LookUp("Passphrase for $file:", ("file", Path.GetFileName(s.KeyFile))) + " ");
			}

			if(request.Retry) { Error.WriteLine("dbshell:ssh.password.wrong".LookUp("The SSH sign-in has failed.")); }
			return Input.ReadSecret("dbshell:ssh.password".LookUp("SSH password for $user@$server:", ("user", s.User), ("server", _SshServer(s.Host, s.Port))) + " ");
		}
		finally { _SshLock.Release(); }
	}


	/// <summary>Asks the questions of an SSH server, for example for a one-time code (see <see cref="DbSsh.PromptHandler"/>).</summary>
	/// <param name="request">Questions.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns one answer per question, NULL if the input is not interactive or has ended.</returns>
	/// <remarks>Answers that are not echoed by the server, such as codes and passwords, are read without echo.</remarks>
	public async Task<IReadOnlyList<string>?> AskSshPromptsAsync(DbSshPromptRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		if(!Input.IsInteractive) { return null; }

		await _SshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			if(request.Name.Trim().Length > 0) { Error.WriteLine(request.Name.Trim()); }
			if(request.Instruction.Trim().Length > 0) { Error.WriteLine(request.Instruction.Trim()); }

			List<string> rval = [];
			foreach((string Text, bool Echo) i in request.Prompts)
			{
				string prompt = i.Text.TrimEnd();
				if(!prompt.EndsWith(':')) { prompt += ":"; }

				string? answer = (i.Echo ? Input.ReadLine(prompt + " ") : Input.ReadSecret(prompt + " "));
				if(answer is null) { return null; }
				rval.Add(answer);
			}
			return rval;
		}
		finally { _SshLock.Release(); }
	}
}
