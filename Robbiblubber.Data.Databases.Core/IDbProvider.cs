namespace Robbiblubber.Data.Databases;

using System.Data;
using System.Data.Common;

using Robbiblubber.Spellbook;



/// <summary>Classes that implement this interface provide database-specific access to one database: configuration, the connection
///          with its current transaction, and the catalog.</summary>
/// <remarks><para>A provider is a concrete, DBMS-specific instance. Its configuration consists of public properties that are
///          serialized with <see cref="Ddn"/>; runtime members such as <see cref="Connection"/> are not serialized. Settings that
///          contain secrets are marked with <see cref="DbSecretAttribute"/> and only saved if <see cref="SaveSecrets"/> is set.</para>
///          <para>Each connection window works with its own instance (see <see cref="Clone"/>), so every window has its own
///          connection and transaction. The catalog uses a separate connection (see <see cref="OpenConnectionAsync"/>) and never
///          blocks the main connection.</para>
///          <para>Implementations derive from <see cref="DbProviderBase"/> and are registered with a
///          <see cref="DbProviderDescriptor"/>.</para>
///          <para>Events can be raised on any thread; user interfaces have to marshal them to their own thread.</para></remarks>
public interface IDbProvider: IConnectionItem, IAsyncDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when <see cref="State"/> has changed.</summary>
	public event EventHandler<DbProviderStateEventArgs>? StateChanged;


	/// <summary>Occurs when a transaction has been begun, committed or rolled back.</summary>
	public event EventHandler<DbTransactionEventArgs>? TransactionChanged;


	/// <summary>Occurs when the server sends a message on the main connection outside a statement, for example a PostgreSQL
	///          notification of <c>LISTEN</c> that arrives while the connection is idle.</summary>
	/// <remarks>Messages that arrive while a statement is executed are results of the statement (<see cref="SqlMessage"/>).</remarks>
	public event EventHandler<DbMessageEventArgs>? MessageReceived;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the descriptor of the provider type.</summary>
	public DbProviderDescriptor Descriptor { get; }


	/// <summary>Gets or sets the name of the connection.</summary>
	public new string Name { get; set; }


	/// <summary>Gets the unique identifier of the connection.</summary>
	/// <remarks>The identifier is created once with <see cref="StringOp.Unique"/>, saved with the configuration and kept when the
	///          connection is renamed or its file is moved. It identifies data that belongs to the connection, such as its
	///          history.</remarks>
	public string Id { get; }


	/// <summary>Gets or sets a complete connection string that is used instead of the single settings.</summary>
	/// <remarks>Empty to use the single settings. Without <see cref="SaveSecrets"/>, passwords are removed from it when it is
	///          saved.</remarks>
	public string EnhancedConnectionString { get; set; }


	/// <summary>Gets the connection string used to connect: <see cref="EnhancedConnectionString"/> if it is set, otherwise
	///          the connection string built from the single settings.</summary>
	public string ConnectionString { get; }


	/// <summary>Gets or sets if settings marked with <see cref="DbSecretAttribute"/> are saved.</summary>
	public bool SaveSecrets { get; set; }


	/// <summary>Gets or sets how the statement history of the connection is kept.</summary>
	public DbHistoryMode HistoryMode { get; set; }


	/// <summary>Gets the connection state.</summary>
	public DbProviderState State { get; }


	/// <summary>Gets the connection held by this provider.</summary>
	/// <exception cref="InvalidOperationException">Thrown when the provider is not open.</exception>
	public DbConnection Connection { get; }


	/// <summary>Gets the current transaction, NULL if no transaction is active.</summary>
	public DbTransaction? Transaction { get; }


	/// <summary>Gets the current schema of the main connection (<see cref="Connection"/>), the schema in which unqualified names
	///          are created; NULL if the provider does not know it or is not open.</summary>
	/// <remarks>Providers that know it keep it up to date when statements change it, for example PostgreSQL after
	///          <c>SET search_path</c>.</remarks>
	public string? CurrentSchema { get; }


	/// <summary>Gets the catalog of the database.</summary>
	public ICatalog Catalog { get; }


	/// <summary>Gets the SQL language of the connection.</summary>
	/// <remarks>Usually the language of the provider type (<see cref="DbProviderDescriptor.Language"/>). Providers that do not know
	///          the DBMS before they connect, such as ODBC, return a language that fits the connected database. The language is
	///          available without a connection; the editor uses it before the provider is opened.</remarks>
	public ISqlLanguage Language { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens the connection.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection is open.</returns>
	public Task OpenAsync(CancellationToken cancellationToken = default);


	/// <summary>Closes the connection; an active transaction is rolled back and the catalog connection is closed.</summary>
	/// <returns>Returns a task that completes when the connection is closed.</returns>
	public Task CloseAsync();


	/// <summary>Opens an additional connection with the configuration of this provider.</summary>
	/// <remarks><para>The connection is independent of <see cref="Connection"/>: it never takes part in <see cref="Transaction"/>
	///          and is not affected by a long running statement or a failed transaction on the main connection.</para>
	///          <para>It is used for work that must not block the main connection: loading the catalog, background tasks such as
	///          exports or row counts, and cancelling statements where the DBMS needs a second connection.</para>
	///          <para>The caller owns the connection and disposes it.</para></remarks>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the open connection.</returns>
	public Task<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);


	/// <summary>Tests the configuration with a separate connection.</summary>
	/// <remarks>The connection held by the provider is not affected.</remarks>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the test has succeeded; a failed test throws the exception of the driver.</returns>
	public Task TestAsync(CancellationToken cancellationToken = default);


	/// <summary>Begins a transaction on the connection.</summary>
	/// <param name="isolationLevel">Isolation level, NULL for the default of the database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the transaction.</returns>
	/// <exception cref="InvalidOperationException">Thrown when a transaction is already active.</exception>
	public Task<DbTransaction> BeginTransactionAsync(IsolationLevel? isolationLevel = null, CancellationToken cancellationToken = default);


	/// <summary>Commits the current transaction.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the transaction has been committed.</returns>
	/// <exception cref="InvalidOperationException">Thrown when no transaction is active.</exception>
	public Task CommitAsync(CancellationToken cancellationToken = default);


	/// <summary>Rolls back the current transaction.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the transaction has been rolled back.</returns>
	/// <exception cref="InvalidOperationException">Thrown when no transaction is active.</exception>
	public Task RollbackAsync(CancellationToken cancellationToken = default);


	/// <summary>Creates an interpreter for this provider.</summary>
	/// <remarks>Every connection window and every shell session has its own interpreter. Usually the interpreter of the provider
	///          type (<see cref="DbProviderDescriptor.CreateInterpreter"/>).</remarks>
	/// <returns>Returns the interpreter.</returns>
	public ISqlInterpreter CreateInterpreter();


	/// <summary>Gets if the provider signs in with a user name and a password that a user interface can ask for.</summary>
	/// <remarks>FALSE for providers without sign-in and for other kinds of authentication, such as tokens.</remarks>
	public bool SupportsCredentials { get; }


	/// <summary>Gets the user name of the connection string, to fill in a sign-in dialog.</summary>
	/// <returns>Returns the user name, an empty string if none is set or the provider does not support credentials.</returns>
	public string GetUserName();


	/// <summary>Gets if an exception thrown while opening means that signing in with the user name and the password failed.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns TRUE if asking for other credentials can help, otherwise returns FALSE.</returns>
	public bool IsAuthenticationError(Exception exception);


	/// <summary>Sets the user name and the password for this session.</summary>
	/// <remarks><para>The credentials replace the user name and the password of the connection string for every provider with the
	///          same <see cref="Id"/>, such as the clones of the tabs of a window, as long as the configuration is not changed.
	///          They are kept in memory only and never saved.</para>
	///          <para>An empty password removes the configured one; with ODBC, it is passed as empty value, so it also replaces a
	///          password of the data source.</para></remarks>
	/// <param name="userName">User name; empty to keep the user name of the configuration.</param>
	/// <param name="password">Password.</param>
	/// <exception cref="NotSupportedException">Thrown when the provider does not support credentials.</exception>
	public void SetCredentials(string userName, string password);


	/// <summary>Removes the credentials set with <see cref="SetCredentials"/> for this session.</summary>
	public void ClearCredentials();


	/// <summary>Creates a new, closed provider with the same configuration.</summary>
	/// <remarks>A clone for a new window of the same connection keeps the identifier; a copy that becomes a connection of its own
	///          gets a new one.</remarks>
	/// <param name="newId">Determines if the new provider gets a new <see cref="Id"/>.</param>
	/// <returns>Returns the new provider.</returns>
	public IDbProvider Clone(bool newId = false);


	/// <summary>Saves the configuration.</summary>
	/// <param name="target">Target element.</param>
	public void Save(DdnElement target);


	/// <summary>Loads the configuration.</summary>
	/// <param name="source">Source element.</param>
	public void Load(DdnElement source);


	/// <summary>Gets if a setting applies to the current values of the other settings.</summary>
	/// <remarks>Settings that do not apply are hidden by the connection dialog, are not required, are not validated and are not
	///          saved by <see cref="Save"/>; <see cref="Clone"/> keeps them.</remarks>
	/// <param name="setting">Setting of <see cref="DbProviderDescriptor.Settings"/>.</param>
	/// <returns>Returns TRUE if the setting applies, otherwise returns FALSE.</returns>
	public bool IsApplicable(DbProviderSetting setting);


	/// <summary>Checks the settings.</summary>
	/// <remarks>Opening fails with <see cref="DbSettingsException"/> if an error concerns a setting of the connection
	///          (<see cref="DbProviderSetting.IsConnectionSetting"/>) or the settings as a whole.</remarks>
	/// <returns>Returns the issues found, empty if the settings are fine.</returns>
	public IReadOnlyList<DbSettingIssue> ValidateSettings();
}
