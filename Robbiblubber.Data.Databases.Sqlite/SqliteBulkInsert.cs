namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class implements the bulk insert for SQLite.</summary>
/// <remarks>SQLite runs in the process, so a statement costs no round trip: one prepared statement per row in one transaction is
///          as fast as statements with several rows, and an error names the row exactly. The default batch size is therefore 1;
///          larger batches given in the options are allowed up to the parameter limit of SQLite (32,766).</remarks>
public class SqliteBulkInsert: SqlBulkInsert
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="table">Qualified name of the table.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="options">Options.</param>
	/// <param name="ownsTransaction">Determines if the bulk insert has begun the transaction itself.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	protected internal SqliteBulkInsert(SqliteInterpreter interpreter, string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction):
		base(interpreter, table, columns, options, ownsTransaction)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlBulkInsert                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns 1.</remarks>
	protected override int _DefaultBatchSize
	{
		get { return 1; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns 32,766, the limit of SQLite since version 3.32.</remarks>
	protected override int _MaxParameters
	{
		get { return 32766; }
	}
}
