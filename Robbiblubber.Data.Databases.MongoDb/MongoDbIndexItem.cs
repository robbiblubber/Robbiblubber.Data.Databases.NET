namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class represents an index of a collection.</summary>
/// <remarks><para>Unique indexes are marked <see cref="CatalogItemFlag.UNIQUE"/>, <c>_id_</c> also
///          <see cref="CatalogItemFlag.PRIMARY_KEY"/>; hidden indexes are marked <see cref="CatalogItemFlag.INVALID"/>, since the
///          query planner does not use them.</para>
///          <para>The definition is <c>createIndex(keys, options)</c>; <c>_id_</c> has none, since it is created with the
///          collection. The properties come from <c>listIndexes</c> and the size from <c>$collStats</c>.</para></remarks>
public sealed class MongoDbIndexItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Size in bytes, NULL if unknown.</summary>
	private readonly long? _Size;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="collection">Collection.</param>
	/// <param name="info">Answer of <c>listIndexes</c> for the index.</param>
	/// <param name="size">Size in bytes, NULL if unknown.</param>
	internal MongoDbIndexItem(MongoDbCatalog catalog, ICatalogItem parent, MongoDbCollectionItem collection, BsonDocument info, long? size):
							  base(catalog, parent, (MongoDbCatalog._String(info, "name") ?? string.Empty), CatalogKind.Index, false, _GetFlags(info))
	{
		Collection = collection;
		Info = info;
		_Size = size;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the flags of an index.</summary>
	/// <param name="info">Answer of <c>listIndexes</c>.</param>
	/// <returns>Returns the flags.</returns>
	private static CatalogItemFlag _GetFlags(BsonDocument info)
	{
		CatalogItemFlag rval = CatalogItemFlag.NONE;
		if(MongoDbCatalog._String(info, "name") == "_id_") { rval |= (CatalogItemFlag.PRIMARY_KEY | CatalogItemFlag.UNIQUE); }
		if(_Bool(info, "unique")) { rval |= CatalogItemFlag.UNIQUE; }
		if(_Bool(info, "hidden")) { rval |= CatalogItemFlag.INVALID; }
		return rval;
	}


	/// <summary>Gets a Boolean field.</summary>
	/// <param name="document">Document.</param>
	/// <param name="name">Name of the field.</param>
	/// <returns>Returns TRUE if the field is set and true.</returns>
	private static bool _Bool(BsonDocument document, string name)
	{
		return (document.TryGetValue(name, out BsonValue v) && (!v.IsBsonNull) && v.ToBoolean());
	}


	/// <summary>Gets the type of an index from its keys.</summary>
	/// <param name="keys">Keys.</param>
	/// <returns>Returns the type, for example <c>text</c> or <c>2dsphere</c>, or NULL for a regular index.</returns>
	private static string? _GetType(BsonDocument? keys)
	{
		if(keys is null) { return null; }
		foreach(BsonElement i in keys)
		{
			if(i.Value.IsString) { return i.Value.AsString; }
			if(i.Name.EndsWith("$**", StringComparison.Ordinal)) { return "wildcard"; }
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the collection.</summary>
	public MongoDbCollectionItem Collection
	{
		get;
	}


	/// <summary>Gets the answer of <c>listIndexes</c> for the index.</summary>
	public BsonDocument Info
	{
		get;
	}


	/// <summary>Gets if the index is the index of <c>_id</c>.</summary>
	public bool IsIdIndex
	{
		get { return (Name == "_id_"); }
	}


	/// <summary>Gets if the index is hidden.</summary>
	public bool IsHidden
	{
		get { return _Bool(Info, "hidden"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns the name; indexes are addressed by name and collection, for example in <c>dropIndex("name")</c>.</remarks>
	public override string QualifiedName
	{
		get { return Name; }
	}


	/// <inheritdoc/>
	/// <remarks>See <see cref="_MongoDbActions._ForIndex"/>.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _MongoDbActions._ForIndex(this);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<ICatalogItem>>([]);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>createIndex(keys, options)</c>, NULL for <c>_id_</c>.</remarks>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(Collection._GetIndexStatement(Info));
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [];
		BsonDocument? keys = MongoDbCatalog._Document(Info, "key");

		void add(string key, string symbol, string text, object? value)
		{
			if((value is not null) && ((value is not string s) || (s.Length > 0))) { rval.Add(new(key, symbol.LookUp(text), value)); }
		}
		void flag(string key, string field, string symbol, string text)
		{
			if(_Bool(Info, field)) { rval.Add(new(key, symbol.LookUp(text), true)); }
		}

		add("name", "mongodb:property.name", "Name", Name);
		add("keys", "mongodb:property.keys", "Keys", ((keys is null) ? null : _MongoDbShellWriter.Write(keys)));
		add("type", "databases:property.type", "Type", (_GetType(keys) ?? "mongodb:property.indextype.regular".LookUp("regular")));
		add("unique", "mongodb:property.unique", "Unique", (IsIdIndex || _Bool(Info, "unique")));
		flag("sparse", "sparse", "mongodb:property.sparse", "Sparse");
		flag("hidden", "hidden", "mongodb:property.hidden", "Hidden");
		add("expireafter", "mongodb:property.expireafter", "Expire after (seconds)", MongoDbCatalog._Long(Info, "expireAfterSeconds"));
		if(MongoDbCatalog._Document(Info, "partialFilterExpression") is BsonDocument partial) { add("partialfilter", "mongodb:property.partialfilter", "Partial filter", _MongoDbShellWriter.Write(partial)); }
		if(MongoDbCatalog._Document(Info, "collation") is BsonDocument collation) { add("collation", "mongodb:property.collation", "Collation", MongoDbCatalog._String(collation, "locale")); }
		add("size", "mongodb:property.size", "Size (bytes)", _Size);
		add("version", "mongodb:property.version", "Version", MongoDbCatalog._Long(Info, "v"));
		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}
}
