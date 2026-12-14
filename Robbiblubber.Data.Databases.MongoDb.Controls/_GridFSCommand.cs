namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "GridFS Files…" of MongoDB databases and of the collections of GridFS buckets,
///          which opens <see cref="_GridFSWindow"/>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _GridFSCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _GridFSCommand(): base("gridfs", CatalogCommandKind.MONITOR, "mongodb:command.gridfs", "&GridFS Files…", 40)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database and the bucket of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the database and the bucket; NULL if the command is not available.</returns>
	private static (MongoDbDatabaseItem Database, string Bucket)? _GetTarget(ICatalogItem item)
	{
		if(item is MongoDbDatabaseItem { IsExternal: false, Name: not ("local" or "config") } database) { return (database, MongoDbGridFSBucket.DEFAULT_BUCKET); }
		if((item is MongoDbCollectionItem { IsView: false } c) && (MongoDbGridFSBucket.GetBucket(c.Name) is string bucket) && (_MongoDbEditors._GetDatabase(item) is MongoDbDatabaseItem d))
		{
			return (d, bucket);
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for databases but <c>local</c>, <c>config</c> and <c>$external</c>, and for the collections
	///          <c>&lt;bucket&gt;.files</c> and <c>&lt;bucket&gt;.chunks</c>, which open their bucket.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_GetTarget(item) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		(MongoDbDatabaseItem database, string bucket) = (_GetTarget(context.Item) ?? throw new InvalidOperationException("The item is no database or bucket."));
		_GridFSWindow._Show(database, bucket, context);
		return Task.FromResult(CatalogCommandResult.None);
	}
}
