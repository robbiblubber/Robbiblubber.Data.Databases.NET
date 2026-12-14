namespace Robbiblubber.Data.Databases;

using System.Data.Common;



/// <summary>This class holds what a generic provider knows about a connection when recognizers (<see cref="IDbRecognizer"/>) are
///          asked.</summary>
/// <remarks>The connection is open and belongs to the generic provider; recognizers must not close it or change its session.</remarks>
public sealed class DbRecognitionContext
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="connection">Open connection.</param>
	/// <param name="dbmsName">Name of the DBMS as the driver reports it, NULL if not known.</param>
	/// <param name="dbmsVersion">Version of the DBMS as the driver reports it, NULL if not known.</param>
	/// <param name="driverName">Name of the driver, NULL if not known.</param>
	/// <exception cref="ArgumentNullException">Thrown when the connection is NULL.</exception>
	public DbRecognitionContext(DbConnection connection, string? dbmsName, string? dbmsVersion, string? driverName)
	{
		ArgumentNullException.ThrowIfNull(connection);

		Connection = connection;
		DbmsName = dbmsName;
		DbmsVersion = dbmsVersion;
		DriverName = driverName;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the open connection.</summary>
	public DbConnection Connection
	{
		get;
	}


	/// <summary>Gets the name of the DBMS as the driver reports it, NULL if not known.</summary>
	public string? DbmsName
	{
		get;
	}


	/// <summary>Gets the version of the DBMS as the driver reports it, NULL if not known.</summary>
	public string? DbmsVersion
	{
		get;
	}


	/// <summary>Gets the name of the driver, NULL if not known.</summary>
	public string? DriverName
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Runs a query and returns the first value of the first row as text.</summary>
	/// <remarks>Errors are swallowed, so recognizers can try statements that other databases do not know. Cancellation is
	///          passed on.</remarks>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the value, NULL if the query has failed, returned no row or NULL.</returns>
	public async Task<string?> QueryAsync(string sql, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(sql);

		try
		{
			await using DbCommand cmd = Connection.CreateCommand();
			cmd.CommandText = sql;

			object? rval = await cmd.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
			return (((rval is null) || (rval is DBNull)) ? null : Convert.ToString(rval));
		}
		catch(OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
		catch(Exception) { return null; }
	}
}
