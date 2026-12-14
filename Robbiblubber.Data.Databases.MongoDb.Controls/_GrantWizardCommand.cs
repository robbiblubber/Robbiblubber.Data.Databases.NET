namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Grant Wizard… of MongoDB databases, their folders of collections, views, users and
///          roles, and their collections.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _GrantWizardCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Content kinds of the folders the wizard can be opened from.</summary>
	private static readonly CatalogKind[] _Kinds = [MongoDbKinds.Collection, MongoDbKinds.View, MongoDbKinds.TimeSeries, CatalogKind.User, CatalogKind.Role];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _GrantWizardCommand(): base("grantwizard", CatalogCommandKind.PRIVILEGES, "mongodb:command.grantwizard", "&Grant Wizard…", 15)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of the wizard, how it opens and the collection that is selected.</summary>
	/// <param name="item">Item: a database, one of its folders, or a collection.</param>
	/// <returns>Returns the database, TRUE if roles are granted to users, and the collection (NULL for none); NULL if the wizard
	///          is not available.</returns>
	internal static (MongoDbDatabaseItem Database, bool Roles, string? Collection)? _GetTarget(ICatalogItem item)
	{
		if((item is MongoDbCollectionItem c) && (!c.Flags.HasFlag(CatalogItemFlag.SYSTEM)) && (_MongoDbEditors._GetSecurityDatabase(_MongoDbEditors._GetDatabase(c)!) is MongoDbDatabaseItem cdb))
		{
			return (cdb, false, c.Name);
		}
		if(_MongoDbEditors._GetSecurityDatabase(item, _Kinds) is MongoDbDatabaseItem db)
		{
			return (db, (db.IsExternal || ((item as CatalogFolder)?.ContentKind == CatalogKind.User)), null);
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for databases other than <c>local</c>, their folders of collections, views, time series, users and
	///          roles, and their collections and views; for <c>$external</c> and its users with roles for users only.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_GetTarget(item) is not null);
	}


	/// <inheritdoc/>
	public override async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		if(_GetTarget(context.Item) is not { } target) { return CatalogCommandResult.None; }

		MongoDbGrantWizard wizard = await MongoDbGrantWizard.LoadAsync(target.Database.Catalog, target.Database.Name, context.CancellationToken);
		using _GrantWizardEditor editor = new(target.Database.Catalog, wizard, target.Roles, target.Collection);
		return CatalogObjectDialog.Show(editor, context);
	}
}
