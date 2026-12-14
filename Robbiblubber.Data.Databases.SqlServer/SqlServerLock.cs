namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;



/// <summary>This class holds a lock of a session of a SQL Server, as <see cref="SqlServerActivity"/> has read it from
///          <c>sys.dm_tran_locks</c>.</summary>
/// <remarks>The snapshot leaves out the shared locks on databases, which every session holds on its database.</remarks>
public sealed class SqlServerLock
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="session">Session ID.</param>
	private SqlServerLock(int session)
	{
		Session = session;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a lock from a row of the query of <see cref="SqlServerActivity"/>.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the lock.</returns>
	internal static SqlServerLock _FromRow(object?[] row)
	{
		return new((int) (SqlServerCatalog._Long(row[0]) ?? 0))
		{
			ResourceType = (SqlServerCatalog._String(row[1]) ?? string.Empty),
			Mode = (SqlServerCatalog._String(row[2]) ?? string.Empty),
			RequestStatus = (SqlServerCatalog._String(row[3]) ?? string.Empty),
			Database = SqlServerCatalog._String(row[4]),
			ObjectName = SqlServerCatalog._NullIfEmpty(SqlServerCatalog._String(row[5])),
			Description = (SqlServerCatalog._String(row[6])?.Trim() ?? string.Empty),
			EntityId = (SqlServerCatalog._Long(row[7]) ?? 0),
			WaitDuration = ((SqlServerCatalog._Long(row[8]) is long ms) ? TimeSpan.FromMilliseconds(Math.Max(0, ms)) : null),
			ResourceKey = (SqlServerCatalog._String(row[9]) ?? string.Empty)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the session ID of the session that holds or requests the lock.</summary>
	public int Session
	{
		get;
	}


	/// <summary>Gets the type of the resource, for example <c>OBJECT</c>, <c>PAGE</c>, <c>KEY</c>, <c>RID</c> or
	///          <c>DATABASE</c>.</summary>
	public string ResourceType
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the mode, for example <c>S</c>, <c>X</c>, <c>IX</c> or <c>Sch-M</c>.</summary>
	public string Mode
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the status of the request: <c>GRANT</c>, <c>WAIT</c>, <c>CONVERT</c>, <c>LOW_PRIORITY_CONVERT</c>,
	///          <c>LOW_PRIORITY_WAIT</c> or <c>ABORT_BLOCKERS</c>.</summary>
	public string RequestStatus
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets if the lock is held, not waited for.</summary>
	public bool Granted
	{
		get { return (RequestStatus == "GRANT"); }
	}


	/// <summary>Gets the database of the resource.</summary>
	public string? Database
	{
		get; private init;
	}


	/// <summary>Gets the table or other object of the resource, for example <c>dbo.orders</c>; NULL if it is not known, for
	///          example for rows and pages of other databases than the one of the connection.</summary>
	public string? ObjectName
	{
		get; private init;
	}


	/// <summary>Gets the description of the resource, for example the hash of a key or <c>1:280</c> for a page.</summary>
	public string Description
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the ID of the entity of the resource: the object ID for <c>OBJECT</c>, the HoBt ID for rows, keys and
	///          pages.</summary>
	public long EntityId
	{
		get; private init;
	}


	/// <summary>Gets how long the lock is waited for, NULL if it is held.</summary>
	public TimeSpan? WaitDuration
	{
		get; private init;
	}


	/// <summary>Gets the key of the resource: locks with the same key are on the same resource.</summary>
	public string ResourceKey
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets if another session waits for the resource of the lock while this one holds it.</summary>
	public bool IsBlocking
	{
		get; internal set;
	}


	/// <summary>Gets what the lock is held on as it is shown, for example <c>rqoon.dbo.orders</c> or
	///          <c>rqoon.dbo.orders (8194443284a0)</c>; the database and the description for resources without object.</summary>
	public string Target
	{
		get
		{
			string db = ((Database is null) ? string.Empty : (Database + "."));
			if(ObjectName is not null) { return db + ObjectName + ((Description.Length > 0) ? (" (" + Description + ")") : string.Empty); }
			if(ResourceType == "DATABASE") { return (Database ?? string.Empty); }
			return ((Database is null) ? string.Empty : (Database + " ")) + Description;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Session.ToString(CultureInfo.InvariantCulture) + " " + ResourceType + " " + Mode + (Granted ? string.Empty : (" (" + RequestStatus + ")")) + " " + Target;
	}
}
