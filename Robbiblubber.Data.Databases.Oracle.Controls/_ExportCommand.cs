namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Export… for Oracle user schemas, their folders and their objects, and for the
///          server, its schemas and its users, roles, profiles and tablespaces.</summary>
/// <remarks><para>For a schema, the window shows the objects of the schema that can be exported
///          (<see cref="OracleExporter.IsExportable(CatalogKind)"/>); for the server, the user schemas. Below them it shows the
///          users, roles, profiles and tablespaces that can be exported (<see cref="OracleExporter.IsExportable(ICatalogItem)"/>)
///          if the user may read them (<see cref="OracleExporter.CanExportServerObjectsAsync"/>).</para>
///          <para>The item of the command is checked: all objects for a schema, the objects of a folder, or one object; nothing
///          for the server.</para></remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _ExportCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the user schema of an item: the schema itself, the schema of one of its folders that can be exported, or the
	///          schema of an object in one of these folders.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the schema, NULL if the command is not available for the item.</returns>
	private static OracleSchemaItem? _GetSchema(ICatalogItem item)
	{
		if(item is OracleSchemaItem schema) { return (_EditorCommand._IsUserSchema(schema) ? schema : null); }

		ICatalogItem? folder = ((item is CatalogFolder) ? item : item.Parent);
		while((folder is CatalogFolder f) && (f.Parent is CatalogFolder)) { folder = f.Parent; }
		if((folder is not CatalogFolder rval) || (!OracleExporter.IsExportable(rval.ContentKind)) || (item.Flags.HasFlag(CatalogItemFlag.SYSTEM))) { return null; }

		return (_EditorCommand._IsUserSchema(rval.Parent) ? (OracleSchemaItem) rval.Parent! : null);
	}


	/// <summary>Gets if an item is the server, a folder of users, roles, profiles or tablespaces or an object in one of these
	///          folders that can be exported.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE if the command exports server objects for the item.</returns>
	private static bool _IsServerItem(ICatalogItem item)
	{
		if(item is OracleServerItem) { return true; }
		if(item is CatalogFolder folder) { return _IsServerFolder(folder); }
		return ((item.Parent is CatalogFolder parent) && _IsServerFolder(parent) && OracleExporter.IsExportable(item));
	}


	/// <summary>Gets if a folder is a folder of users, roles, profiles or tablespaces.</summary>
	/// <param name="folder">Folder.</param>
	/// <returns>Returns TRUE for these folders of the server.</returns>
	private static bool _IsServerFolder(CatalogFolder folder)
	{
		return ((folder.Parent is null) && OracleExporter.IsExportable(folder.ContentKind));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the objects of a schema that can be exported, in the order of its folders.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects.</returns>
	internal static async Task<List<ICatalogItem>> _GetObjectsAsync(OracleSchemaItem schema, CancellationToken cancellationToken)
	{
		List<ICatalogItem> rval = [];

		async Task _AddAsync(ICatalogItem folder)
		{
			foreach(ICatalogItem i in await folder.GetChildrenAsync(cancellationToken))
			{
				if(i is CatalogFolder) { await _AddAsync(i); }
				else if(!i.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { rval.Add(i); }
			}
		}

		foreach(ICatalogItem i in await schema.GetChildrenAsync(cancellationToken))
		{
			if((i is CatalogFolder folder) && OracleExporter.IsExportable(folder.ContentKind)) { await _AddAsync(folder); }
		}
		return rval;
	}


	/// <summary>Gets the user schemas of the server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the server item and the user schemas in it.</returns>
	internal static async Task<(ICatalogItem Server, List<ICatalogItem> Schemas)> _GetSchemasAsync(ICatalog catalog, CancellationToken cancellationToken)
	{
		OracleServerItem server = catalog.Items.OfType<OracleServerItem>().First();
		return (server, (await server.GetChildrenAsync(cancellationToken)).Where(_EditorCommand._IsUserSchema).ToList());
	}


	/// <summary>Gets the users, roles, profiles and tablespaces that can be exported, in the order of their folders.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the folders with their objects, folders without such objects are left out; NULL if the user may not
	///          read them.</returns>
	internal static async Task<List<(CatalogFolder Folder, List<ICatalogItem> Items)>?> _GetServerObjectsAsync(ICatalog catalog, CancellationToken cancellationToken)
	{
		if(!await OracleExporter.CanExportServerObjectsAsync(catalog, cancellationToken)) { return null; }

		List<(CatalogFolder Folder, List<ICatalogItem> Items)> rval = [];
		foreach(CatalogFolder i in catalog.Items.OfType<CatalogFolder>().Where(_IsServerFolder))
		{
			List<ICatalogItem> items = (await i.GetChildrenAsync(cancellationToken)).Where(OracleExporter.IsExportable).ToList();
			if(items.Count > 0) { rval.Add((i, items)); }
		}
		return rval;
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
	/// <remarks>Available for user schemas, their folders of objects that can be exported and the objects in them, and for the
	///          server, the folders of users, roles, profiles and tablespaces and the objects in them that can be exported.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((_GetSchema(item) is not null) || _IsServerItem(item));
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		ICatalog catalog = context.Item.Catalog;
		List<(CatalogFolder Folder, List<ICatalogItem> Items)>? server = await _GetServerObjectsAsync(catalog, context.CancellationToken);
		if(_GetSchema(context.Item) is OracleSchemaItem schema)
		{
			List<ICatalogItem> objects = await _GetObjectsAsync(schema, context.CancellationToken);
			using _ExportEditor editor = new(catalog, schema, objects, null, (server ?? []), ((context.Item is OracleSchemaItem) ? null : context.Item), context);
			return CatalogTaskDialog.Show(editor, context);
		}

		if(!_IsServerItem(context.Item)) { throw new InvalidOperationException("The item cannot be exported."); }
		if((server is null) && (context.Item is not OracleServerItem))
		{
			throw new InvalidOperationException("oracle:export.error.noright".LookUp("Exporting users, roles, profiles and tablespaces requires the role SELECT_CATALOG_ROLE."));
		}
		using _ExportEditor serverEditor = new(catalog, null, [], await _GetSchemasAsync(catalog, context.CancellationToken), (server ?? []),
											   ((context.Item is OracleServerItem) ? null : context.Item), context);
		return CatalogTaskDialog.Show(serverEditor, context);
	}
}
