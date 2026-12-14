namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;



/// <summary>This class implements a connection for SSH tunnel tests: it only keeps its state and connection string.</summary>
public sealed class SshTestConnection: DbConnection
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>State.</summary>
	private ConnectionState _State = ConnectionState.Closed;

	/// <summary>Connection string.</summary>
	private string _ConnectionString;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="connectionString">Connection string.</param>
	public SshTestConnection(string connectionString)
	{
		_ConnectionString = connectionString;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Changes the state.</summary>
	/// <param name="state">New state.</param>
	private void _SetState(ConnectionState state)
	{
		ConnectionState old = _State;
		if(old == state) { return; }

		_State = state;
		OnStateChange(new(old, state));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets a function that returns an exception to throw on opening, NULL to open.</summary>
	public static Func<SshTestConnection, Exception?>? OpenError
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbConnection                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	[AllowNull]
	public override string ConnectionString
	{
		get { return _ConnectionString; }
		set { _ConnectionString = (value ?? string.Empty); }
	}


	/// <inheritdoc/>
	public override string Database
	{
		get { return string.Empty; }
	}


	/// <inheritdoc/>
	public override string DataSource
	{
		get { return string.Empty; }
	}


	/// <inheritdoc/>
	public override string ServerVersion
	{
		get { return "1.0"; }
	}


	/// <inheritdoc/>
	public override ConnectionState State
	{
		get { return _State; }
	}


	/// <inheritdoc/>
	public override void ChangeDatabase(string databaseName)
	{}


	/// <inheritdoc/>
	public override void Close()
	{
		_SetState(ConnectionState.Closed);
	}


	/// <inheritdoc/>
	public override void Open()
	{
		if(OpenError?.Invoke(this) is Exception ex) { throw ex; }
		_SetState(ConnectionState.Open);
	}


	/// <inheritdoc/>
	protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
	{
		throw new NotSupportedException();
	}


	/// <inheritdoc/>
	protected override DbCommand CreateDbCommand()
	{
		throw new NotSupportedException();
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { Close(); }
		base.Dispose(disposing);
	}
}
