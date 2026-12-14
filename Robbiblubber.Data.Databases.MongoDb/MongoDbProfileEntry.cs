namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;



/// <summary>This class describes an entry of the profiler of a MongoDB database (<c>system.profile</c>).</summary>
public sealed class MongoDbProfileEntry
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="document">Document of <c>system.profile</c>.</param>
	internal MongoDbProfileEntry(BsonDocument document)
	{
		Document = document;
		if(document.TryGetValue("ts", out BsonValue ts) && ts.IsValidDateTime) { Time = ts.ToUniversalTime().ToLocalTime(); }
		Operation = MongoDbCatalog._String(document, "op");
		Namespace = MongoDbCatalog._String(document, "ns");
		Milliseconds = MongoDbCatalog._Long(document, "millis");
		DocumentsExamined = MongoDbCatalog._Long(document, "docsExamined");
		KeysExamined = MongoDbCatalog._Long(document, "keysExamined");
		Returned = MongoDbCatalog._Long(document, "nreturned");
		PlanSummary = MongoDbCatalog._String(document, "planSummary");
		User = MongoDbCatalog._String(document, "user");
		Client = MongoDbCatalog._String(document, "client");
		AppName = MongoDbCatalog._String(document, "appName");

		BsonDocument? command = (MongoDbCatalog._Document(document, "command") ?? MongoDbCatalog._Document(document, "query"));
		if(command is not null)
		{
			BsonDocument c = command.DeepClone().AsBsonDocument;
			foreach(string i in new[] { "lsid", "$clusterTime", "$db", "$readPreference" }) { c.Remove(i); }
			Command = _MongoDbShellWriter.Write(c);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the document of <c>system.profile</c>.</summary>
	public BsonDocument Document
	{
		get;
	}


	/// <summary>Gets the local time of the operation.</summary>
	public DateTime? Time
	{
		get;
	}


	/// <summary>Gets the type of the operation: <c>command</c>, <c>query</c>, <c>insert</c>, <c>update</c>, <c>remove</c> or
	///          <c>getmore</c>.</summary>
	public string? Operation
	{
		get;
	}


	/// <summary>Gets the namespace (<c>db.collection</c>).</summary>
	public string? Namespace
	{
		get;
	}


	/// <summary>Gets the duration in milliseconds.</summary>
	public long? Milliseconds
	{
		get;
	}


	/// <summary>Gets the number of documents that have been examined.</summary>
	public long? DocumentsExamined
	{
		get;
	}


	/// <summary>Gets the number of index keys that have been examined.</summary>
	public long? KeysExamined
	{
		get;
	}


	/// <summary>Gets the number of documents that have been returned.</summary>
	public long? Returned
	{
		get;
	}


	/// <summary>Gets the summary of the plan (<c>COLLSCAN</c>, <c>IXSCAN { a: 1 }</c>), NULL if there is none.</summary>
	public string? PlanSummary
	{
		get;
	}


	/// <summary>Gets the user (<c>user@db</c>), NULL if the server has no authentication.</summary>
	public string? User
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


	/// <summary>Gets the command in the shell syntax, without the fields that the driver adds; NULL if there is none.</summary>
	public string? Command
	{
		get;
	}


	/// <summary>Gets the statement that runs the command again (<c>db.getSiblingDB("shop").runCommand(…)</c>), NULL if there is no
	///          command.</summary>
	public string? CommandStatement
	{
		get
		{
			if(Command is null) { return null; }

			string db = (Namespace ?? "admin");
			int n = db.IndexOf('.');
			return (_MongoDbDefinitions._Database((n < 0) ? db : db[..n]) + ".runCommand(" + Command + ")");
		}
	}


	/// <summary>Gets if the operation has read documents without an index (<c>COLLSCAN</c>).</summary>
	public bool IsCollectionScan
	{
		get { return (PlanSummary?.StartsWith("COLLSCAN", StringComparison.Ordinal) == true); }
	}
}
