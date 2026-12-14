namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Switch to Database…" of MongoDB databases, which opens
///          <see cref="_SwitchDatabaseEditor"/>.</summary>
/// <remarks>The connection switches to the database in the explorer and in the tabs of the window
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>), on request also in the saved connection
///          (<see cref="MongoDbProvider.ChangeDatabaseAsync"/>).</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _SwitchDatabaseCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Databases the command is not available for.</summary>
	private static readonly HashSet<string> _Excluded = new(["local", "config", MongoDbUserDefinition.EXTERNAL], StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _SwitchDatabaseCommand(): base("switchdatabase", CatalogCommandKind.CONNECTION, "mongodb:command.switchdatabase", "&Switch to Database…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the databases except the database of the connection, <c>local</c>, <c>config</c> and
	///          <c>$external</c>; not as guest of another provider.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is MongoDbDatabaseItem database) && (!string.Equals(database.Name, database.Catalog.DefaultDatabase, StringComparison.Ordinal)) &&
				(!_Excluded.Contains(database.Name)) && (database.Catalog.Provider.HostProvider is null));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbDatabaseItem database = ((context.Item as MongoDbDatabaseItem) ?? throw new InvalidOperationException("The item is no database."));
		using _SwitchDatabaseEditor editor = new(database, context);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
