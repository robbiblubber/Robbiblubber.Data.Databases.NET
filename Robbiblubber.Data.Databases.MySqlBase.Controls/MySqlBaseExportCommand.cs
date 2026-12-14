namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class provides a base implementation for the command Export… of the providers of the MySQL family: for the
///          server, user databases, their folders and their objects.</summary>
/// <remarks><para>For the server, the window shows the objects of all user databases, one group per database, and checks the
///          default database of the connection, or all databases if there is none. For a database, a folder or an object, it
///          shows the objects of the database and checks the item of the command.</para>
///          <para>Derived classes are marked with <see cref="CatalogCommandAttribute"/> for their provider.</para></remarks>
[SupportedOSPlatform("windows")]
public abstract class MySqlBaseExportCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	protected MySqlBaseExportCommand()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an item is a database that is not a system database.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE for user databases.</returns>
	private static bool _IsUserDatabase(ICatalogItem? item)
	{
		return ((item is MySqlBaseDatabaseItem database) && (!database.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets if an item can be exported as object of a database.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE for tables, views, sequences, functions, procedures and events.</returns>
	private static bool _IsObject(ICatalogItem item)
	{
		return item switch
		{
			MySqlBaseTableItem table => (((table.Kind == CatalogKind.Table) || (table.Kind == CatalogKind.View)) && (table.TableType != "SYSTEM VIEW")),
			MySqlBaseObjectItem obj => ((obj.Kind == CatalogKind.Sequence) || (obj.Kind == CatalogKind.Function) || (obj.Kind == CatalogKind.Procedure) || (obj.Kind == MySqlBaseKinds.Event)),
			_ => false
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the user database of an item: the database itself, the database of one of its folders, or the database of an
	///          object in one of its folders.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the database, NULL if the item is none of these.</returns>
	/// <remarks>Triggers, columns and other children of tables are not in the folders of a database.</remarks>
	internal static MySqlBaseDatabaseItem? _GetDatabase(ICatalogItem? item)
	{
		if((item is not null) && _IsObject(item)) { item = item.Parent; }
		if((item is CatalogFolder) && (item.Parent is MySqlBaseDatabaseItem)) { item = item.Parent; }

		return (_IsUserDatabase(item) ? (MySqlBaseDatabaseItem) item! : null);
	}


	/// <summary>Gets the user databases of a server.</summary>
	/// <param name="server">Server.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the databases.</returns>
	internal static async Task<List<MySqlBaseDatabaseItem>> _GetDatabasesAsync(MySqlBaseServerItem server, CancellationToken cancellationToken)
	{
		return (await server.GetChildrenAsync(cancellationToken)).Where(_IsUserDatabase).Cast<MySqlBaseDatabaseItem>().ToList();
	}


	/// <summary>Gets the objects of a database that can be exported, in the order of its folders.</summary>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects.</returns>
	internal static async Task<List<ICatalogItem>> _GetObjectsAsync(MySqlBaseDatabaseItem database, CancellationToken cancellationToken)
	{
		List<ICatalogItem> rval = [];
		foreach(ICatalogItem i in await database.GetChildrenAsync(cancellationToken))
		{
			if(i is not CatalogFolder) { continue; }
			rval.AddRange((await i.GetChildrenAsync(cancellationToken)).Where(_IsObject));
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
	/// <remarks>Available for the server, user databases, their folders and the objects in their folders.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is MySqlBaseServerItem) || (_GetDatabase(item) is not null));
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		List<(MySqlBaseDatabaseItem Group, List<ICatalogItem> Objects)> groups = [];
		string name;
		if(context.Item is MySqlBaseServerItem server)
		{
			foreach(MySqlBaseDatabaseItem i in await _GetDatabasesAsync(server, context.CancellationToken))
			{
				groups.Add((i, await _GetObjectsAsync(i, context.CancellationToken)));
			}
			name = server.DisplayName;
		}
		else
		{
			MySqlBaseDatabaseItem database = (_GetDatabase(context.Item) ?? throw new InvalidOperationException("The item has no database."));
			groups.Add((database, await _GetObjectsAsync(database, context.CancellationToken)));
			name = database.DisplayName;
		}

		using _ExportEditor editor = new((MySqlBaseCatalog) context.Item.Catalog, name, groups, ((context.Item is MySqlBaseServerItem) ? null : context.Item), context);
		return CatalogTaskDialog.Show(editor, context);
	}
}
