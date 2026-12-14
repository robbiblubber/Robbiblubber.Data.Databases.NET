namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class describes a problem that a check of an SQLite database has found (<see cref="SqliteDatabaseItem.CheckAsync"/>).</summary>
public sealed class SqliteCheckIssue
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="type">Check that has found the problem.</param>
	/// <param name="table">Table, NULL if the check does not name it.</param>
	/// <param name="rowId">Row identifier of the row, NULL if the check does not name a row.</param>
	/// <param name="message">Message.</param>
	public SqliteCheckIssue(SqliteCheckType type, string? table, long? rowId, string message)
	{
		Type = type;
		Table = table;
		RowId = rowId;
		Message = message;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the check that has found the problem.</summary>
	public SqliteCheckType Type
	{
		get;
	}


	/// <summary>Gets the table, NULL if the check does not name it.</summary>
	/// <remarks>Integrity and quick checks name the table only if they have checked a single table.</remarks>
	public string? Table
	{
		get;
	}


	/// <summary>Gets the row identifier (<c>rowid</c>) of the row, NULL if the check does not name a row, for example for rows of
	///          WITHOUT ROWID tables.</summary>
	public long? RowId
	{
		get;
	}


	/// <summary>Gets the message: the message of SQLite for integrity and quick checks, a description of the foreign key for foreign
	///          key checks.</summary>
	public string Message
	{
		get;
	}
}
