namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Restore…" of MongoDB databases, which restores a dump of <c>mongodump</c> or of
///          "Dump…" (<see cref="_DumpEditor"/>).</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _RestoreCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _RestoreCommand(): base("restore", CatalogCommandKind.RESTORE, "mongodb:command.restore", "&Restore…", 21)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for databases but <c>admin</c>, <c>config</c>, <c>local</c> and <c>$external</c>.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is MongoDbDatabaseItem database) && (_MongoDbEditors._GetUserDatabase(database) is not null));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbDatabaseItem database = ((context.Item as MongoDbDatabaseItem) ?? throw new InvalidOperationException("The item is no database."));
		using _DumpEditor editor = new(database, [], true);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
