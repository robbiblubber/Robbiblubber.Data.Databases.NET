namespace Robbiblubber.Data.Databases.MongoDb;



/// <summary>This enum defines the types of resources of MongoDB privileges.</summary>
public enum MongoDbResourceType
{
	/// <summary>Collections of databases: <c>{ db: "shop", collection: "orders" }</c>; an empty database or collection stands for
	///          all of them.</summary>
	COLLECTION = 0,

	/// <summary>The cluster: <c>{ cluster: true }</c>, for actions on the server or the cluster.</summary>
	CLUSTER = 1,

	/// <summary>Every resource: <c>{ anyResource: true }</c>.</summary>
	ANY = 2
}
