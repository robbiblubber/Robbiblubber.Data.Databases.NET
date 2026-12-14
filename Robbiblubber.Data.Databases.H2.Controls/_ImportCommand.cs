namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Import… for H2 databases and user schemas: it runs an SQL script file.</summary>
/// <remarks>For a schema, the names without schema in the script refer to the schema.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _ImportCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the database, NULL if the command is not available for the item.</returns>
	private static H2ServerItem? _GetDatabase(ICatalogItem item)
	{
		if(item is H2ServerItem rval) { return rval; }
		if(!_H2Editors._IsUserSchema(item)) { return null; }

		ICatalogItem? i = item.Parent;
		while((i is not null) && (i is not H2ServerItem)) { i = i.Parent; }
		return (i as H2ServerItem);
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

		H2ServerItem database = (_GetDatabase(context.Item) ?? throw new InvalidOperationException("The item has no database."));
		using _ImportEditor editor = new(database, (context.Item as H2SchemaItem));
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
