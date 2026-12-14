namespace Robbiblubber.Data.Databases.Shell;

using System.Globalization;
using System.Reflection;

using Robbiblubber.Data.Databases.History;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class runs a shell session: it connects, executes scripts and writes the results as text.</summary>
/// <remarks><para>The connection comes from a connection file (encrypted files are unlocked with a secret that is asked for) or
///          from a provider key with settings. Secrets that are not saved are asked for, if the input is interactive.</para>
///          <para>Scripts given with <c>--command</c> or <c>--file</c>, or read from a redirected input, are executed once. Otherwise
///          the session reads statements interactively until <c>/exit</c>, <c>/quit</c> or the end of the input; a statement is
///          executed when it is terminated (see <see cref="StatementCollector"/>).</para>
///          <para>Interactively, the shell also starts without a connection; <c>/connect</c> opens a connection file or an ad-hoc
///          connection, also instead of the current one. Bind variables and the transaction log stay across connections, as does
///          the transaction mode. A script given with <c>--init</c> is executed first.</para>
///          <para>Interactively, <c>/run &lt;file&gt;</c> executes a script file, <c>/transactions log</c> shows the transaction log
///          and <c>/transactions clear</c> removes its closed transactions. Bind variables that a statement uses and that are not
///          defined are asked for. While a transaction is open, the prompt shows the number of its changes, for example
///          <c>main*3&gt; </c>; when the shell ends with changes, it asks whether they are committed. With
///          <see cref="ShowProgress"/>, a spinner shows the elapsed time of the running statement.</para>
///          <para>Exit codes: 0 when all statements have succeeded, 1 when a statement has failed, 2 when the connection could not
///          be established.</para></remarks>
public sealed partial class ShellSession
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Usage text.</summary>
	public const string USAGE = """
		Usage:
		  rqsh <connection file> [<connection path>] [options]
		  rqsh --provider <key> --set <name>=<value> [--set ...] [options]
		  rqsh [options]           start without a connection (use /connect)

		Options:
		  -c, --command <script>   execute the script and exit
		  -f, --file <file>        execute the script file and exit
		  --init <file>            execute the script file first, then go on
		  --delete-init            delete the --init file after it has been read
		  -p, --provider <key>     provider key, for example sqlite
		  -s, --set <name>=<value> provider setting, for example File=data.db
		  --lang <locale>          use a locale, for example de
		  --no-history             do not read or write the statement history
		  --no-plugins             do not load plug-ins
		  -h, --help               show this text

		Interactive commands: /help, /connect, /run, /transactions log|clear, /exit, /quit;
		statements end with a semicolon.
		""";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of attempts to enter a secret.</summary>
	private const int _SECRET_ATTEMPTS = 3;

	/// <summary>Syntax of <c>/connect</c>, without the prefix.</summary>
	private const string _CONNECT_SYNTAX = "connect <file> [<path>] | --provider <key> --set <name>=<value> ...";

	/// <summary>Syntax of <c>/run</c>, without the prefix.</summary>
	private const string _RUN_SYNTAX = "run <file>";

	/// <summary>Client command prefix while there is no connection.</summary>
	private const string _DEFAULT_PREFIX = "/";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the running execution.</summary>
	private readonly object _Lock = new();

	/// <summary>Cancellation source of the running execution, NULL if nothing is running.</summary>
	private CancellationTokenSource? _Running = null;

	/// <summary>Number of errors of the current execution.</summary>
	private int _Errors = 0;

	/// <summary>Determines if the history is used.</summary>
	private bool _UseHistory = true;

	/// <summary>Open connection, NULL if there is none.</summary>
	private IDbProvider? _Provider = null;

	/// <summary>History of the connection, NULL if none.</summary>
	private SqlHistory? _History = null;

	/// <summary>Attachment of the history to the interpreter, NULL if none.</summary>
	private IDisposable? _HistoryAttachment = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="input">Input.</param>
	/// <param name="output">Output for results.</param>
	/// <param name="error">Output for errors of the shell itself.</param>
	/// <param name="historyStore">History store, NULL for no history.</param>
	public ShellSession(IShellInput input, TextWriter output, TextWriter error, SqlHistoryStore? historyStore)
	{
		ArgumentNullException.ThrowIfNull(input);
		ArgumentNullException.ThrowIfNull(output);
		ArgumentNullException.ThrowIfNull(error);

		Input = input;
		Output = output;
		Error = error;
		HistoryStore = historyStore;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of a provider in its connection file.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the path, folder names and the provider name separated by slashes.</returns>
	private static string _GetPath(IDbProvider provider)
	{
		List<string> rval = [provider.Name];

		for(ConnectionFolder? i = provider.Parent; (i is not null) && (i.Parent is not null); i = i.Parent) { rval.Insert(0, i.Name); }
		return string.Join('/', rval);
	}


	/// <summary>Gets the text of a statement on one line: line breaks and tabs are replaced by blanks.</summary>
	/// <param name="statement">Statement, NULL for none.</param>
	/// <returns>Returns the text.</returns>
	private static string _GetStatementText(SqlStatement? statement)
	{
		if(statement is null) { return string.Empty; }
		return string.Join(' ', statement.Text.Split(['\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
	}


	/// <summary>Gets the text of bind values, for example <c>id = 1, name = 'Bob'</c>.</summary>
	/// <param name="variables">Variables.</param>
	/// <returns>Returns the text.</returns>
	private static string _GetBindText(IReadOnlyList<SqlBindVariable> variables)
	{
		return string.Join(", ", variables.Select(m => m.Name + " = " + m.Value switch
		{
			null => "NULL",
			string t => "'" + t.Replace("'", "''") + "'",
			byte[] b => "X'" + Convert.ToHexString(b) + "'",
			IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
			object o => (o.ToString() ?? string.Empty)
		}));
	}


	/// <summary>Gets the text of the number of rows a change has affected.</summary>
	/// <param name="count">Number of rows, NULL or negative if unknown.</param>
	/// <returns>Returns the text.</returns>
	private static string _GetAffectedText(long? count)
	{
		if((count is null) || (count < 0)) { return "dbshell:text.log.done".LookUp("Done"); }
		return ((count == 1) ? "dbshell:text.log.affected1".LookUp("1 row affected") : "dbshell:text.log.affected".LookUp("$count rows affected", ("count", count)));
	}


	/// <summary>Gets if an answer starts with the letter of an answer: the English one or the one of the locale.</summary>
	/// <param name="answer">Answer, trimmed.</param>
	/// <param name="english">English letter.</param>
	/// <param name="localized">Letter of the locale.</param>
	/// <returns>Returns TRUE if the answer starts with one of the letters, otherwise returns FALSE.</returns>
	private static bool _IsAnswer(string answer, string english, string localized)
	{
		return (answer.StartsWith(english, StringComparison.OrdinalIgnoreCase) || ((localized.Length > 0) && answer.StartsWith(localized, StringComparison.OrdinalIgnoreCase)));
	}


	/// <summary>Deletes the init file, if requested (<see cref="ShellOptions.DeleteInitFile"/>).</summary>
	/// <param name="options">Options.</param>
	private static void _DeleteInitFile(ShellOptions options)
	{
		if((!options.DeleteInitFile) || (options.InitFile is null)) return;

		try
		{
			if(File.Exists(options.InitFile)) { File.Delete(options.InitFile); }
		}
		catch(Exception) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Counts the errors of a result stream and starts the time of the progress with every statement.</summary>
	/// <param name="results">Results.</param>
	/// <param name="progress">Progress, NULL for none.</param>
	/// <returns>Returns the results.</returns>
	private async IAsyncEnumerable<SqlResult> _CountErrorsAsync(IAsyncEnumerable<SqlResult> results, _ShellProgress? progress)
	{
		await foreach(SqlResult i in results.ConfigureAwait(false))
		{
			if(i is SqlError) { _Errors++; }
			if(i is SqlStatementStarted) { progress?._Restart(); }
			yield return i;
		}
	}


	/// <summary>Gets the prompt: the name of the connection; while a transaction is open followed by <c>*</c> and the number of
	///          its changes, for example <c>main*3&gt; </c>.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="continuation">Determines if the prompt continues a statement.</param>
	/// <returns>Returns the prompt.</returns>
	private string _GetPrompt(ISqlInterpreter interpreter, bool continuation)
	{
		string name = interpreter.Provider.Name;
		if(interpreter.Provider.Transaction is not null)
		{
			int count = TransactionLog.OpenCount;
			name += "*" + ((count > 0) ? count.ToString(CultureInfo.InvariantCulture) : string.Empty);
		}
		return (continuation ? (new string(' ', Math.Max(name.Length - 1, 0)) + "-> ") : (name + "> "));
	}


	/// <summary>Gets the name of the provider type of a connection, as the status bar of the client shows it.</summary>
	/// <param name="provider">Connection.</param>
	/// <returns>Returns the display name of the provider type; for a host with a guest, followed by the product of the guest, for
	///          example <c>ODBC → PostgreSQL 17.2</c>.</returns>
	private static string _GetProviderName(IDbProvider provider)
	{
		string rval = provider.Descriptor.DisplayName;
		if((provider is IDbHostProvider host) && (host.GuestProduct is string guest)) { rval += " → " + guest; }
		return rval;
	}


	/// <summary>Asks for the user name and the password after a failed sign-in and sets them for the session.</summary>
	/// <param name="provider">Connection.</param>
	/// <returns>Returns TRUE if credentials have been entered, FALSE if the input has ended.</returns>
	/// <remarks>An empty user name keeps the user name of the configuration.</remarks>
	private bool _AskCredentials(IDbProvider provider)
	{
		string user = provider.GetUserName();
		string? name = Input.ReadLine(((user.Length == 0) ? "dbshell:prompt.user".LookUp("User:")
																: "dbshell:prompt.userdefault".LookUp("User [$user]:", ("user", user))) + " ");
		if(name is null) { return false; }

		name = name.Trim();
		if(name.Length > 0) { user = name; }
		string? password = Input.ReadSecret(((user.Length == 0) ? "dbshell:prompt.passwordonly".LookUp("Password:")
																: "dbshell:prompt.password".LookUp("Password for $user:", ("user", user))) + " ");
		if(password is null) { return false; }

		provider.SetCredentials(name, password);
		return true;
	}


	/// <summary>Opens a connection; if signing in fails and the input is interactive, asks for the user name and the password.</summary>
	/// <param name="provider">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection is open.</returns>
	/// <remarks><para>A failed sign-in is detected by the provider (<see cref="IDbProvider.IsAuthenticationError"/>). The
	///          credentials can be entered up to three times; they are kept for the session
	///          (<see cref="IDbProvider.SetCredentials"/>), so <c>/connect</c> to the same connection uses them again, and never
	///          saved.</para>
	///          <para>If the connection cannot be opened with the entered credentials, or the input ends, the credentials are removed
	///          and the last error is thrown.</para></remarks>
	private async Task _OpenAsync(IDbProvider provider, CancellationToken cancellationToken)
	{
		bool asked = false;

		for(int i = 0; ; i++)
		{
			try
			{
				await provider.OpenAsync(cancellationToken).ConfigureAwait(false);
				return;
			}
			catch(Exception ex) when ((ex is not OperationCanceledException) && Input.IsInteractive && provider.SupportsCredentials && provider.IsAuthenticationError(ex))
			{
				Error.WriteLine("dbshell:error.signin".LookUp("Sign-in failed: $message", ("message", ex.Message)));
				if((i < _SECRET_ATTEMPTS) && _AskCredentials(provider))
				{
					asked = true;
					continue;
				}

				if(asked) { provider.ClearCredentials(); }
				throw;
			}
			catch(Exception)
			{
				if(asked) { provider.ClearCredentials(); }
				throw;
			}
		}
	}


	/// <summary>Unlocks an encrypted connection file.</summary>
	/// <param name="file">Connection file.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the file has been unlocked.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the file could not be unlocked.</exception>
	private async Task _UnlockAsync(ConnectionFile file, CancellationToken cancellationToken)
	{
		for(int i = 0; i < _SECRET_ATTEMPTS; i++)
		{
			string? secret = Input.ReadSecret("dbshell:prompt.secret".LookUp("Secret for $file:", ("file", file.Name)) + " ");
			if(secret is null) { break; }

			if(await file.UnlockAsync(secret, cancellationToken).ConfigureAwait(false)) { return; }
			Error.WriteLine("dbshell:error.secret".LookUp("Wrong secret."));
		}
		throw new InvalidOperationException("dbshell:error.locked".LookUp("The connection file could not be unlocked."));
	}


	/// <summary>Selects a provider of a connection file.</summary>
	/// <param name="file">Connection file.</param>
	/// <param name="path">Connection path, NULL if none has been given.</param>
	/// <returns>Returns the provider.</returns>
	/// <exception cref="InvalidOperationException">Thrown when no provider could be selected.</exception>
	private IDbProvider _SelectProvider(ConnectionFile file, string? path)
	{
		if(path is not null)
		{
			return (file.Root.Find(path) ?? throw new InvalidOperationException("dbshell:error.notfound".LookUp("Connection \"$path\" not found.", ("path", path))));
		}
		if(file.IsSingleConnection) { return (IDbProvider) file.Root.Items[0]; }

		List<IDbProvider> providers = file.GetProviders().ToList();
		if(providers.Count == 0) { throw new InvalidOperationException("dbshell:error.empty".LookUp("The connection file contains no connections.")); }
		if(!Input.IsInteractive) { throw new InvalidOperationException("dbshell:error.choose".LookUp("The connection file contains several connections; give a connection path.")); }

		for(int i = 0; i < providers.Count; i++) { Output.WriteLine($"{i + 1,3}  {_GetPath(providers[i])}"); }

		while(true)
		{
			string? line = Input.ReadLine("dbshell:prompt.choose".LookUp("Connection:") + " ");
			if(line is null) { throw new InvalidOperationException("dbshell:error.cancelled".LookUp("Cancelled.")); }

			if(int.TryParse(line.Trim(), out int n) && (n >= 1) && (n <= providers.Count)) { return providers[n - 1]; }

			IDbProvider? rval = file.Root.Find(line.Trim());
			if(rval is not null) { return rval; }
		}
	}


	/// <summary>Asks for secrets that have not been saved.</summary>
	/// <param name="provider">Provider.</param>
	/// <remarks>Nothing is asked for if the provider is configured with a connection string, which does not use the settings, or
	///          if it supports credentials: then the shell asks for the user name and the password when signing in fails
	///          (<see cref="_OpenAsync"/>), and other secrets, such as passwords of certificates, are usually not needed.</remarks>
	private void _AskSecrets(IDbProvider provider)
	{
		if((!Input.IsInteractive) || provider.SupportsCredentials || (!string.IsNullOrWhiteSpace(provider.EnhancedConnectionString))) { return; }

		foreach(PropertyInfo i in provider.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
		{
			if((i.PropertyType != typeof(string)) || (!i.CanWrite) || (i.GetCustomAttribute<DbSecretAttribute>() is null)) { continue; }
			if(!string.IsNullOrEmpty((string?) i.GetValue(provider))) { continue; }

			string? value = Input.ReadSecret("dbshell:prompt.setting".LookUp("$setting for $name:", ("setting", i.Name), ("name", provider.Name)) + " ");
			if(value is not null) { i.SetValue(provider, value); }
		}
	}


	/// <summary>Creates the provider from the options.</summary>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the provider and its connection file, NULL if it does not come from a file.</returns>
	private async Task<(IDbProvider Provider, ConnectionFile? File)> _ResolveAsync(ShellOptions options, CancellationToken cancellationToken)
	{
		if(options.ProviderKey is not null)
		{
			if(DbProviders.Find(options.ProviderKey) is null)
			{
				throw new InvalidOperationException("dbshell:error.provider".LookUp("Unknown provider \"$key\".", ("key", options.ProviderKey)));
			}

			DbProviderSetting[] arrays = DbProviders.Find(options.ProviderKey)!.Settings.Where(m => m.Type.IsArray).ToArray();
			DdnElement data = Ddn.Create();
			data.Set("provider", options.ProviderKey);
			foreach((string Name, string Value) i in options.Settings)
			{
				if(!arrays.Any(m => string.Equals(m.Name, i.Name, StringComparison.OrdinalIgnoreCase))) { data.Set(i.Name, i.Value); }
			}

			IDbProvider rval = DbProviders.Load(data);
			foreach(DbProviderSetting i in arrays)
			{
				string[] values = options.Settings.Where(m => string.Equals(m.Name, i.Name, StringComparison.OrdinalIgnoreCase)).Select(m => m.Value).ToArray();
				if(values.Length == 0) { continue; }

				Type type = i.Type.GetElementType()!;
				Array array = Array.CreateInstance(type, values.Length);
				for(int j = 0; j < values.Length; j++) { array.SetValue(((type == typeof(string)) ? values[j] : Convert.ChangeType(values[j], type, CultureInfo.InvariantCulture)), j); }
				i.SetValue(rval, array);
			}
			if(string.IsNullOrEmpty(rval.Name)) { rval.Name = rval.Descriptor.Key; }

			return (rval, null);
		}

		ConnectionFile file = await ConnectionFile.LoadAsync(options.ConnectionFile!, cancellationToken).ConfigureAwait(false);
		if(file.IsLocked) { await _UnlockAsync(file, cancellationToken).ConfigureAwait(false); }

		return (_SelectProvider(file, options.ConnectionPath), file);
	}


	/// <summary>Gets the client command prefix: the one of the language, or <c>/</c> without a connection.</summary>
	private string _Prefix
	{
		get { return (Interpreter?.Language.ClientCommandPrefix ?? _DEFAULT_PREFIX); }
	}


	/// <summary>Gets if a line is a shell command: the prefix and the command name, optionally followed by arguments.</summary>
	/// <param name="line">Line, trimmed.</param>
	/// <param name="command">Command name.</param>
	/// <param name="arguments">Receives the arguments, without a closing semicolon.</param>
	/// <returns>Returns TRUE if the line is the command, otherwise returns FALSE.</returns>
	private bool _IsCommand(string line, string command, out string arguments)
	{
		arguments = string.Empty;
		string name = (_Prefix + command);

		if(!line.StartsWith(name, StringComparison.OrdinalIgnoreCase)) { return false; }
		if((line.Length > name.Length) && (!char.IsWhiteSpace(line[name.Length])) && (line[name.Length] != ';')) { return false; }

		arguments = line[name.Length..].Trim();
		if(arguments.EndsWith(';')) { arguments = arguments[..^1].TrimEnd(); }
		return true;
	}


	/// <summary>Opens a connection; the current connection is closed when the new one is open, its bind variables, transaction
	///          log and transaction mode go on with the new one.</summary>
	/// <param name="options">Options with the connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the connection is open, FALSE if it has failed; the error has been written.</returns>
	private async Task<bool> _ConnectAsync(ShellOptions options, CancellationToken cancellationToken)
	{
		IDbProvider provider;
		ConnectionFile? file;

		try
		{
			(provider, file) = await _ResolveAsync(options, cancellationToken).ConfigureAwait(false);
			_AskSecrets(provider);
			await _OpenAsync(provider, cancellationToken).ConfigureAwait(false);
		}
		catch(Exception ex) when (ex is not OperationCanceledException)
		{
			Error.WriteLine("dbshell:error.connect".LookUp("Connection failed: $message", ("message", ex.Message)));
			return false;
		}

		ISqlInterpreter? old = Interpreter;
		await _DisconnectAsync().ConfigureAwait(false);

		ISqlInterpreter interpreter = provider.CreateInterpreter();
		interpreter.BindVariables = BindVariables;
		interpreter.TransactionLog = TransactionLog;
		if(old is not null) { interpreter.TransactionMode = old.TransactionMode; }
		_Provider = provider;
		Interpreter = interpreter;

		if(_UseHistory && (HistoryStore is not null))
		{
			try
			{
				_History = await HistoryStore.OpenAsync(provider, file, cancellationToken).ConfigureAwait(false);
				_HistoryAttachment = _History?.Attach(interpreter);

				if((_History is not null) && Input.IsInteractive)
				{
					foreach(SqlHistoryEntry i in (await _History.SearchAsync(null, 500, cancellationToken).ConfigureAwait(false)).Reverse()) { Input.AddHistory(i.Text); }
				}
			}
			catch(Exception ex) when (ex is not OperationCanceledException)
			{
				Error.WriteLine("dbshell:error.history".LookUp("The history is not available: $message", ("message", ex.Message)));
			}
		}
		return true;
	}


	/// <summary>Closes the connection, if there is one.</summary>
	/// <returns>Returns a task that completes when the connection has been closed.</returns>
	private async Task _DisconnectAsync()
	{
		IDbProvider? provider = _Provider;
		_Provider = null;
		Interpreter = null;

		_HistoryAttachment?.Dispose();
		_HistoryAttachment = null;
		if(_History is not null) { await _History.DisposeAsync().ConfigureAwait(false); }
		_History = null;
		if(provider is not null) { await provider.DisposeAsync().ConfigureAwait(false); }
	}


	/// <summary>Executes <c>/connect</c>: <c>/connect &lt;file&gt; [&lt;path&gt;]</c> or <c>/connect --provider &lt;key&gt; --set
	///          &lt;name&gt;=&lt;value&gt; ...</c>.</summary>
	/// <param name="arguments">Arguments.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the connection is open, FALSE if it has failed; the error has been written.</returns>
	private async Task<bool> _ExecuteConnectAsync(string arguments, CancellationToken cancellationToken)
	{
		ShellOptions options;
		try
		{
			options = ShellOptions.Parse(ShellOptions.SplitArguments(arguments));
			if((!options.HasConnection) || (options.Command is not null) || (options.ScriptFile is not null) || (options.InitFile is not null) ||
			   (options.Language is not null) || (!options.UseHistory) || options.ShowHelp)
			{
				throw new ArgumentException(string.Empty);
			}
		}
		catch(ArgumentException)
		{
			Error.WriteLine("dbshell:error.connectusage".LookUp("Usage: $usage", ("usage", _Prefix + _CONNECT_SYNTAX)));
			return false;
		}

		if(!await _ConnectAsync(options, cancellationToken).ConfigureAwait(false)) { return false; }

		Output.WriteLine("dbshell:text.connected".LookUp("Connected to $name ($provider). Type /help for help.", ("name", _Provider!.Name), ("provider", _GetProviderName(_Provider))));
		return true;
	}


	/// <summary>Writes the help of the shell commands.</summary>
	private void _WriteShellHelp()
	{
		string prefix = _Prefix;

		Output.WriteLine("dbshell:help.shell".LookUp("Shell commands:"));
		Output.WriteLine("  " + prefix + _CONNECT_SYNTAX);
		Output.WriteLine("      " + "dbshell:help.connect".LookUp("Opens a connection file or an ad-hoc connection instead of the current connection."));
		Output.WriteLine("  " + prefix + _RUN_SYNTAX);
		Output.WriteLine("      " + "dbshell:help.run".LookUp("Executes a script file."));
		Output.WriteLine("  " + prefix + "transactions log");
		Output.WriteLine("      " + "dbshell:help.log".LookUp("Shows the transaction log."));
		Output.WriteLine("  " + prefix + "transactions clear");
		Output.WriteLine("      " + "dbshell:help.clear".LookUp("Removes the closed transactions from the transaction log."));
		Output.WriteLine("  " + prefix + "exit, " + prefix + "quit");
		Output.WriteLine("      " + "dbshell:help.exit".LookUp("Ends the shell."));
		Output.WriteLine();
	}


	/// <summary>Reads a script file.</summary>
	/// <param name="path">File path.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the script, NULL if the file could not be read; the error has been written.</returns>
	private async Task<string?> _ReadFileAsync(string path, CancellationToken cancellationToken)
	{
		try
		{
			return await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
		{
			Error.WriteLine("dbshell:error.file".LookUp("The file $file could not be read: $message", ("file", path), ("message", ex.Message)));
			return null;
		}
	}


	/// <summary>Executes a script file.</summary>
	/// <param name="path">File path.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of errors.</returns>
	private async Task<int> _ExecuteFileAsync(string path, CancellationToken cancellationToken)
	{
		string? script = await _ReadFileAsync(path, cancellationToken).ConfigureAwait(false);
		if(script is null) { return 1; }

		return await ExecuteAsync(Interpreter!, script, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Asks for the values of the bind variables a script uses that are not defined, if the input is interactive.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <returns>Returns TRUE if the script can be executed, FALSE if the input has been cancelled; then a message has been
	///          written.</returns>
	/// <remarks>The values are read as with the type Auto (<see cref="SqlBindType.AUTO"/>), for example <c>42</c>,
	///          <c>'text'</c> or <c>NULL</c>, and stay for the session. An empty input cancels. Without an interactive input,
	///          nothing is asked, so the execution fails.</remarks>
	private bool _AskBindVariables(ISqlInterpreter interpreter, string script)
	{
		if(!Input.IsInteractive) { return true; }

		IReadOnlyList<string> missing = interpreter.GetUndefinedBindVariables(script);
		if(missing.Count == 0) { return true; }

		string prefixes = interpreter.BindVariables.GetPrefixes(interpreter.Language);
		string prefix = ((prefixes.Length > 0) ? prefixes[..1] : string.Empty);
		List<SqlBindVariable> values = [];

		foreach(string i in missing)
		{
			while(true)
			{
				string? text = Input.ReadLine("dbshell:prompt.bind".LookUp("Value for $name:", ("name", prefix + i)) + " ");
				if(string.IsNullOrWhiteSpace(text))
				{
					Error.WriteLine("dbshell:error.notexecuted".LookUp("Not executed."));
					return false;
				}

				try
				{
					values.Add(SqlBindVariable.Parse(i, SqlBindType.AUTO, text.Trim()));
					break;
				}
				catch(FormatException ex) { Error.WriteLine(ex.Message); }
			}
		}

		interpreter.BindVariables.Set(values);
		return true;
	}


	/// <summary>Executes a script interactively: undefined bind variables are asked for first.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of errors; 0 if the script has not been executed because the input has been cancelled.</returns>
	private async Task<int> _ExecuteInteractiveAsync(ISqlInterpreter interpreter, string script, CancellationToken cancellationToken)
	{
		if(!_AskBindVariables(interpreter, script)) { return 0; }
		return await ExecuteAsync(interpreter, script, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Executes <c>/run &lt;file&gt;</c>.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="arguments">Arguments.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of errors.</returns>
	private async Task<int> _ExecuteRunAsync(ISqlInterpreter interpreter, string arguments, CancellationToken cancellationToken)
	{
		string[] args = ShellOptions.SplitArguments(arguments);
		if(args.Length != 1)
		{
			Error.WriteLine("dbshell:error.runusage".LookUp("Usage: $usage", ("usage", _Prefix + _RUN_SYNTAX)));
			return 1;
		}

		string? script = await _ReadFileAsync(args[0], cancellationToken).ConfigureAwait(false);
		if(script is null) { return 1; }

		return await _ExecuteInteractiveAsync(interpreter, script, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Executes <c>/transactions log</c> or <c>/transactions clear</c>.</summary>
	/// <param name="arguments">Arguments: <c>log</c> or <c>clear</c>.</param>
	/// <returns>Returns TRUE if the arguments are one of these, FALSE if the command is left to the interpreter.</returns>
	private bool _ExecuteTransactions(string arguments)
	{
		if(string.Equals(arguments, "log", StringComparison.OrdinalIgnoreCase))
		{
			_WriteTransactionLog();
			return true;
		}
		if(string.Equals(arguments, "clear", StringComparison.OrdinalIgnoreCase))
		{
			TransactionLog.Clear();
			Output.WriteLine("dbshell:text.log.cleared".LookUp("Closed transactions removed."));
			return true;
		}
		return false;
	}


	/// <summary>Writes the transaction log: every change with its number and time, its statement on one line, and below its
	///          result and bind values; savepoints and the ends of transactions as lines of their own. Changes and savepoints
	///          that have been undone by <c>ROLLBACK TO</c> are marked.</summary>
	private void _WriteTransactionLog()
	{
		IReadOnlyList<SqlTransactionLogEntry> entries = TransactionLog.Entries;
		if(entries.Count == 0)
		{
			Output.WriteLine("dbshell:text.log.empty".LookUp("The transaction log is empty."));
			return;
		}

		string undone = " " + "dbshell:text.log.undone".LookUp("(undone)");
		foreach(SqlTransactionLogEntry i in entries)
		{
			string time = i.Time.ToLocalTime().ToString("T", CultureInfo.CurrentCulture);
			string mark = ((i.State == SqlTransactionLogEntryState.UNDONE) ? undone : string.Empty);

			switch(i.Kind)
			{
				case SqlTransactionLogEntryKind.CHANGE:
					string result = _GetAffectedText(i.RowsAffected);
					if(i.BindValues.Count > 0) { result += "; " + _GetBindText(i.BindValues); }

					Output.WriteLine(i.Number.ToString(CultureInfo.CurrentCulture).PadLeft(4) + "  " + time + "  " + _GetStatementText(i.Statement));
					Output.WriteLine(new string(' ', time.Length + 8) + result + mark);
					break;
				case SqlTransactionLogEntryKind.SAVEPOINT:
					string savepoint = (i.Released ? "dbshell:text.log.savepointreleased".LookUp("Savepoint $name (released)", ("name", i.Savepoint ?? string.Empty))
												   : "dbshell:text.log.savepoint".LookUp("Savepoint $name", ("name", i.Savepoint ?? string.Empty)));
					Output.WriteLine("      " + time + "  -- " + savepoint + " --" + mark);
					break;
				default:
					string end = i.End switch
					{
						SqlTransactionEnd.COMMITTED => "dbshell:text.log.committed".LookUp("Committed"),
						SqlTransactionEnd.DDL_COMMITTED => "dbshell:text.log.ddlcommitted".LookUp("Committed (DDL)"),
						SqlTransactionEnd.CONNECTION_CLOSED => "dbshell:text.log.connectionclosed".LookUp("Connection closed, rolled back"),
						_ => "dbshell:text.log.rolledback".LookUp("Rolled back")
					};
					Output.WriteLine("      " + time + "  == " + end + " ==");
					Output.WriteLine();
					break;
			}
		}
	}


	/// <summary>Asks whether the changes of the open transaction are committed before the shell ends; it asks only if the input
	///          is interactive and the transaction has changes. Otherwise the transaction is rolled back when the connection is
	///          closed.</summary>
	/// <returns>Returns a task that completes when the transaction has been committed or rolled back.</returns>
	private async Task _AskCommitAsync()
	{
		IDbProvider? provider = _Provider;
		int count = TransactionLog.OpenCount;
		if((!Input.IsInteractive) || (provider?.Transaction is null) || (count == 0)) return;

		string question = ((count == 1) ? "dbshell:prompt.commit1".LookUp("Commit 1 change? [y/n]") : "dbshell:prompt.commit".LookUp("Commit $count changes? [y/n]", ("count", count)));
		string yes = "dbshell:answer.yes".LookUp("y");
		string no = "dbshell:answer.no".LookUp("n");

		while(true)
		{
			string? answer = Input.ReadLine(question + " ")?.Trim();
			bool commit = ((answer is not null) && _IsAnswer(answer, "y", yes));
			if((answer is not null) && (!commit) && (!_IsAnswer(answer, "n", no))) { continue; }

			try
			{
				if(commit)
				{
					await provider.CommitAsync().ConfigureAwait(false);
					Output.WriteLine("dbshell:text.committed".LookUp("Committed."));
				}
				else
				{
					await provider.RollbackAsync().ConfigureAwait(false);
					Output.WriteLine("dbshell:text.rolledback".LookUp("Rolled back."));
				}
			}
			catch(Exception ex)
			{
				Error.WriteLine((commit ? "dbshell:error.commit".LookUp("Commit failed: $message", ("message", ex.Message))
										: "dbshell:error.rollback".LookUp("Rollback failed: $message", ("message", ex.Message))));
			}
			return;
		}
	}


	/// <summary>Runs the interactive loop.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of failed scripts.</returns>
	private async Task<int> _RunInteractiveAsync(CancellationToken cancellationToken)
	{
		StatementCollector? collector = null;
		int rval = 0;

		while(!cancellationToken.IsCancellationRequested)
		{
			ISqlInterpreter? interpreter = Interpreter;
			if((interpreter is not null) && (collector?.Language != interpreter.Language)) { collector = new(interpreter.Language); }
			bool continuation = ((interpreter is not null) && (!collector!.IsEmpty));

			string? line = Input.ReadLine((interpreter is null) ? "rqsh> " : _GetPrompt(interpreter, continuation));
			if(line is null) { break; }

			if(!continuation)
			{
				string command = line.Trim();
				string prefix = _Prefix;

				if(string.Equals(command, prefix + "exit", StringComparison.OrdinalIgnoreCase) || string.Equals(command, prefix + "quit", StringComparison.OrdinalIgnoreCase) ||
				   string.Equals(command, "exit", StringComparison.OrdinalIgnoreCase) || string.Equals(command, "quit", StringComparison.OrdinalIgnoreCase))
				{
					break;
				}
				if(_IsCommand(command, "connect", out string arguments))
				{
					Input.AddHistory(command);
					if(!await _ExecuteConnectAsync(arguments, cancellationToken).ConfigureAwait(false)) { rval++; }
					continue;
				}
				if(_IsCommand(command, "transactions", out arguments) && _ExecuteTransactions(arguments))
				{
					Input.AddHistory(command);
					continue;
				}
				if((interpreter is not null) && _IsCommand(command, "run", out arguments))
				{
					Input.AddHistory(command);
					if(await _ExecuteRunAsync(interpreter, arguments, cancellationToken).ConfigureAwait(false) > 0) { rval++; }
					continue;
				}
				if(interpreter is null)
				{
					if(command.Length == 0) { continue; }
					if(_IsCommand(command, "help", out _))
					{
						_WriteShellHelp();
					}
					else
					{
						Error.WriteLine("dbshell:error.notconnected".LookUp("Not connected. Open a connection with $command.", ("command", prefix + "connect")));
						rval++;
					}
					continue;
				}
			}

			if(!collector!.Add(line)) { continue; }

			string script = collector.Take();
			if(interpreter!.Language.Split(script).Count == 0) { continue; }

			Input.AddHistory(script);
			if(await _ExecuteInteractiveAsync(interpreter, script, cancellationToken).ConfigureAwait(false) > 0) { rval++; }

			if(_IsCommand(script.Trim(), "help", out string help) && (help.Length == 0)) { _WriteShellHelp(); }
		}

		await _AskCommitAsync().ConfigureAwait(false);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the input.</summary>
	public IShellInput Input
	{
		get;
	}


	/// <summary>Gets the output for results.</summary>
	public TextWriter Output
	{
		get;
	}


	/// <summary>Gets the output for errors of the shell itself.</summary>
	public TextWriter Error
	{
		get;
	}


	/// <summary>Gets the history store, NULL if no history is kept.</summary>
	public SqlHistoryStore? HistoryStore
	{
		get;
	}


	/// <summary>Gets or sets if a spinner with the elapsed time is shown while a statement runs; only for a console whose output
	///          is not redirected.</summary>
	public bool ShowProgress
	{
		get; set;
	}


	/// <summary>Gets the interpreter of the open connection, NULL if there is no connection.</summary>
	public ISqlInterpreter? Interpreter
	{
		get; private set;
	}


	/// <summary>Gets the bind variables of the session; they stay when another connection is opened.</summary>
	public SqlBindVariables BindVariables
	{
		get;
	} = new();


	/// <summary>Gets the transaction log of the session; it stays when another connection is opened.</summary>
	public SqlTransactionLog TransactionLog
	{
		get;
	} = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Cancels the running execution.</summary>
	/// <returns>Returns TRUE if an execution has been cancelled, FALSE if nothing is running.</returns>
	public bool CancelRunning()
	{
		lock(_Lock)
		{
			if(_Running is null) { return false; }

			_Running.Cancel();
			return true;
		}
	}


	/// <summary>Executes a script and writes the results.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of errors.</returns>
	public async Task<int> ExecuteAsync(ISqlInterpreter interpreter, string script, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(interpreter);
		ArgumentNullException.ThrowIfNull(script);

		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		_ShellProgress? progress = (ShowProgress ? new _ShellProgress() : null);
		TextWriter output = ((progress is null) ? Output : new _ProgressWriter(Output, progress));
		TextResultWriter writer = new(output, new TextResultOptions() { EchoStatements = (interpreter.Language.Split(script).Count > 1) });

		lock(_Lock) { _Running = cts; }
		_Errors = 0;
		try
		{
			await writer.WriteAsync(_CountErrorsAsync(interpreter.ExecuteAsync(script, null, cts.Token), progress), cts.Token).ConfigureAwait(false);
		}
		catch(OperationCanceledException)
		{
			output.WriteLine("dbshell:error.cancelled".LookUp("Cancelled."));
			_Errors++;
		}
		catch(Exception ex)
		{
			output.WriteLine("databases:text.error".LookUp("Error") + ": " + ex.Message);
			_Errors++;
		}
		finally
		{
			progress?.Dispose();
			lock(_Lock) { _Running = null; }
		}

		await Output.FlushAsync(CancellationToken.None).ConfigureAwait(false);
		return _Errors;
	}


	/// <summary>Runs the session.</summary>
	/// <param name="options">Options.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the exit code.</returns>
	/// <remarks>Without a connection, the session runs only interactively, starting without a connection.</remarks>
	public async Task<int> RunAsync(ShellOptions options, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(options);

		_UseHistory = options.UseHistory;
		try
		{
			if(!options.HasConnection)
			{
				if((!Input.IsInteractive) || (options.Command is not null) || (options.ScriptFile is not null) || (options.InitFile is not null))
				{
					Error.WriteLine("dbshell:error.noconnection".LookUp("A connection file or --provider is required."));
					return 2;
				}

				Output.WriteLine("dbshell:text.notconnected".LookUp("Not connected. Open a connection with $command; type $help for help.", ("command", _DEFAULT_PREFIX + "connect"),
																("help", _DEFAULT_PREFIX + "help")));
				return ((await _RunInteractiveAsync(cancellationToken).ConfigureAwait(false) > 0) ? 1 : 0);
			}

			if(!await _ConnectAsync(options, cancellationToken).ConfigureAwait(false)) { return 2; }

			int errors = 0;
			if(options.InitFile is not null)
			{
				errors += await _ExecuteFileAsync(options.InitFile, cancellationToken).ConfigureAwait(false);
				_DeleteInitFile(options);
			}

			string? script = options.Command;
			if(options.ScriptFile is not null) { script = await File.ReadAllTextAsync(options.ScriptFile, cancellationToken).ConfigureAwait(false); }
			if((script is null) && (!Input.IsInteractive))
			{
				List<string> lines = new();
				for(string? i = Input.ReadLine(string.Empty); i is not null; i = Input.ReadLine(string.Empty)) { lines.Add(i); }
				script = string.Join('\n', lines);
			}

			if(script is not null)
			{
				errors += await ExecuteAsync(Interpreter!, script, cancellationToken).ConfigureAwait(false);
				return ((errors > 0) ? 1 : 0);
			}

			Output.WriteLine("dbshell:text.connected".LookUp("Connected to $name ($provider). Type /help for help.", ("name", _Provider!.Name), ("provider", _GetProviderName(_Provider))));
			return ((await _RunInteractiveAsync(cancellationToken).ConfigureAwait(false) + errors > 0) ? 1 : 0);
		}
		finally
		{
			_DeleteInitFile(options);
			await _DisconnectAsync().ConfigureAwait(false);
		}
	}
}
