namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Globalization;



/// <summary>This class implements the bulk insert for the MySQL family.</summary>
/// <remarks><para>The rows are sent in batches of 1,000 rows (by default), each batch with one <c>INSERT</c> statement with several
///          rows and parameters <c>?p0</c>, <c>?p1</c>, …, as MySqlConnector expects them; a statement has 65,535 parameters at
///          most.</para>
///          <para>A failed batch inserts none of its rows: MySQL and MariaDB undo the failed statement only, so in a transaction of
///          the caller the rows of the batches before stay inserted and the transaction goes on.</para></remarks>
public class MySqlBaseBulkInsert: SqlBulkInsert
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
	protected internal MySqlBaseBulkInsert(MySqlBaseInterpreter interpreter, string table, IReadOnlyList<SqlColumn> columns, SqlBulkOptions options, bool ownsTransaction):
		base(interpreter, table, columns, options, ownsTransaction)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlBulkInsert                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns 1,000.</remarks>
	protected override int _DefaultBatchSize
	{
		get { return 1000; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns 65,535, the limit of the protocol.</remarks>
	protected override int _MaxParameters
	{
		get { return 65535; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>?p</c> and the index; the prefix <c>?</c> does not touch user variables (<c>@name</c>).</remarks>
	protected override string _GetParameterName(int index)
	{
		return ("?p" + index.ToString(CultureInfo.InvariantCulture));
	}
}
