namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Export… for SQL Server databases, user schemas, their folders and their objects.</summary>
/// <remarks>The window shows the objects of all user schemas of the database; the item of the command is checked: all objects
///          for a database, the objects of a schema or a folder, or one object. System databases and system objects are not
///          exported.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _ExportCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a database can be exported: it can be accessed and is no system database.</summary>
	/// <param name="database">Database.</param>
	/// <returns>Returns TRUE if the database can be exported.</returns>
	private static bool _IsExportable(SqlServerDatabaseItem? database)
	{
		return ((database is not null) && database.IsAccessible && (!database.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets the user schema of an item: the schema itself, the schema of one of its folders, or the schema of an object in
	///          one of its folders.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the schema, NULL if the item is not in a user schema or is a system object.</returns>
	/// <remarks>Columns, indexes, triggers and the other objects of tables are not in the folders of a schema.</remarks>
	private static SqlServerSchemaItem? _GetSchema(ICatalogItem? item)
	{
		if(item?.Flags.HasFlag(CatalogItemFlag.SYSTEM) == true) { return null; }
		if(item is SqlServerTableItem or SqlServerSynonymItem or SqlServerObjectItem) { item = item.Parent; }
		while(item is CatalogFolder) { item = item.Parent; }

		return ((_EditorCommand._IsUserSchema(item) && _IsExportable(((SqlServerSchemaItem) item!).Database)) ? (SqlServerSchemaItem) item : null);
	}


	/// <summary>Gets the database of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the database, NULL if the command is not available for the item.</returns>
	private static SqlServerDatabaseItem? _GetDatabase(ICatalogItem item)
	{
		if(item is SqlServerDatabaseItem rval) { return (_IsExportable(rval) ? rval : null); }
		if(item is not (SqlServerSchemaItem or CatalogFolder or SqlServerTableItem or SqlServerSynonymItem or SqlServerObjectItem)) { return null; }
		return _GetSchema(item)?.Database;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the objects of a schema that can be exported, in the order of its folders.</summary>
	/// <param name="schema">Schema.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects; system objects are left out.</returns>
	internal static async Task<List<ICatalogItem>> _GetObjectsAsync(ICatalogItem schema, CancellationToken cancellationToken)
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
			if(i is CatalogFolder) { await _AddAsync(i); }
		}
		return rval;
	}


	/// <summary>Gets the user schemas of a database.</summary>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the schemas.</returns>
	internal static async Task<List<SqlServerSchemaItem>> _GetSchemasAsync(SqlServerDatabaseItem database, CancellationToken cancellationToken)
	{
		return (await database.GetChildrenAsync(cancellationToken)).Where(_EditorCommand._IsUserSchema).Cast<SqlServerSchemaItem>().ToList();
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
	/// <remarks>Available for databases that are no system databases, their user schemas, the folders of these schemas and the
	///          objects in these folders.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (_GetDatabase(item) is not null);
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqlServerDatabaseItem database = (_GetDatabase(context.Item) ?? throw new InvalidOperationException("The item has no database."));
		List<(ICatalogItem Group, List<ICatalogItem> Objects)> groups = [];
		foreach(SqlServerSchemaItem i in await _GetSchemasAsync(database, context.CancellationToken))
		{
			groups.Add((i, await _GetObjectsAsync(i, context.CancellationToken)));
		}

		using _ExportEditor editor = new(database, groups, ((context.Item is SqlServerDatabaseItem) ? null : context.Item), context);
		return CatalogTaskDialog.Show(editor, context);
	}
}
