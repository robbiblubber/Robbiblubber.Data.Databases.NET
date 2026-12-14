namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;



/// <summary>This class describes an operation or connection of a MongoDB server, as <c>$currentOp</c> reads it.</summary>
/// <remarks>On a <c>mongos</c>, the operations of the shards are read; their IDs are strings with the shard
///          (<c>sh1:62485</c>).</remarks>
public sealed class MongoDbOperation
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Fields of commands that the driver adds and that are left out of <see cref="Command"/>.</summary>
	private static readonly string[] _DriverFields = ["lsid", "$clusterTime", "$db", "$readPreference", "txnNumber", "autocommit", "startTransaction"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="document">Document of <c>$currentOp</c>.</param>
	internal MongoDbOperation(BsonDocument document)
	{
		Document = document;
		Opid = ((document.TryGetValue("opid", out BsonValue opid) && (opid.IsNumeric || opid.IsString)) ? opid : null);
		Type = (MongoDbCatalog._String(document, "type") ?? "op");
		IsActive = _MongoDbDefinitions._Bool(document, "active");
		Shard = MongoDbCatalog._String(document, "shard");
		Host = MongoDbCatalog._String(document, "host");
		Description = MongoDbCatalog._String(document, "desc");
		ConnectionId = MongoDbCatalog._Long(document, "connectionId");
		Client = (MongoDbCatalog._String(document, "client") ?? MongoDbCatalog._String(document, "client_s"));
		AppName = MongoDbCatalog._String(document, "appName");
		Operation = MongoDbCatalog._String(document, "op");
		Namespace = MongoDbCatalog._String(document, "ns");
		PlanSummary = MongoDbCatalog._String(document, "planSummary");
		IsWaitingForLock = _MongoDbDefinitions._Bool(document, "waitingForLock");
		IsKillPending = _MongoDbDefinitions._Bool(document, "killPending");

		if(MongoDbCatalog._Long(document, "microsecs_running") is long micros) { Duration = TimeSpan.FromTicks(micros * 10); }
		if(MongoDbCatalog._Long(MongoDbCatalog._Document(document, "transaction"), "timeOpenMicros") is long open) { TransactionDuration = TimeSpan.FromTicks(open * 10); }

		if(document.TryGetValue("effectiveUsers", out BsonValue users) && users.IsBsonArray)
		{
			User = string.Join(", ", users.AsBsonArray.OfType<BsonDocument>().Select(m => MongoDbCatalog._String(m, "user") + "@" + MongoDbCatalog._String(m, "db")));
		}
		if(MongoDbCatalog._Document(document, "command") is BsonDocument command)
		{
			BsonDocument c = command.DeepClone().AsBsonDocument;
			foreach(string i in _DriverFields) { c.Remove(i); }
			if(c.ElementCount > 0) { Command = _MongoDbShellWriter.Write(c); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the document of <c>$currentOp</c>.</summary>
	public BsonDocument Document
	{
		get;
	}


	/// <summary>Gets the operation ID: a number, or a string with the shard on a <c>mongos</c>; NULL for idle connections.</summary>
	public BsonValue? Opid
	{
		get;
	}


	/// <summary>Gets the operation ID as a text, empty if there is none.</summary>
	public string OpidText
	{
		get { return ((Opid is null) ? string.Empty : (Opid.IsString ? Opid.AsString : Opid.ToString()!)); }
	}


	/// <summary>Gets the type: <c>op</c>, <c>idleSession</c>, <c>idleCursor</c> or <c>transaction</c>.</summary>
	public string Type
	{
		get;
	}


	/// <summary>Gets if the operation is running.</summary>
	public bool IsActive
	{
		get;
	}


	/// <summary>Gets the shard of the operation, NULL if the server is no <c>mongos</c>.</summary>
	public string? Shard
	{
		get;
	}


	/// <summary>Gets the host that runs the operation.</summary>
	public string? Host
	{
		get;
	}


	/// <summary>Gets the description: the connection (<c>conn12</c>) or the internal thread.</summary>
	public string? Description
	{
		get;
	}


	/// <summary>Gets the ID of the connection, NULL for internal operations.</summary>
	public long? ConnectionId
	{
		get;
	}


	/// <summary>Gets the address of the client.</summary>
	public string? Client
	{
		get;
	}


	/// <summary>Gets the name of the application of the client.</summary>
	public string? AppName
	{
		get;
	}


	/// <summary>Gets the users of the operation, as <c>user@db</c>; NULL if the server has no authentication.</summary>
	public string? User
	{
		get;
	}


	/// <summary>Gets the type of the operation: <c>command</c>, <c>query</c>, <c>insert</c>, <c>update</c>, <c>remove</c>,
	///          <c>getmore</c> or <c>none</c>.</summary>
	public string? Operation
	{
		get;
	}


	/// <summary>Gets the namespace (<c>db.collection</c>).</summary>
	public string? Namespace
	{
		get;
	}


	/// <summary>Gets the database of the namespace, NULL if there is none.</summary>
	public string? Database
	{
		get
		{
			if(string.IsNullOrEmpty(Namespace)) { return null; }

			int n = Namespace.IndexOf('.');
			return ((n < 0) ? Namespace : Namespace[..n]);
		}
	}


	/// <summary>Gets how long the operation has been running, NULL if it is not running.</summary>
	public TimeSpan? Duration
	{
		get;
	}


	/// <summary>Gets how long the transaction of the operation has been open, NULL if there is none.</summary>
	public TimeSpan? TransactionDuration
	{
		get;
	}


	/// <summary>Gets the command in the shell syntax, without the fields that the driver adds; NULL if there is none.</summary>
	public string? Command
	{
		get;
	}


	/// <summary>Gets the statement that runs the command again (<c>db.getSiblingDB("shop").runCommand(…)</c>), NULL if there is no
	///          command.</summary>
	public string? CommandStatement
	{
		get { return ((Command is null) ? null : (_MongoDbDefinitions._Database(Database ?? "admin") + ".runCommand(" + Command + ")")); }
	}


	/// <summary>Gets the summary of the plan (<c>COLLSCAN</c>, <c>IXSCAN { a: 1 }</c>), NULL if there is none.</summary>
	public string? PlanSummary
	{
		get;
	}


	/// <summary>Gets if the operation waits for a lock.</summary>
	public bool IsWaitingForLock
	{
		get;
	}


	/// <summary>Gets if the operation has been killed and is ending.</summary>
	public bool IsKillPending
	{
		get;
	}


	/// <summary>Gets if the operation is an internal operation of the server (no client).</summary>
	public bool IsSystem
	{
		get { return ((Client is null) && (ConnectionId is null)); }
	}


	/// <summary>Gets if the operation can be killed (<c>killOp</c>): it is running and has an ID.</summary>
	public bool CanKill
	{
		get { return (IsActive && (Opid is not null) && (!IsKillPending)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns the ID, the description and the namespace.</remarks>
	public override string ToString()
	{
		return string.Join(" ", new[] { OpidText, Description, Namespace }.Where(m => !string.IsNullOrEmpty(m)));
	}
}
