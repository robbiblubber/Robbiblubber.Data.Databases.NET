namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Database… on the folder "Databases" and on the databases in it, which opens
///          <see cref="_DatabaseEditor"/>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewDatabaseCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewDatabaseCommand(): base("new.database", CatalogCommandKind.NEW, "postgresql:command.new.database", "&Database…", 95)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of the connection for an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the database of the connection if the item is that database, the folder "Databases" or a database in
	///          it, otherwise NULL.</returns>
	private static PostgreSqlDatabaseItem? _GetDatabase(ICatalogItem item)
	{
		return _PostgreSqlEditors._GetServerDatabase(item, PostgreSqlKinds.Database);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_GetDatabase(item) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlDatabaseItem database = (_GetDatabase(context.Item) ?? throw new InvalidOperationException("The item has no database."));
		return _DatabaseEditor._CreateAsync(database, context);
	}
}
