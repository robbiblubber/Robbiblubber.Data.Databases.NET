namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;
using MongoDB.Bson.IO;

using Robbiblubber.Localization;



/// <summary>This class creates plans from the results of <c>explain()</c>.</summary>
/// <remarks><para>The root node names the command and the namespace and holds the totals of <c>executionStats</c>. Below it are the
///          stages of the winning plan: with their statistics from <c>executionStats.executionStages</c> where the server
///          reports them in the classic form, otherwise from <c>queryPlanner.winningPlan</c> (for the slot-based engine, its
///          <c>queryPlan</c>). Stages of an aggregation that run outside the query (<c>stages</c>) follow one after the other;
///          the plans of the shards of a sharded cluster are nodes of their own.</para>
///          <para>A stage that reads the whole collection to filter it (<c>COLLSCAN</c> with a filter) has a warning. The whole result is also returned as
///          a document in JSON.</para></remarks>
internal static class _MongoDbPlan
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Properties of stages that are shown, in this order.</summary>
	private static readonly string[] _StageProperties = ["nReturned", "executionTimeMillisEstimate", "works", "keysExamined", "docsExamined", "indexName", "keyPattern",
														  "filter", "direction", "sortPattern", "limitAmount", "skipAmount"];

	/// <summary>Totals of the execution that are shown at the root, in this order.</summary>
	private static readonly string[] _TotalProperties = ["nReturned", "executionTimeMillis", "totalKeysExamined", "totalDocsExamined"];

	/// <summary>Fields of a stage that hold the stages below it.</summary>
	private static readonly string[] _InputFields = ["inputStage", "inputStages", "thenStage", "elseStage", "outerStage", "innerStage"];

	/// <summary>Statistics in the definitions of stages of an aggregation, which are left out of them.</summary>
	private static readonly HashSet<string> _StageStatistics = new(["nReturned", "executionTimeMillisEstimate", "maxAccumulatorMemoryUsageBytes", "totalOutputDataSizeBytes",
																	"usedDisk", "spills", "spilledDataStorageSize", "numBytesSpilledEstimate", "spilledRecords",
																	"spilledBytes"], StringComparer.Ordinal);

	/// <summary>Settings for the document in JSON.</summary>
	private static readonly JsonWriterSettings _JsonSettings = new() { OutputMode = JsonOutputMode.RelaxedExtendedJson, Indent = true };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a field of a document.</summary>
	/// <param name="document">Document, NULL for none.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the field if it is a document, otherwise returns NULL.</returns>
	private static BsonDocument? _Document(BsonDocument? document, string name)
	{
		return (((document is not null) && document.TryGetValue(name, out BsonValue v) && v.IsBsonDocument) ? v.AsBsonDocument : null);
	}


	/// <summary>Gets a field of a document as text.</summary>
	/// <param name="document">Document, NULL for none.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the text, NULL if the field is no string.</returns>
	private static string? _String(BsonDocument? document, string name)
	{
		return (((document is not null) && document.TryGetValue(name, out BsonValue v) && v.IsString) ? v.AsString : null);
	}


	/// <summary>Converts a value for a property.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns numbers, booleans and texts as they are, documents and arrays in the shell syntax.</returns>
	private static object? _GetValue(BsonValue value)
	{
		return value.BsonType switch
		{
			BsonType.Int32 => (long) value.AsInt32,
			BsonType.Int64 => value.AsInt64,
			BsonType.Double => value.AsDouble,
			BsonType.Boolean => value.AsBoolean,
			BsonType.String => value.AsString,
			BsonType.Null => null,
			_ => _MongoDbShellWriter.Write(value)
		};
	}


	/// <summary>Removes the statistics from the definition of a stage of an aggregation.</summary>
	/// <param name="value">Definition.</param>
	/// <returns>Returns the definition without statistics.</returns>
	private static BsonValue _WithoutStatistics(BsonValue value)
	{
		if(value.IsBsonArray) { return new BsonArray(value.AsBsonArray.Select(_WithoutStatistics)); }
		if(!value.IsBsonDocument) { return value; }

		BsonDocument rval = [];
		foreach(BsonElement i in value.AsBsonDocument)
		{
			if(!_StageStatistics.Contains(i.Name)) { rval.Add(i.Name, _WithoutStatistics(i.Value)); }
		}
		return rval;
	}


	/// <summary>Gets the properties of a document.</summary>
	/// <param name="document">Document.</param>
	/// <param name="names">Names of the properties.</param>
	/// <returns>Returns the properties that the document has.</returns>
	private static List<KeyValuePair<string, object?>> _GetProperties(BsonDocument? document, IEnumerable<string> names)
	{
		List<KeyValuePair<string, object?>> rval = [];
		if(document is null) { return rval; }

		foreach(string i in names)
		{
			if(document.TryGetValue(i, out BsonValue v)) { rval.Add(new(i, _GetValue(v))); }
		}
		return rval;
	}


	/// <summary>Creates the node of a stage of the query.</summary>
	/// <param name="stage">Stage.</param>
	/// <returns>Returns the node.</returns>
	private static SqlPlanNode _GetStage(BsonDocument stage)
	{
		if((_String(stage, "stage") is null) && (_Document(stage, "queryPlan") is BsonDocument plan)) { return _GetStage(plan); }

		string name = (_String(stage, "stage") ?? "?");
		List<SqlPlanNode> children = [];

		foreach(string i in _InputFields)
		{
			if(!stage.TryGetValue(i, out BsonValue v)) { continue; }
			if(v.IsBsonDocument) { children.Add(_GetStage(v.AsBsonDocument)); }
			else if(v.IsBsonArray) { children.AddRange(v.AsBsonArray.Where(m => m.IsBsonDocument).Select(m => _GetStage(m.AsBsonDocument))); }
		}
		if(stage.TryGetValue("shards", out BsonValue shards) && shards.IsBsonArray)
		{
			foreach(BsonDocument i in shards.AsBsonArray.Where(m => m.IsBsonDocument).Select(m => m.AsBsonDocument))
			{
				BsonDocument? s = (_Document(i, "executionStages") ?? _Document(i, "winningPlan"));
				children.Add(new SqlPlanNode("SHARD " + (_String(i, "shardName") ?? "?"), (s is null) ? null : [_GetStage(s)], _GetProperties(i, _TotalProperties)));
			}
		}

		bool filtered = ((_Document(stage, "filter") is BsonDocument f) && (f.ElementCount > 0));
		string? warning = (((name == "COLLSCAN") && filtered) ? "mongodb:plan.collscan".LookUp("Reads all documents of the collection; an index on the fields of the filter could avoid that.")
											   : null);
		return new SqlPlanNode(name, children, _GetProperties(stage, _StageProperties), warning);
	}


	/// <summary>Gets the stages of the query of an explained command.</summary>
	/// <param name="explain">Result of <c>explain()</c>, or the part of a stage <c>$cursor</c>.</param>
	/// <returns>Returns the nodes.</returns>
	private static List<SqlPlanNode> _GetQueryStages(BsonDocument explain)
	{
		BsonDocument? stats = _Document(explain, "executionStats");
		BsonDocument? planner = _Document(explain, "queryPlanner");
		BsonDocument? winning = _Document(planner, "winningPlan");
		BsonDocument? executed = _Document(stats, "executionStages");

		if((executed is not null) && ((winning is null) || (_Document(winning, "queryPlan") is null) || (_String(winning, "stage") is not null)))
		{
			return [_GetStage(executed)];
		}
		if(winning is not null) { return [_GetStage(winning)]; }
		return [];
	}


	/// <summary>Gets the nodes of an explained command below the root.</summary>
	/// <param name="explain">Result of <c>explain()</c>.</param>
	/// <returns>Returns the nodes.</returns>
	private static List<SqlPlanNode> _GetNodes(BsonDocument explain)
	{
		List<SqlPlanNode> rval = [];

		if(explain.TryGetValue("stages", out BsonValue stages) && stages.IsBsonArray)
		{
			foreach(BsonDocument i in stages.AsBsonArray.Where(m => m.IsBsonDocument).Select(m => m.AsBsonDocument))
			{
				if(i.ElementCount == 0) { continue; }
				string name = i.GetElement(0).Name;
				BsonValue body = i[0];
				List<SqlPlanNode> children = ((name == "$cursor") && body.IsBsonDocument) ? _GetQueryStages(body.AsBsonDocument) : [];
				List<KeyValuePair<string, object?>> properties = _GetProperties(i, ["nReturned", "executionTimeMillisEstimate"]);
				if((name != "$cursor") && (!body.IsBsonDocument || (body.AsBsonDocument.ElementCount > 0))) { properties.Add(new("definition", _GetValue(_WithoutStatistics(body)))); }
				rval.Add(new SqlPlanNode(name, children, properties));
			}
			return rval;
		}

		if(_Document(explain, "shards") is BsonDocument shards)
		{
			foreach(BsonElement i in shards)
			{
				if(!i.Value.IsBsonDocument) { continue; }
				rval.Add(new SqlPlanNode("SHARD " + i.Name, _GetNodes(i.Value.AsBsonDocument), _GetProperties(_Document(i.Value.AsBsonDocument, "executionStats"), _TotalProperties)));
			}
			if(rval.Count > 0) { return rval; }
		}

		return _GetQueryStages(explain);
	}


	/// <summary>Gets the text of the root node.</summary>
	/// <param name="explain">Result of <c>explain()</c>.</param>
	/// <returns>Returns the command and the namespace, for example <c>find shop.people</c>.</returns>
	private static string _GetRootText(BsonDocument explain)
	{
		BsonDocument? command = _Document(explain, "command");
		string? verb = (((command is not null) && (command.ElementCount > 0)) ? command.GetElement(0).Name : null);
		string? ns = _String(_Document(explain, "queryPlanner"), "namespace");

		if((ns is null) && (_Document(explain, "shards") is BsonDocument shards))
		{
			ns = shards.Select(m => m.Value.IsBsonDocument ? _String(_Document(m.Value.AsBsonDocument, "queryPlanner"), "namespace") : null).FirstOrDefault(m => m is not null);
		}

		if((ns is null) && (command is not null) && (verb is not null) && command[0].IsString)
		{
			ns = (((_String(command, "$db") is string db) ? (db + ".") : string.Empty) + command[0].AsString);
		}
		return string.Join(' ', new[] { (verb ?? "explain"), ns }.Where(m => !string.IsNullOrEmpty(m)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the plan of an explained statement.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="explain">Result of <c>explain()</c>.</param>
	/// <returns>Returns the plan.</returns>
	internal static SqlPlan Create(SqlStatement statement, BsonDocument explain)
	{
		SqlPlanNode root = new(_GetRootText(explain), _GetNodes(explain), _GetProperties(_Document(explain, "executionStats"), _TotalProperties));

		return new SqlPlan(statement, [root])
		{
			Document = new SqlPlanDocument(explain.ToJson(_JsonSettings), ".json", "mongodb:plan.document".LookUp("MongoDB explain (JSON)"))
		};
	}
}
