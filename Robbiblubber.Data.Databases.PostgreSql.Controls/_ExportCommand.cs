namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Export… for PostgreSQL databases, user schemas, their folders and their objects.</summary>
/// <remarks>The window shows the objects of all user schemas of the database and its extensions; the item of the command is checked:
///          all objects and extensions for a database, the objects of a schema or a folder, or one object.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _ExportCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the user schema of an item: the schema itself, the schema of one of its folders, or the schema of an object in
	///          one of its folders.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the schema, NULL if the item is not in a user schema.</returns>
	/// <remarks>Partitions, indexes and triggers are not in the folders of a schema.</remarks>
	private static PostgreSqlSchemaItem? _GetSchema(ICatalogItem? item)
	{
		if(item is PostgreSqlTableItem or PostgreSqlObjectItem) { item = item.Parent; }
		while(item is CatalogFolder) { item = item.Parent; }

		return (_PostgreSqlEditors._IsUserSchema(item) ? (PostgreSqlSchemaItem) item! : null);
	}


	/// <summary>Gets the database of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the database, NULL if the command is not available for the item.</returns>
	private static PostgreSqlDatabaseItem? _GetDatabase(ICatalogItem item)
	{
		if(item is PostgreSqlDatabaseItem rval) { return rval; }
		if((item is not (PostgreSqlSchemaItem or CatalogFolder or PostgreSqlTableItem or PostgreSqlObjectItem)) || (_GetSchema(item) is not PostgreSqlSchemaItem schema)) { return null; }

		ICatalogItem? i = schema.Parent;
		while((i is not null) && (i is not PostgreSqlDatabaseItem)) { i = i.Parent; }
		return (i as PostgreSqlDatabaseItem);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the objects of a schema that can be exported, in the order of its folders.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects.</returns>
	internal static async Task<List<ICatalogItem>> _GetObjectsAsync(ICatalogItem schema, CancellationToken cancellationToken)
	{
		List<ICatalogItem> rval = [];

		async Task _AddAsync(ICatalogItem folder)
		{
			foreach(ICatalogItem i in await folder.GetChildrenAsync(cancellationToken))
			{
				if(i is CatalogFolder) { await _AddAsync(i); }
				else { rval.Add(i); }
			}
		}

		foreach(ICatalogItem i in await schema.GetChildrenAsync(cancellationToken))
		{
			if(i is CatalogFolder) { await _AddAsync(i); }
		}
		return rval;
	}


	/// <summary>Gets the user schemas of a database.</summary>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the schemas.</returns>
	internal static async Task<List<PostgreSqlSchemaItem>> _GetSchemasAsync(PostgreSqlDatabaseItem database, CancellationToken cancellationToken)
	{
		CatalogFolder? folder = await _PostgreSqlEditors._GetFolderAsync(database, CatalogKind.Schema, cancellationToken);
		if(folder is null) { return []; }

		return (await folder.GetChildrenAsync(cancellationToken)).Where(_PostgreSqlEditors._IsUserSchema).Cast<PostgreSqlSchemaItem>().ToList();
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

		PostgreSqlDatabaseItem database = (_GetDatabase(context.Item) ?? throw new InvalidOperationException("The item has no database."));
		List<(ICatalogItem Group, List<ICatalogItem> Objects)> groups = [];
		foreach(PostgreSqlSchemaItem i in await _GetSchemasAsync(database, context.CancellationToken))
		{
			groups.Add((i, await _GetObjectsAsync(i, context.CancellationToken)));
		}
		if(await _PostgreSqlEditors._GetFolderAsync(database, PostgreSqlKinds.Extension, context.CancellationToken) is CatalogFolder extensions)
		{
			List<ICatalogItem> items = [.. await extensions.GetChildrenAsync(context.CancellationToken)];
			if(items.Count > 0) { groups.Add((extensions, items)); }
		}

		using _ExportEditor editor = new(database, groups, ((context.Item is PostgreSqlDatabaseItem) ? null : context.Item), context);
		return CatalogTaskDialog.Show(editor, context);
	}
}
