namespace Robbiblubber.Data.Databases.MongoDb;



/// <summary>This class holds the statistics of an index of a MongoDB collection: its size (<c>$collStats</c>) and its use
///          (<c>$indexStats</c>).</summary>
/// <remarks>On a sharded cluster, the values of the shards are added up; the use counts since the start of the server or since
///          the index has been created.</remarks>
public sealed class MongoDbIndexStatistics
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="collection">Collection.</param>
	/// <param name="name">Name.</param>
	/// <param name="keys">Keys in the shell syntax.</param>
	internal MongoDbIndexStatistics(string collection, string name, string keys)
	{
		Collection = collection;
		Name = name;
		Keys = keys;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the collection.</summary>
	public string Collection
	{
		get;
	}


	/// <summary>Gets the name.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the keys in the shell syntax.</summary>
	public string Keys
	{
		get; internal set;
	}


	/// <summary>Gets the size in bytes, NULL if it is not known.</summary>
	public long? Size
	{
		get; internal set;
	}


	/// <summary>Gets the number of operations that have used the index, NULL if it is not known.</summary>
	public long? Accesses
	{
		get; internal set;
	}


	/// <summary>Gets the local time from which <see cref="Accesses"/> counts, NULL if it is not known.</summary>
	public DateTime? Since
	{
		get; internal set;
	}


	/// <summary>Gets if the index is the index of <c>_id</c>.</summary>
	public bool IsIdIndex
	{
		get { return (Name == "_id_"); }
	}


	/// <summary>Gets if the index has not been used since <see cref="Since"/>; the index of <c>_id</c> never counts as
	///          unused.</summary>
	public bool IsUnused
	{
		get { return ((Accesses == 0) && (!IsIdIndex)); }
	}
}
