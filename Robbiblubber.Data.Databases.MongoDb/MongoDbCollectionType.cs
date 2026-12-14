namespace Robbiblubber.Data.Databases.MongoDb;



/// <summary>This enum defines the types of MongoDB collections that the collection editor creates.</summary>
public enum MongoDbCollectionType: int
{
	/// <summary>Normal collection.</summary>
	NORMAL = 0,

	/// <summary>Capped collection: it has a maximum size and keeps the documents in the order of insertion; the oldest documents
	///          are removed when it is full.</summary>
	CAPPED = 1,

	/// <summary>Time series collection: it stores measurements with a time field and an optional meta field in buckets.</summary>
	TIME_SERIES = 2,

	/// <summary>Clustered collection: the documents are stored in the order of <c>_id</c>.</summary>
	CLUSTERED = 3
}
