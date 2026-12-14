namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › User… of SQL Server databases and their folders of users.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _NewUserCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewUserCommand(): base("new.user", CatalogCommandKind.NEW, "sqlserver:command.new.user", "&User…", 90)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of an item.</summary>
	/// <param name="item">Item: a database or its folder of users.</param>
	/// <returns>Returns the database if it can be accessed, otherwise NULL.</returns>
	private static SqlServerDatabaseItem? _GetDatabase(ICatalogItem item)
	{
		SqlServerDatabaseItem? rval = item switch
		{
			SqlServerDatabaseItem d => d,
			CatalogFolder f when (f.ContentKind == CatalogKind.User) => _SqlServerEditors._GetOwnerDatabase(f),
			_ => null
		};
		return ((rval?.IsAccessible == true) ? rval : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the databases that can be accessed and their folders of users.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_GetDatabase(item) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqlServerDatabaseItem database = (_GetDatabase(context.Item) ?? throw new InvalidOperationException("The item has no database."));
		return _UserEditor._CreateAsync(database, context.Item, context);
	}
}
