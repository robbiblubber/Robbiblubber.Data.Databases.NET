namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;



/// <summary>This class describes a field of the documents of a collection, as determined from a sample of documents and the
///          <c>$jsonSchema</c> of the validator.</summary>
internal sealed class _MongoDbField
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum depth of nested documents that is analyzed.</summary>
	private const int _MAX_DEPTH = 6;

	/// <summary>Maximum number of fields of a level.</summary>
	private const int _MAX_FIELDS = 500;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name.</param>
	/// <param name="path">Path with dots, for example <c>address.city</c>.</param>
	private _MongoDbField(string name, string path)
	{
		Name = name;
		Path = path;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds the fields of a document to a level.</summary>
	/// <param name="fields">Fields of the level.</param>
	/// <param name="prefix">Path of the level followed by a dot, empty for the top level.</param>
	/// <param name="document">Document.</param>
	/// <param name="depth">Depth of the level.</param>
	private static void _Add(List<_MongoDbField> fields, string prefix, BsonDocument document, int depth)
	{
		foreach(BsonElement i in document)
		{
			_MongoDbField? field = fields.Find(m => string.Equals(m.Name, i.Name, StringComparison.Ordinal));
			if(field is null)
			{
				if(fields.Count >= _MAX_FIELDS) { continue; }
				fields.Add(field = new(i.Name, prefix + i.Name));
			}
			field.Count++;
			field._AddValue(i.Value, depth);
		}
	}


	/// <summary>Adds the fields of a <c>$jsonSchema</c> to a level.</summary>
	/// <param name="fields">Fields of the level.</param>
	/// <param name="prefix">Path of the level followed by a dot, empty for the top level.</param>
	/// <param name="schema">Schema of an object.</param>
	/// <param name="depth">Depth of the level.</param>
	private static void _AddSchema(List<_MongoDbField> fields, string prefix, BsonDocument schema, int depth)
	{
		HashSet<string> required = new(StringComparer.Ordinal);
		if(schema.TryGetValue("required", out BsonValue r) && r.IsBsonArray) { foreach(BsonValue i in r.AsBsonArray) { if(i.IsString) { required.Add(i.AsString); } } }

		if(MongoDbCatalog._Document(schema, "properties") is not BsonDocument properties) { return; }
		foreach(BsonElement i in properties)
		{
			if(!i.Value.IsBsonDocument) { continue; }
			BsonDocument property = i.Value.AsBsonDocument;

			_MongoDbField? field = fields.Find(m => string.Equals(m.Name, i.Name, StringComparison.Ordinal));
			if(field is null)
			{
				if(fields.Count >= _MAX_FIELDS) { continue; }
				fields.Add(field = new(i.Name, prefix + i.Name));
			}
			field.IsRequired = required.Contains(i.Name);
			field.Description = MongoDbCatalog._String(property, "description");
			if(property.TryGetValue("bsonType", out BsonValue type))
			{
				field.SchemaTypes = (type.IsBsonArray ? string.Join(" | ", type.AsBsonArray.Select(m => m.ToString())) : type.ToString());
			}
			if((depth < _MAX_DEPTH) && (MongoDbCatalog._Document(property, "properties") is not null)) { _AddSchema(field.Children, field.Path + ".", property, depth + 1); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a value of the field.</summary>
	/// <param name="value">Value.</param>
	/// <param name="depth">Depth of the field.</param>
	private void _AddValue(BsonValue value, int depth)
	{
		string type = GetTypeName(value.BsonType);
		Types[type] = (Types.TryGetValue(type, out int n) ? (n + 1) : 1);

		if(depth >= _MAX_DEPTH) { return; }
		if(value is BsonDocument d) { _Add(Children, Path + ".", d, depth + 1); }
		else if(value is BsonArray a)
		{
			foreach(BsonValue i in a)
			{
				if(i is BsonDocument e) { _Add(Children, Path + ".", e, depth + 1); }
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Analyzes documents.</summary>
	/// <param name="documents">Documents.</param>
	/// <param name="validator">Validator of the collection, NULL for none; its <c>$jsonSchema</c> is used.</param>
	/// <returns>Returns the fields of the top level: <c>_id</c> first, then in the order they appear, then those that only the
	///          schema names.</returns>
	internal static List<_MongoDbField> Analyze(IReadOnlyList<BsonDocument> documents, BsonDocument? validator)
	{
		List<_MongoDbField> rval = [];
		foreach(BsonDocument i in documents) { _Add(rval, string.Empty, i, 0); }
		if(MongoDbCatalog._Document(validator, "$jsonSchema") is BsonDocument schema) { _AddSchema(rval, string.Empty, schema, 0); }

		int id = rval.FindIndex(m => (m.Name == "_id"));
		if(id > 0)
		{
			_MongoDbField f = rval[id];
			rval.RemoveAt(id);
			rval.Insert(0, f);
		}
		return rval;
	}


	/// <summary>Gets the name of a BSON type as <c>$type</c> uses it.</summary>
	/// <param name="type">Type.</param>
	/// <returns>Returns the name, for example <c>string</c> or <c>objectId</c>.</returns>
	internal static string GetTypeName(BsonType type)
	{
		return type switch
		{
			BsonType.Double => "double",
			BsonType.String => "string",
			BsonType.Document => "object",
			BsonType.Array => "array",
			BsonType.Binary => "binData",
			BsonType.Undefined => "undefined",
			BsonType.ObjectId => "objectId",
			BsonType.Boolean => "bool",
			BsonType.DateTime => "date",
			BsonType.Null => "null",
			BsonType.RegularExpression => "regex",
			BsonType.JavaScript or BsonType.JavaScriptWithScope => "javascript",
			BsonType.Symbol => "symbol",
			BsonType.Int32 => "int",
			BsonType.Timestamp => "timestamp",
			BsonType.Int64 => "long",
			BsonType.Decimal128 => "decimal",
			BsonType.MinKey => "minKey",
			BsonType.MaxKey => "maxKey",
			_ => type.ToString()
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name.</summary>
	internal string Name
	{
		get;
	}


	/// <summary>Gets the path with dots.</summary>
	internal string Path
	{
		get;
	}


	/// <summary>Gets the number of documents of the sample that have the field.</summary>
	internal int Count
	{
		get; private set;
	}


	/// <summary>Gets the types of the values with their numbers.</summary>
	internal Dictionary<string, int> Types
	{
		get;
	} = new(StringComparer.Ordinal);


	/// <summary>Gets the types of the schema, NULL if the schema names none.</summary>
	internal string? SchemaTypes
	{
		get; private set;
	}


	/// <summary>Gets if the schema requires the field.</summary>
	internal bool IsRequired
	{
		get; private set;
	}


	/// <summary>Gets the description of the schema, NULL for none.</summary>
	internal string? Description
	{
		get; private set;
	}


	/// <summary>Gets the fields of nested documents.</summary>
	internal List<_MongoDbField> Children
	{
		get;
	} = [];


	/// <summary>Gets the data type: the types of the values, the most frequent first, or those of the schema.</summary>
	internal string DataType
	{
		get
		{
			if(Types.Count == 0) { return (SchemaTypes ?? string.Empty); }
			return string.Join(" | ", Types.OrderByDescending(m => m.Value).ThenBy(m => m.Key, StringComparer.Ordinal).Select(m => m.Key));
		}
	}
}
