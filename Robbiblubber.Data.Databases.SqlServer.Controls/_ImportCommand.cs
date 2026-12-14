namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Import… for SQL Server databases and user schemas: it runs an SQL script file in the
///          database.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _ImportCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the database, NULL if the command is not available for the item.</returns>
	private static SqlServerDatabaseItem? _GetDatabase(ICatalogItem item)
	{
		if(item is SqlServerDatabaseItem { IsAccessible: true } rval) { return rval; }
		return (_EditorCommand._IsUserSchema(item) ? ((SqlServerSchemaItem) item).Database : null);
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
	/// <remarks>Available for databases that can be accessed and their user schemas.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (_GetDatabase(item) is not null);
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqlServerDatabaseItem database = (_GetDatabase(context.Item) ?? throw new InvalidOperationException("The item has no database."));
		using _ImportEditor editor = new(database);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
