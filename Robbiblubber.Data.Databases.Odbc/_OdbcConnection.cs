namespace Robbiblubber.Data.Databases.Odbc;

using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Diagnostics.CodeAnalysis;



/// <summary>This class wraps an ODBC connection, so that it can be used asynchronously.</summary>
/// <remarks><para>The .NET driver for ODBC implements the asynchronous methods synchronously. The wrapper runs opening, the commands
///          (<see cref="_OdbcCommand"/>), reading rows (<see cref="_OdbcDataReader"/>) and ending transactions
///          (<see cref="_OdbcTransaction"/>) on the thread pool; cancellation tokens cancel the running command.</para>
///          <para>Commands of the wrapper accept named parameters and pass them to the driver as positional markers.</para></remarks>
internal sealed class _OdbcConnection: DbConnection, IDbConnectionCapabilities, IDbConnectionMessages
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="connection">Wrapped connection.</param>
	/// <param name="language">Function that returns the language the command texts are analyzed with.</param>
	/// <param name="commandTimeout">Default command timeout in seconds, 0 for no limit.</param>
	public _OdbcConnection(OdbcConnection connection, Func<ISqlLanguage> language, int commandTimeout)
	{
		_Inner = connection;
		_Language = language;
		_CommandTimeout = commandTimeout;
		_Inner.StateChange += _Inner_StateChange;
		_Inner.InfoMessage += _Inner_InfoMessage;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the wrapped connection.</summary>
	internal OdbcConnection _Inner
	{
		get;
	}


	/// <summary>Gets the function that returns the language.</summary>
	internal Func<ISqlLanguage> _Language
	{
		get;
	}


	/// <summary>Gets the default command timeout in seconds.</summary>
	internal int _CommandTimeout
	{
		get;
	}


	/// <summary>Gets or sets the open transaction, NULL for none.</summary>
	/// <remarks>Commands without transaction run in it (see <see cref="_OdbcCommand"/>), as with the native drivers; the ODBC
	///          driver of .NET rejects them otherwise.</remarks>
	internal _OdbcTransaction? _Current
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbConnectionCapabilities                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>ODBC does not say whether a driver accepts several statements in one command, and the MariaDB and MySQL drivers
	///          reject them by default; so the wrapper reports FALSE.</remarks>
	public bool SupportsMultipleStatements
	{
		get { return false; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbConnectionMessages                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Raised for each message of <see cref="OdbcConnection.InfoMessage"/>; a message the driver repeats in one event is
	///          raised once.</remarks>
	public event EventHandler<DbConnectionMessageEventArgs>? MessageReceived;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the InfoMessage event of the wrapped connection.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Inner_InfoMessage(object sender, OdbcInfoMessageEventArgs e)
	{
		EventHandler<DbConnectionMessageEventArgs>? handler = MessageReceived;
		if(handler is null) { return; }

		HashSet<string> seen = [];
		foreach(OdbcError i in e.Errors)
		{
			string text = (i.Message ?? string.Empty).Trim();
			if((text.Length > 0) && seen.Add(text)) { handler(this, new DbConnectionMessageEventArgs(i.SQLState, text)); }
		}
	}


	/// <summary>Handles the StateChange event of the wrapped connection.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Inner_StateChange(object sender, StateChangeEventArgs e)
	{
		OnStateChange(e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbConnection                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	[AllowNull]
	public override string ConnectionString
	{
		get { return _Inner.ConnectionString; }
		set { _Inner.ConnectionString = value; }
	}


	/// <inheritdoc/>
	public override int ConnectionTimeout
	{
		get { return _Inner.ConnectionTimeout; }
	}


	/// <inheritdoc/>
	public override string Database
	{
		get { return _Inner.Database; }
	}


	/// <inheritdoc/>
	public override string DataSource
	{
		get { return _Inner.DataSource; }
	}


	/// <inheritdoc/>
	public override string ServerVersion
	{
		get { return _Inner.ServerVersion; }
	}


	/// <inheritdoc/>
	public override ConnectionState State
	{
		get { return _Inner.State; }
	}


	/// <inheritdoc/>
	public override void ChangeDatabase(string databaseName)
	{
		_Inner.ChangeDatabase(databaseName);
	}


	/// <inheritdoc/>
	/// <remarks>Errors of the driver are thrown as a <see cref="DbException"/> that shows each message once and has the SQL
	///          state.</remarks>
	public override void Open()
	{
		try
		{
			_Inner.Open();
		}
		catch(OdbcException ex) { throw new _OdbcException(ex); }
	}


	/// <inheritdoc/>
	/// <remarks>The driver cannot cancel opening; the token is only checked before, opening ends at the latest after the
	///          connection timeout. Errors are thrown as by <see cref="Open"/>.</remarks>
	public override Task OpenAsync(CancellationToken cancellationToken)
	{
		return Task.Run(Open, cancellationToken);
	}


	/// <inheritdoc/>
	public override void Close()
	{
		_Inner.Close();
	}


	/// <inheritdoc/>
	public override DataTable GetSchema()
	{
		return _Inner.GetSchema();
	}


	/// <inheritdoc/>
	public override DataTable GetSchema(string collectionName)
	{
		return _Inner.GetSchema(collectionName);
	}


	/// <inheritdoc/>
	public override DataTable GetSchema(string collectionName, string?[] restrictionValues)
	{
		return _Inner.GetSchema(collectionName, restrictionValues);
	}


	/// <inheritdoc/>
	protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
	{
		_OdbcTransaction rval = new(this, _Inner.BeginTransaction(isolationLevel));
		_Current = rval;
		return rval;
	}


	/// <inheritdoc/>
	protected override async ValueTask<DbTransaction> BeginDbTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken)
	{
		return await Task.Run(() => BeginDbTransaction(isolationLevel), cancellationToken).ConfigureAwait(false);
	}


	/// <inheritdoc/>
	protected override DbCommand CreateDbCommand()
	{
		return new _OdbcCommand(this, _Inner.CreateCommand());
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			_Inner.StateChange -= _Inner_StateChange;
			_Inner.InfoMessage -= _Inner_InfoMessage;
			_Inner.Dispose();
		}
		base.Dispose(disposing);
	}


	/// <inheritdoc/>
	public override async ValueTask DisposeAsync()
	{
		await Task.Run(() => Dispose(true)).ConfigureAwait(false);
		GC.SuppressFinalize(this);
	}
}
