namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Export…" of MongoDB collections, time series and views, which exports their
///          documents into a file (<see cref="_ExportEditor"/>).</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _ExportCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _ExportCommand(): base("export", CatalogCommandKind.EXPORT, "dbclient:command.export", "Export…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for collections, time series and views, also those of system databases.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is MongoDbCollectionItem);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbCollectionItem collection = ((context.Item as MongoDbCollectionItem) ?? throw new InvalidOperationException("The item is no collection."));
		using _ExportEditor editor = new(collection);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
