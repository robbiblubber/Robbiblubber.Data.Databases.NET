namespace Robbiblubber.Data.Databases.MongoDb;



/// <summary>This class holds the statistics of a MongoDB collection (<c>$collStats</c> with <c>storageStats</c>).</summary>
/// <remarks>On a sharded cluster, the values of the shards are added up.</remarks>
public sealed class MongoDbCollectionStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name.</param>
	/// <param name="kind">Kind: <see cref="MongoDbKinds.Collection"/> or <see cref="MongoDbKinds.TimeSeries"/>.</param>
	internal MongoDbCollectionStatistics(string name, CatalogKind kind)
	{
		Name = name;
		Kind = kind;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the kind: <see cref="MongoDbKinds.Collection"/> or <see cref="MongoDbKinds.TimeSeries"/>.</summary>
	public CatalogKind Kind
	{
		get;
	}


	/// <summary>Gets the number of documents.</summary>
	public long Count
	{
		get; internal set;
	}


	/// <summary>Gets the size of the documents in bytes, uncompressed.</summary>
	public long Size
	{
		get; internal set;
	}


	/// <summary>Gets the size of the documents on disk in bytes, free space included.</summary>
	public long StorageSize
	{
		get; internal set;
	}


	/// <summary>Gets the free space in <see cref="StorageSize"/> in bytes, which <c>compact</c> can give back.</summary>
	public long FreeStorageSize
	{
		get; internal set;
	}


	/// <summary>Gets the size of the indexes on disk in bytes.</summary>
	public long IndexSize
	{
		get; internal set;
	}


	/// <summary>Gets the number of indexes.</summary>
	public int IndexCount
	{
		get; internal set;
	}


	/// <summary>Gets the size on disk in bytes: documents and indexes.</summary>
	public long TotalSize
	{
		get { return (StorageSize + IndexSize); }
	}


	/// <summary>Gets the average size of a document in bytes, 0 for an empty collection.</summary>
	public long AverageSize
	{
		get { return ((Count == 0) ? 0 : (Size / Count)); }
	}


	/// <summary>Gets if the collection is capped.</summary>
	public bool IsCapped
	{
		get; internal set;
	}


	/// <summary>Gets the shards that hold the collection; empty if the server is no <c>mongos</c>.</summary>
	public IReadOnlyList<string> Shards
	{
		get; internal set;
	} = [];


	/// <summary>Gets the error that occurred when reading the statistics, NULL if there was none.</summary>
	public string? Error
	{
		get; internal set;
	}
}
