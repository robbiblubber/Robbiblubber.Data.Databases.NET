namespace Robbiblubber.Data.Databases.SqlServer;

using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

using Microsoft.Data.SqlClient;



/// <summary>This class wraps a SqlClient command of the interpreter: its readers read values that have no fitting .NET type
///          (see <see cref="_SqlServerDataReader"/>).</summary>
internal sealed class _SqlServerCommand: DbCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal members                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Wrapped command.</summary>
	internal readonly SqlCommand _Inner;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="command">Wrapped command.</param>
	public _SqlServerCommand(SqlCommand command)
	{
		_Inner = command;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbCommand                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	[AllowNull]
	public override string CommandText
	{
		get { return _Inner.CommandText; }
		set { _Inner.CommandText = value; }
	}


	/// <inheritdoc/>
	public override int CommandTimeout
	{
		get { return _Inner.CommandTimeout; }
		set { _Inner.CommandTimeout = value; }
	}


	/// <inheritdoc/>
	public override CommandType CommandType
	{
		get { return _Inner.CommandType; }
		set { _Inner.CommandType = value; }
	}


	/// <inheritdoc/>
	public override bool DesignTimeVisible
	{
		get { return _Inner.DesignTimeVisible; }
		set { _Inner.DesignTimeVisible = value; }
	}


	/// <inheritdoc/>
	public override UpdateRowSource UpdatedRowSource
	{
		get { return _Inner.UpdatedRowSource; }
		set { _Inner.UpdatedRowSource = value; }
	}


	/// <inheritdoc/>
	protected override DbConnection? DbConnection
	{
		get { return _Inner.Connection; }
		set { _Inner.Connection = (SqlConnection?) value; }
	}


	/// <inheritdoc/>
	protected override DbParameterCollection DbParameterCollection
	{
		get { return _Inner.Parameters; }
	}


	/// <inheritdoc/>
	protected override DbTransaction? DbTransaction
	{
		get { return _Inner.Transaction; }
		set { _Inner.Transaction = (SqlTransaction?) value; }
	}


	/// <inheritdoc/>
	public override void Cancel()
	{
		_Inner.Cancel();
	}


	/// <inheritdoc/>
	public override int ExecuteNonQuery()
	{
		return _Inner.ExecuteNonQuery();
	}


	/// <inheritdoc/>
	public override object? ExecuteScalar()
	{
		return _Inner.ExecuteScalar();
	}


	/// <inheritdoc/>
	public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
	{
		return _Inner.ExecuteNonQueryAsync(cancellationToken);
	}


	/// <inheritdoc/>
	public override Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken)
	{
		return _Inner.ExecuteScalarAsync(cancellationToken);
	}


	/// <inheritdoc/>
	public override void Prepare()
	{
		_Inner.Prepare();
	}


	/// <inheritdoc/>
	protected override DbParameter CreateDbParameter()
	{
		return _Inner.CreateParameter();
	}


	/// <inheritdoc/>
	protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
	{
		return new _SqlServerDataReader(_Inner.ExecuteReader(behavior));
	}


	/// <inheritdoc/>
	protected override async Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken)
	{
		return new _SqlServerDataReader((SqlDataReader) await _Inner.ExecuteReaderAsync(behavior, cancellationToken).ConfigureAwait(false));
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { _Inner.Dispose(); }
		base.Dispose(disposing);
	}


	/// <inheritdoc/>
	public override ValueTask DisposeAsync()
	{
		_Inner.Dispose();
		return base.DisposeAsync();
	}
}
