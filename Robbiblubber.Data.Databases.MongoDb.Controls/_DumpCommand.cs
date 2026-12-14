namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Dump…" of MongoDB databases, which writes a dump in the layout of
///          <c>mongodump</c> (<see cref="_DumpEditor"/>).</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _DumpCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _DumpCommand(): base("dump", CatalogCommandKind.BACKUP, "mongodb:command.dump", "&Dump…", 20)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for databases but <c>local</c>, <c>config</c> and <c>$external</c>; <c>admin</c> can be dumped, but
	///          its system collections are left out.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is MongoDbDatabaseItem { IsExternal: false, Name: not ("local" or "config") });
	}


	/// <inheritdoc/>
	public override async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbDatabaseItem database = ((context.Item as MongoDbDatabaseItem) ?? throw new InvalidOperationException("The item is no database."));
		List<string> collections = await _MongoDbTransfers._GetCollectionsAsync(database, true, context.CancellationToken);

		using _DumpEditor editor = new(database, collections, false);
		return CatalogTaskDialog.Show(editor, context);
	}
}
