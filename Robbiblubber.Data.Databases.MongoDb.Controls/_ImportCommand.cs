namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Import…" of MongoDB databases, their folders of collections and their collections,
///          which imports documents from a file (<see cref="_ImportEditor"/>).</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _ImportCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _ImportCommand(): base("import", CatalogCommandKind.IMPORT, "dbclient:command.import", "Import…", 11)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database and the collection of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the database and the collection (NULL for a database or a folder); NULL if the command is not available.</returns>
	private static (MongoDbDatabaseItem Database, string? Collection)? _GetTarget(ICatalogItem item)
	{
		if((item is MongoDbCollectionItem c) && (!c.IsView) && _MongoDbEditors._IsUserObject(item) && (_MongoDbEditors._GetDatabase(item) is MongoDbDatabaseItem d))
		{
			return (d, c.Name);
		}
		if(_MongoDbEditors._GetUserDatabase(item, MongoDbKinds.Collection, MongoDbKinds.TimeSeries) is MongoDbDatabaseItem database) { return (database, null); }
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for databases but <c>admin</c>, <c>config</c>, <c>local</c> and <c>$external</c>, their folders of
	///          collections and time series, and their collections and time series.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_GetTarget(item) is not null);
	}


	/// <inheritdoc/>
	public override async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		(MongoDbDatabaseItem database, string? collection) = (_GetTarget(context.Item) ?? throw new InvalidOperationException("The item is no database or collection."));
		List<string> collections = await _MongoDbTransfers._GetCollectionsAsync(database, false, context.CancellationToken);

		using _ImportEditor editor = new(database, collections, collection);
		return CatalogTaskDialog.Show(editor, context);
	}
}
