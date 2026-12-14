namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Export… for H2 databases, user schemas, their folders and their objects.</summary>
/// <remarks>The window shows the tables and views of all user schemas; the item of the command is checked: all for a database, the
///          tables and views of a schema, of the folder Tables or Views, or one table or view. The other objects of a schema, and
///          its other folders, check the schema.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _ExportCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the user schema of an item: the schema itself, the schema of one of its folders, or the schema of an object in
	///          one of its folders.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the schema, NULL if the item is not in a user schema.</returns>
	private static H2SchemaItem? _GetSchema(ICatalogItem? item)
	{
		if(item is H2TableItem or H2ObjectItem) { item = item.Parent; }
		if(item is CatalogFolder) { item = item.Parent; }

		return (_H2Editors._IsUserSchema(item) ? (H2SchemaItem) item! : null);
	}


	/// <summary>Gets the database of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the database, NULL if the command is not available for the item.</returns>
	private static H2ServerItem? _GetDatabase(ICatalogItem item)
	{
		if(item is H2ServerItem rval) { return rval; }
		if((item is not (H2SchemaItem or CatalogFolder or H2TableItem or H2ObjectItem)) || (_GetSchema(item) is not H2SchemaItem schema)) { return null; }

		ICatalogItem? i = schema.Parent;
		while((i is not null) && (i is not H2ServerItem)) { i = i.Parent; }
		return (i as H2ServerItem);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the item of the command to check in the export: a schema, the folder Tables or Views, a table or a view.</summary>
	/// <param name="item">Item of the command.</param>
	/// <returns>Returns the item, NULL to check all.</returns>
	internal static ICatalogItem? _GetSelected(ICatalogItem item)
	{
		return item switch
		{
			H2ServerItem => null,
			H2TableItem => item,
			CatalogFolder f when ((f.ContentKind == CatalogKind.Table) || (f.ContentKind == CatalogKind.View)) => item,
			_ => _GetSchema(item)
		};
	}


	/// <summary>Gets the tables and views of a schema.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tables, then the views.</returns>
	internal static async Task<List<ICatalogItem>> _GetObjectsAsync(H2SchemaItem schema, CancellationToken cancellationToken)
	{
		List<ICatalogItem> rval = [];
		foreach(CatalogKind i in new[] { CatalogKind.Table, CatalogKind.View })
		{
			if(await _H2Editors._GetFolderAsync(schema, i, cancellationToken) is CatalogFolder folder) { rval.AddRange(await folder.GetChildrenAsync(cancellationToken)); }
		}
		return rval;
	}


	/// <summary>Gets the user schemas of a database.</summary>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the schemas.</returns>
	internal static async Task<List<H2SchemaItem>> _GetSchemasAsync(H2ServerItem database, CancellationToken cancellationToken)
	{
		return (await database.GetChildrenAsync(cancellationToken)).Where(_H2Editors._IsUserSchema).Cast<H2SchemaItem>().ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "export"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.EXPORT; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.export".LookUp("Export…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for databases, user schemas, their folders and the objects in their folders.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (_GetDatabase(item) is not null);
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2ServerItem database = (_GetDatabase(context.Item) ?? throw new InvalidOperationException("The item has no database."));
		List<(ICatalogItem Group, List<ICatalogItem> Objects)> groups = [];
		foreach(H2SchemaItem i in await _GetSchemasAsync(database, context.CancellationToken))
		{
			groups.Add((i, await _GetObjectsAsync(i, context.CancellationToken)));
		}

		using _ExportEditor editor = new(database, groups, _GetSelected(context.Item), context);
		return CatalogTaskDialog.Show(editor, context);
	}
}
