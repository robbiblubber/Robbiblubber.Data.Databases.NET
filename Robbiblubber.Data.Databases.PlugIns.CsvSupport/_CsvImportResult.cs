namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;



/// <summary>This class receives the state of a CSV import, also when it fails, for any thread.</summary>
internal sealed class _CsvImportResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of rows inserted.</summary>
	private long _RowsValue = 0;

	/// <summary>Number of rows committed.</summary>
	private long _CommittedValue = 0;

	/// <summary>Bulk insert whose transaction is open, NULL if there is none.</summary>
	private volatile ISqlBulkInsert? _PendingValue = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the number of rows that have been inserted.</summary>
	internal long _Rows
	{
		get { return Interlocked.Read(ref _RowsValue); }
		set { Interlocked.Exchange(ref _RowsValue, value); }
	}


	/// <summary>Gets or sets the number of rows that have been committed and stay imported if the import fails.</summary>
	internal long _Committed
	{
		get { return Interlocked.Read(ref _CommittedValue); }
		set { Interlocked.Exchange(ref _CommittedValue, value); }
	}


	/// <summary>Gets or sets the bulk insert of an import with explicit commit: its rows have been sent and its transaction is
	///          open. The receiver completes it to commit or disposes it to roll back. NULL if there is none.</summary>
	internal ISqlBulkInsert? _Pending
	{
		get { return _PendingValue; }
		set { _PendingValue = value; }
	}
}
