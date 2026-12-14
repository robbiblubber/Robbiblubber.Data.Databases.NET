namespace Robbiblubber.Data.Databases.Ssh;

using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

using Renci.SshNet;
using Renci.SshNet.Common;
using SshNet.Agent;

using Robbiblubber.Localization;



/// <summary>This class opens SSH tunnels with SSH.NET.</summary>
/// <remarks><para>Supported sign-ins are password (also as keyboard-interactive prompt), private key files in OpenSSH, PEM,
///          PKCS#8 and PuTTY format, and the keys of an SSH agent (OpenSSH agent, on Windows also Pageant). A keyboard-interactive
///          sign-in is offered in addition, for example for one-time codes.</para>
///          <para>Host keys are trusted if they are in <see cref="DbSsh.HostKeyStore"/> or, with <see cref="DbSsh.UseKnownHostsFile"/>,
///          in the <c>known_hosts</c> file of OpenSSH; otherwise <see cref="DbSsh.HostKeyHandler"/> is asked. The question is asked
///          after the first connection attempt has been refused, so the user can take any time to answer.</para>
///          <para>Secrets that have been asked for are kept until the application ends, so further tunnels with the same settings
///          do not ask again. A wrong secret is asked again up to three times.</para></remarks>
[DbSshConnector]
public sealed class SshConnector: IDbSshConnector
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of sign-in attempts.</summary>
	private const int _MAX_ATTEMPTS = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Secrets asked for in this session, by tunnel key and kind.</summary>
	private static readonly ConcurrentDictionary<string, string> _Secrets = new(StringComparer.Ordinal);

	/// <summary>Host keys accepted once in this session.</summary>
	private static readonly ConcurrentDictionary<string, DbSshHostKey> _Accepted = new(StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Forgets the secrets and host keys of this session.</summary>
	internal static void _Reset()
	{
		_Secrets.Clear();
		_Accepted.Clear();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of a secret in the session cache.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="kind">Kind of secret.</param>
	/// <returns>Returns the key.</returns>
	private static string _GetSecretKey(DbSshTunnelSettings settings, DbSshSecretKind kind)
	{
		return (settings.Key + "\u001F" + ((int) kind).ToString());
	}


	/// <summary>Gets the server name for messages.</summary>
	/// <param name="settings">Settings.</param>
	/// <returns>Returns the name.</returns>
	private static string _GetServer(DbSshTunnelSettings settings)
	{
		return (settings.Host + ((settings.Port == DbSsh.DEFAULT_PORT) ? string.Empty : (":" + settings.Port.ToString())));
	}


	/// <summary>Gets a secret: the configured one, the one of the session, or the user's answer.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="kind">Kind of secret.</param>
	/// <param name="configured">Configured secret, empty for none.</param>
	/// <param name="retry">Determines if the previous secret was wrong.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the secret.</returns>
	/// <exception cref="DbSshException">Thrown when no secret is known and no handler can ask for one.</exception>
	/// <exception cref="OperationCanceledException">Thrown when the user has cancelled.</exception>
	private static async Task<string> _GetSecretAsync(DbSshTunnelSettings settings, DbSshSecretKind kind, string configured, bool retry, CancellationToken cancellationToken)
	{
		string key = _GetSecretKey(settings, kind);

		if(!retry)
		{
			if(configured.Length > 0) { return configured; }
			if(_Secrets.TryGetValue(key, out string? known)) { return known; }
		}

		if(DbSsh.SecretHandler is not Func<DbSshSecretRequest, CancellationToken, Task<string?>> handler)
		{
			if(kind == DbSshSecretKind.PASSPHRASE)
			{
				throw new DbSshException(DbSshErrorKind.KEY_FILE, "databases:ssh.error.nopassphrase".LookUp("The key file needs a passphrase."));
			}
			throw new DbSshException(DbSshErrorKind.AUTHENTICATION, "databases:ssh.error.nopassword".LookUp("No password has been given for $user@$server.",
									 ("user", settings.User), ("server", _GetServer(settings))));
		}

		string? rval = await handler(new() { Settings = settings, Kind = kind, Retry = retry }, cancellationToken).ConfigureAwait(false);
		if(rval is null) { throw new OperationCanceledException(); }

		_Secrets[key] = rval;
		return rval;
	}


	/// <summary>Gets the key type from a public key in SSH wire format.</summary>
	/// <param name="key">Key.</param>
	/// <param name="fallback">Name to use if the key cannot be read.</param>
	/// <returns>Returns the key type, for example <c>ssh-rsa</c>, also for RSA keys used with <c>rsa-sha2-512</c>.</returns>
	private static string _GetKeyType(byte[] key, string fallback)
	{
		if(key.Length < 4) { return fallback; }

		int length = (int) BinaryPrimitives.ReadUInt32BigEndian(key);
		if((length <= 0) || (length > (key.Length - 4)) || (length > 64)) { return fallback; }

		return Encoding.ASCII.GetString(key, 4, length);
	}


	/// <summary>Loads a private key file, asking for the passphrase if necessary.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the key.</returns>
	private static async Task<PrivateKeyFile> _LoadKeyAsync(DbSshTunnelSettings settings, CancellationToken cancellationToken)
	{
		string file = settings.KeyFile;
		if(!File.Exists(file))
		{
			throw new DbSshException(DbSshErrorKind.KEY_FILE, "databases:ssh.error.keyfile.missing".LookUp("The key file $file does not exist.", ("file", file)));
		}

		string? passphrase = null;
		bool retry = false;
		for(int attempt = 0; ; attempt++)
		{
			try
			{
				return ((passphrase is null) ? new PrivateKeyFile(file) : new PrivateKeyFile(file, passphrase));
			}
			catch(SshPassPhraseNullOrEmptyException) {}
			catch(Exception ex) when ((passphrase is not null) && (ex is SshException or InvalidOperationException or System.Security.Cryptography.CryptographicException or ArgumentException))
			{
				_Secrets.TryRemove(_GetSecretKey(settings, DbSshSecretKind.PASSPHRASE), out _);
				if(attempt >= _MAX_ATTEMPTS)
				{
					throw new DbSshException(DbSshErrorKind.KEY_FILE, "databases:ssh.error.passphrase".LookUp("The passphrase of the key file is wrong."), ex);
				}
				retry = true;
			}
			catch(Exception ex) when (ex is not OperationCanceledException)
			{
				throw new DbSshException(DbSshErrorKind.KEY_FILE, "databases:ssh.error.keyfile.read".LookUp("The key file $file cannot be read: $message",
										 ("file", file), ("message", ex.Message)), ex);
			}

			passphrase = await _GetSecretAsync(settings, DbSshSecretKind.PASSPHRASE, ((passphrase is null) ? settings.KeyPassphrase : string.Empty), retry, cancellationToken).ConfigureAwait(false);
			if(passphrase.Length == 0) { retry = true; }
		}
	}


	/// <summary>Gets the keys of the SSH agent: the OpenSSH agent, on Windows also Pageant.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the keys.</returns>
	/// <exception cref="DbSshException">Thrown when no agent can be reached or it has no keys.</exception>
	private static async Task<IPrivateKeySource[]> _GetAgentKeysAsync(CancellationToken cancellationToken)
	{
		List<IPrivateKeySource> rval = new();
		Exception? error = null;

		try
		{
			rval.AddRange(await new SshAgent().RequestIdentitiesAsync(cancellationToken).ConfigureAwait(false));
		}
		catch(Exception ex) when (ex is not OperationCanceledException) { error = ex; }

		if((rval.Count == 0) && OperatingSystem.IsWindows())
		{
			try
			{
				rval.AddRange(await new Pageant().RequestIdentitiesAsync(cancellationToken).ConfigureAwait(false));
			}
			catch(Exception ex) when (ex is not OperationCanceledException) { error ??= ex; }
		}

		if(rval.Count == 0)
		{
			if((error is null) || (error is SshAgentFailureException))
			{
				throw new DbSshException(DbSshErrorKind.AGENT, "databases:ssh.error.agent.empty".LookUp("The SSH agent has no keys."), error);
			}
			throw new DbSshException(DbSshErrorKind.AGENT, "databases:ssh.error.agent.unreachable".LookUp("No SSH agent can be reached: $message",
									 ("message", error.Message)), error);
		}
		return rval.ToArray();
	}


	/// <summary>Creates the keyboard-interactive sign-in.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="password">Password for password prompts, NULL for none.</param>
	/// <param name="state">State of the attempt; records if the user has cancelled.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the authentication method.</returns>
	private static KeyboardInteractiveAuthenticationMethod _CreateKeyboardInteractive(DbSshTunnelSettings settings, string? password, _Attempt state,
																					CancellationToken cancellationToken)
	{
		KeyboardInteractiveAuthenticationMethod rval = new(settings.User);
		rval.AuthenticationPrompt += (s, e) =>
		{
			if(e.Prompts.Count == 0) { return; }

			AuthenticationPrompt first = e.Prompts.First();
			if((password is not null) && (e.Prompts.Count == 1) && (!first.IsEchoed) && first.Request.Contains("password", StringComparison.OrdinalIgnoreCase))
			{
				first.Response = password;
				return;
			}

			if(DbSsh.PromptHandler is not Func<DbSshPromptRequest, CancellationToken, Task<IReadOnlyList<string>?>> handler) { return; }

			IReadOnlyList<string>? answers;
			try
			{
				answers = handler(new()
				{
					Settings = settings,
					Name = (e.Username ?? string.Empty),
					Instruction = (e.Instruction ?? string.Empty),
					Prompts = e.Prompts.Select(m => (m.Request, m.IsEchoed)).ToList()
				}, cancellationToken).GetAwaiter().GetResult();
			}
			catch(OperationCanceledException) { answers = null; }

			if(answers is null)
			{
				state.Cancelled = true;
				return;
			}

			int n = 0;
			foreach(AuthenticationPrompt i in e.Prompts)
			{
				i.Response = ((n < answers.Count) ? answers[n] : string.Empty);
				n++;
			}
		};
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the keys known for a server.</summary>
	/// <param name="host">Host.</param>
	/// <param name="port">Port.</param>
	/// <returns>Returns the keys.</returns>
	private IReadOnlyList<DbSshHostKey> _GetKnownKeys(string host, int port)
	{
		List<DbSshHostKey> rval = new(DbSsh.HostKeyStore.Find(host, port));
		if(DbSsh.UseKnownHostsFile && (!string.IsNullOrWhiteSpace(KnownHostsFile))) { rval.AddRange(_KnownHosts._Find(KnownHostsFile, host, port)); }

		return rval;
	}


	/// <summary>Checks a host key.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="key">Key presented by the server.</param>
	/// <param name="state">State of the attempt; receives the question if the key is not trusted.</param>
	/// <returns>Returns TRUE if the key is trusted, otherwise returns FALSE.</returns>
	private bool _CheckHostKey(DbSshTunnelSettings settings, DbSshHostKey key, _Attempt state)
	{
		if(_Accepted.TryGetValue(key.Host + ":" + key.Port.ToString() + ":" + key.Algorithm, out DbSshHostKey? accepted) && accepted.Matches(key)) { return true; }

		IReadOnlyList<DbSshHostKey> known;
		try
		{
			known = _GetKnownKeys(settings.Host, settings.Port);
		}
		catch(Exception ex)
		{
			state.Error = ex;
			return false;
		}
		if(known.Any(m => m.Matches(key))) { return true; }

		DbSshHostKey? changed = known.FirstOrDefault(m => (m.Algorithm == key.Algorithm));
		state.HostKey = new() { Key = key, Status = ((changed is null) ? DbSshHostKeyStatus.UNKNOWN : DbSshHostKeyStatus.CHANGED), KnownKey = changed };
		return false;
	}


	/// <summary>Asks the user to confirm a host key.</summary>
	/// <param name="request">Question.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <exception cref="DbSshException">Thrown when the key is rejected.</exception>
	private static async Task _ConfirmHostKeyAsync(DbSshHostKeyRequest request, CancellationToken cancellationToken)
	{
		DbSshHostKeyDecision decision = DbSshHostKeyDecision.REJECT;
		if(DbSsh.HostKeyHandler is Func<DbSshHostKeyRequest, CancellationToken, Task<DbSshHostKeyDecision>> handler)
		{
			decision = await handler(request, cancellationToken).ConfigureAwait(false);
		}

		DbSshHostKey key = request.Key;
		string server = (key.Host + ((key.Port == DbSsh.DEFAULT_PORT) ? string.Empty : (":" + key.Port.ToString())));
		switch(decision)
		{
			case DbSshHostKeyDecision.ACCEPT_ALWAYS:
				DbSsh.HostKeyStore.Save(key);
				_Accepted[key.Host + ":" + key.Port.ToString() + ":" + key.Algorithm] = key;
				return;
			case DbSshHostKeyDecision.ACCEPT_ONCE:
				_Accepted[key.Host + ":" + key.Port.ToString() + ":" + key.Algorithm] = key;
				return;
		}

		if(request.Status == DbSshHostKeyStatus.CHANGED)
		{
			throw new DbSshException(DbSshErrorKind.HOST_KEY_CHANGED, "databases:ssh.error.hostkey.changed".LookUp("The host key of $server has changed ($fingerprint). Someone could be intercepting the connection.",
									 ("server", server), ("fingerprint", key.Fingerprint)));
		}
		throw new DbSshException(DbSshErrorKind.HOST_KEY_REJECTED, "databases:ssh.error.hostkey.unknown".LookUp("The host key of $server is unknown ($fingerprint).",
								 ("server", server), ("fingerprint", key.Fingerprint)));
	}


	/// <summary>Connects and starts the forwarding.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="methods">Authentication methods.</param>
	/// <param name="state">State of the attempt.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tunnel.</returns>
	private async Task<IDbSshTunnel> _ConnectAsync(DbSshTunnelSettings settings, AuthenticationMethod[] methods, _Attempt state, CancellationToken cancellationToken)
	{
		ConnectionInfo info = new(settings.Host, settings.Port, settings.User, methods) { Timeout = DbSsh.ConnectTimeout };
		SshClient client = new(info) { KeepAliveInterval = TimeSpan.FromSeconds(30) };

		client.HostKeyReceived += (s, e) =>
		{
			DbSshHostKey key = new(settings.Host, settings.Port, _GetKeyType(e.HostKey, e.HostKeyName), e.HostKey);
			e.CanTrust = _CheckHostKey(settings, key, state);
		};

		try
		{
			await client.ConnectAsync(cancellationToken).ConfigureAwait(false);
		}
		catch(Exception)
		{
			client.Dispose();
			throw;
		}

		ForwardedPortLocal port = new("127.0.0.1", 0, settings.Target.Host, (uint) settings.Target.Port);
		try
		{
			client.AddForwardedPort(port);
			port.Start();
		}
		catch(Exception ex)
		{
			port.Dispose();
			client.Dispose();
			throw new DbSshException(DbSshErrorKind.FORWARDING, "databases:ssh.error.forward".LookUp("The local port for $target cannot be opened: $message",
									 ("target", settings.Target.ToString()), ("message", ex.Message)), ex);
		}
		return new _SshTunnel(settings, client, port);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the <c>known_hosts</c> file of OpenSSH, NULL or empty for none.</summary>
	/// <remarks>The default is <c>.ssh\known_hosts</c> in the profile of the user. It is only read if
	///          <see cref="DbSsh.UseKnownHostsFile"/> is set.</remarks>
	public string? KnownHostsFile
	{
		get; set;
	} = _KnownHosts._DefaultFile;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbSshConnector                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public async Task<IDbSshTunnel> OpenAsync(DbSshTunnelSettings settings, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(settings);

		string server = _GetServer(settings);
		bool retry = false;
		int attempts = 0;
		IPrivateKeySource[]? keys = null;

		while(true)
		{
			cancellationToken.ThrowIfCancellationRequested();

			_Attempt state = new();
			string? password = null;
			List<AuthenticationMethod> methods = new();

			switch(settings.Authentication)
			{
				case DbSshAuthentication.KEY_FILE:
					keys ??= [await _LoadKeyAsync(settings, cancellationToken).ConfigureAwait(false)];
					methods.Add(new PrivateKeyAuthenticationMethod(settings.User, keys));
					break;
				case DbSshAuthentication.AGENT:
					keys ??= await _GetAgentKeysAsync(cancellationToken).ConfigureAwait(false);
					methods.Add(new PrivateKeyAuthenticationMethod(settings.User, keys));
					break;
				default:
					password = await _GetSecretAsync(settings, DbSshSecretKind.PASSWORD, settings.Password, retry, cancellationToken).ConfigureAwait(false);
					methods.Add(new PasswordAuthenticationMethod(settings.User, password));
					break;
			}
			methods.Add(_CreateKeyboardInteractive(settings, password, state, cancellationToken));

			try
			{
				return await _ConnectAsync(settings, methods.ToArray(), state, cancellationToken).ConfigureAwait(false);
			}
			catch(DbSshException) { throw; }
			catch(OperationCanceledException) { throw; }
			catch(Exception) when (state.HostKey is not null)
			{
				await _ConfirmHostKeyAsync(state.HostKey, cancellationToken).ConfigureAwait(false);
				continue;
			}
			catch(Exception ex) when (state.Error is not null)
			{
				throw new DbSshException(DbSshErrorKind.CONNECTION, "databases:ssh.error.knownhosts".LookUp("The known host keys cannot be read: $message",
										 ("message", state.Error.Message)), ex);
			}
			catch(SshAuthenticationException ex)
			{
				if(state.Cancelled) { throw new OperationCanceledException(); }

				_Secrets.TryRemove(_GetSecretKey(settings, DbSshSecretKind.PASSWORD), out _);
				attempts++;
				if((settings.Authentication != DbSshAuthentication.PASSWORD) || (DbSsh.SecretHandler is null) || (attempts >= _MAX_ATTEMPTS))
				{
					throw new DbSshException(DbSshErrorKind.AUTHENTICATION, "databases:ssh.error.authentication".LookUp("$user@$server has rejected the sign-in.",
											 ("user", settings.User), ("server", server)), ex);
				}
				retry = true;
			}
			catch(SshOperationTimeoutException ex)
			{
				throw new DbSshException(DbSshErrorKind.CONNECTION, "databases:ssh.error.timeout".LookUp("$server does not answer.", ("server", server)), ex);
			}
			catch(Exception ex) when (ex is SocketException or SshException or IOException)
			{
				throw new DbSshException(DbSshErrorKind.CONNECTION, "databases:ssh.error.connect".LookUp("Cannot connect to $server: $message",
										 ("server", server), ("message", ex.Message)), ex);
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Attempt                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class keeps the state of a connection attempt.</summary>
	private sealed class _Attempt
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets the host key question, NULL if the host key has been trusted.</summary>
		public DbSshHostKeyRequest? HostKey
		{
			get; set;
		}


		/// <summary>Gets or sets an error that occurred while checking the host key, NULL for none.</summary>
		public Exception? Error
		{
			get; set;
		}


		/// <summary>Gets or sets if the user has cancelled a keyboard-interactive question.</summary>
		public bool Cancelled
		{
			get; set;
		}
	}
}
