namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Globalization;



/// <summary>This class holds a lock of a session, as <see cref="PostgreSqlActivity"/> has read it from <c>pg_locks</c>.</summary>
public sealed class PostgreSqlLock
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="pid">Process ID of the session.</param>
	private PostgreSqlLock(int pid)
	{
		Pid = pid;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a lock from a row of the query of <see cref="PostgreSqlActivity"/>.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the lock.</returns>
	internal static PostgreSqlLock _FromRow(object?[] row)
	{
		PostgreSqlLock rval = new((int) PostgreSqlCatalog._Long(row[0]))
		{
			LockType = PostgreSqlCatalog._String(row[1]) ?? string.Empty,
			Mode = PostgreSqlCatalog._String(row[2]) ?? string.Empty,
			Granted = PostgreSqlCatalog._Bool(row[3]),
			Database = PostgreSqlCatalog._String(row[4]),
			Relation = PostgreSqlCatalog._String(row[5])
		};

		string? page = PostgreSqlCatalog._String(row[6]), tuple = PostgreSqlCatalog._String(row[7]);
		rval.Target = rval.LockType switch
		{
			"relation" => (rval.Relation ?? string.Empty),
			"page" => (rval.Relation + " (page " + page + ")"),
			"tuple" => (rval.Relation + " (" + page + "," + tuple + ")"),
			"extend" => (rval.Relation ?? string.Empty),
			"virtualxid" => (PostgreSqlCatalog._String(row[8]) ?? string.Empty),
			"transactionid" => (PostgreSqlCatalog._String(row[9]) ?? string.Empty),
			"advisory" => _Advisory(row),
			_ => string.Join(":", new[] { row[10], row[11], row[12] }.Where(m => m is not null).Select(m => Convert.ToString(m, CultureInfo.InvariantCulture)))
		};
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of an advisory lock.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the key: one number for <c>pg_advisory_lock(bigint)</c>, two for <c>pg_advisory_lock(int, int)</c>.</returns>
	private static string _Advisory(object?[] row)
	{
		long classid = PostgreSqlCatalog._Long(row[10]), objid = PostgreSqlCatalog._Long(row[11]);
		if(PostgreSqlCatalog._Long(row[12]) == 1) { return ((classid << 32) | objid).ToString(CultureInfo.InvariantCulture); }
		return ((int) classid).ToString(CultureInfo.InvariantCulture) + ", " + ((int) objid).ToString(CultureInfo.InvariantCulture);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the process ID of the session.</summary>
	public int Pid
	{
		get;
	}


	/// <summary>Gets the type of the locked object: <c>relation</c>, <c>transactionid</c>, <c>virtualxid</c>, <c>tuple</c>,
	///          <c>advisory</c> and others.</summary>
	public string LockType
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the mode, for example <c>RowExclusiveLock</c>.</summary>
	public string Mode
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets if the lock is held; FALSE if the session waits for it.</summary>
	public bool Granted
	{
		get; private init;
	}


	/// <summary>Gets the database of the locked object, NULL for shared objects and transactions.</summary>
	public string? Database
	{
		get; private init;
	}


	/// <summary>Gets the qualified name of the locked table, index or sequence (its OID if it is in another database); NULL if
	///          the lock is not on a relation.</summary>
	public string? Relation
	{
		get; private init;
	}


	/// <summary>Gets the locked object as it is shown: the relation (with page and row for page and tuple locks), the transaction
	///          ID or the key of an advisory lock.</summary>
	public string Target
	{
		get; private set;
	} = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return (Pid.ToString(CultureInfo.InvariantCulture) + " " + LockType + " " + Target + " " + Mode + (Granted ? string.Empty : " (waiting)"));
	}
}
