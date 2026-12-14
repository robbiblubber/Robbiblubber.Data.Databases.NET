namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Import… for PostgreSQL databases and user schemas: it runs an SQL script file.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _ImportCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the database, NULL if the command is not available for the item.</returns>
	private static PostgreSqlDatabaseItem? _GetDatabase(ICatalogItem item)
	{
		if(item is PostgreSqlDatabaseItem rval) { return rval; }
		if(!_PostgreSqlEditors._IsUserSchema(item)) { return null; }

		ICatalogItem? i = item.Parent;
		while((i is not null) && (i is not PostgreSqlDatabaseItem)) { i = i.Parent; }
		return (i as PostgreSqlDatabaseItem);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "import"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.IMPORT; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.import".LookUp("Import…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for databases and user schemas.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (_GetDatabase(item) is not null);
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlDatabaseItem database = (_GetDatabase(context.Item) ?? throw new InvalidOperationException("The item has no database."));
		using _ImportEditor editor = new(database);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
