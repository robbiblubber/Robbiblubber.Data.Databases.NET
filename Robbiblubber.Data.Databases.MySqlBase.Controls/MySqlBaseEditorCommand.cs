namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class provides a base implementation for the commands of the providers of the MySQL family that show an object
///          editor, for example New › Table… or Properties… of an index.</summary>
/// <remarks><para>The key of the command decides what it does and where it is available:</para>
///          <list type="bullet">
///            <item><c>new.table</c>: New › Table… for user databases and their "Tables" folder.</item>
///            <item><c>properties.table</c>, <c>properties.column</c> and <c>properties.constraint</c>: Properties… of user tables,
///                  their columns and their constraints; the table editor shows the column or constraint.</item>
///            <item><c>new.column</c>, <c>new.unique</c>, <c>new.check</c> and <c>new.foreignkey</c>: New › Column…, Unique Key…,
///                  Check Constraint… and Foreign Key… for user tables and their "Columns" or "Constraints" folder.</item>
///            <item><c>new.index</c> and <c>properties.index</c>: New › Index… for user tables and their "Indexes" folder,
///                  Properties… of their indexes.</item>
///            <item><c>new.trigger</c> and <c>properties.trigger</c>: New › Trigger… for user tables and their "Triggers"
///                  folder, Properties… of their triggers.</item>
///            <item><c>new.view</c>, <c>new.function</c>, <c>new.procedure</c>, <c>new.event</c> and <c>new.sequence</c>
///                  (MariaDB): New › View…, Function…, Procedure…, Event… and Sequence… for user databases and their folder of
///                  the kind; <c>properties.view</c>, <c>properties.function</c>, <c>properties.procedure</c>,
///                  <c>properties.event</c> and <c>properties.sequence</c>: Properties… of these objects.</item>
///            <item><c>new.user</c> and <c>new.role</c>: New › User… and Role… for the server, the folders "Users" and "Roles" and their
///                  accounts; <c>properties.user</c> and <c>properties.role</c>: Properties… of users and roles.</item>
///            <item><c>privileges</c>: Privileges… of the server, user databases, their tables, views, sequences, columns,
///                  functions and procedures (<see cref="MySqlBasePrivileges"/>).</item>
///            <item><c>grantwizard</c>: Grant Wizard… of user databases and their folders of tables, views, sequences, functions
///                  and procedures (<see cref="MySqlBaseGrantWizard"/>); from a folder, its objects are selected.</item>
///            <item><c>statistics</c>: Statistics… of the server and user databases: the window with the sizes and the use of the
///                  tables and indexes (<see cref="MySqlBaseStatistics"/>); it is not modal.</item>
///          </list>
///          <para>Derived classes pass the key and are marked with <see cref="CatalogCommandAttribute"/> for their provider.</para></remarks>
[SupportedOSPlatform("windows")]
public abstract class MySqlBaseEditorCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Kinds, locale symbols, default texts and orders of the commands by their key.</summary>
	private static readonly Dictionary<string, (CatalogCommandKind Kind, string Symbol, string Text, int Order)> _Commands = new()
	{
		["new.table"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.table", "Ta&ble…", 5),
		["properties.table"] = (CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10),
		["new.column"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.column", "&Column…", 20),
		["properties.column"] = (CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 20),
		["new.unique"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.unique", "&Unique Key…", 22),
		["new.check"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.check", "C&heck Constraint…", 23),
		["new.foreignkey"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.foreignkey", "&Foreign Key…", 24),
		["properties.constraint"] = (CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 20),
		["new.index"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.index", "&Index…", 50),
		["properties.index"] = (CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10),
		["new.view"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.view", "&View…", 10),
		["properties.view"] = (CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10),
		["new.sequence"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.sequence", "&Sequence…", 15),
		["properties.sequence"] = (CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10),
		["new.function"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.function", "&Function…", 30),
		["properties.function"] = (CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10),
		["new.procedure"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.procedure", "&Procedure…", 35),
		["properties.procedure"] = (CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10),
		["new.trigger"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.trigger", "&Trigger…", 40),
		["properties.trigger"] = (CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10),
		["new.event"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.event", "&Event…", 45),
		["properties.event"] = (CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10),
		["new.user"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.user", "&User…", 60),
		["properties.user"] = (CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10),
		["new.role"] = (CatalogCommandKind.NEW, "mysqlbase:command.new.role", "&Role…", 61),
		["properties.role"] = (CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10),
		["privileges"] = (CatalogCommandKind.PRIVILEGES, "mysqlbase:command.privileges", "Pri&vileges…", 10),
		["grantwizard"] = (CatalogCommandKind.PRIVILEGES, "mysqlbase:command.grantwizard", "&Grant Wizard…", 15),
		["statistics"] = (CatalogCommandKind.MONITOR, "mysqlbase:command.statistics", "S&tatistics…", 11)
	};

	/// <summary>Content kinds of the folders that the grant wizard is available for.</summary>
	private static readonly CatalogKind[] _WizardKinds = [CatalogKind.Table, CatalogKind.View, CatalogKind.Sequence, CatalogKind.Function, CatalogKind.Procedure];

	/// <summary>Kinds of the objects of the commands that work on objects of a database, by their key.</summary>
	private static readonly Dictionary<string, CatalogKind> _DatabaseKinds = new()
	{
		["new.view"] = CatalogKind.View,
		["properties.view"] = CatalogKind.View,
		["new.sequence"] = CatalogKind.Sequence,
		["properties.sequence"] = CatalogKind.Sequence,
		["new.function"] = CatalogKind.Function,
		["properties.function"] = CatalogKind.Function,
		["new.procedure"] = CatalogKind.Procedure,
		["properties.procedure"] = CatalogKind.Procedure,
		["properties.trigger"] = CatalogKind.Trigger,
		["new.event"] = MySqlBaseKinds.Event,
		["properties.event"] = MySqlBaseKinds.Event
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Locale symbol of the text.</summary>
	private readonly string _Symbol;

	/// <summary>Default text.</summary>
	private readonly string _DefaultText;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Key: <c>new.table</c>, <c>properties.table</c>, <c>new.column</c>, <c>properties.column</c>,
	///                   <c>new.unique</c>, <c>new.check</c>, <c>new.foreignkey</c>, <c>properties.constraint</c>,
	///                   <c>new.index</c>, <c>properties.index</c>, <c>new.trigger</c>, <c>properties.trigger</c>, <c>new.view</c>,
	///                   <c>properties.view</c>, <c>new.function</c>, <c>properties.function</c>, <c>new.procedure</c>,
	///                   <c>properties.procedure</c>, <c>new.event</c>, <c>properties.event</c>, <c>new.sequence</c>,
	///                   <c>properties.sequence</c>, <c>new.user</c>, <c>properties.user</c>, <c>new.role</c>,
	///                   <c>properties.role</c>, <c>privileges</c>, <c>grantwizard</c> or <c>statistics</c>.</param>
	/// <exception cref="ArgumentException">Thrown when there is no command with the key.</exception>
	protected MySqlBaseEditorCommand(string key)
	{
		if(!_Commands.TryGetValue(key, out (CatalogCommandKind Kind, string Symbol, string Text, int Order) command)) { throw new ArgumentException("There is no editor command " + key + ".", nameof(key)); }

		Key = key;
		Kind = command.Kind;
		Order = command.Order;
		_Symbol = command.Symbol;
		_DefaultText = command.Text;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database that a new table is created in.</summary>
	/// <param name="item">Item: a database or its "Tables" folder.</param>
	/// <returns>Returns the user database, NULL if the item is none of these.</returns>
	private static MySqlBaseDatabaseItem? _GetDatabase(ICatalogItem item)
	{
		ICatalogItem? rval = item switch
		{
			MySqlBaseDatabaseItem d => d,
			CatalogFolder f when (f.ContentKind == CatalogKind.Table) => f.Parent,
			_ => null
		};
		return (_MySqlBaseEditors._IsUserDatabase(rval) ? (MySqlBaseDatabaseItem) rval! : null);
	}


	/// <summary>Gets the database that a new object of a kind is created in.</summary>
	/// <param name="item">Item: a database or its folder of the kind.</param>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns the user database, NULL if the item is none of these.</returns>
	private static MySqlBaseDatabaseItem? _GetDatabase(ICatalogItem item, CatalogKind kind)
	{
		ICatalogItem? rval = item switch
		{
			MySqlBaseDatabaseItem d => d,
			CatalogFolder f when (f.ContentKind == kind) => f.Parent,
			_ => null
		};
		return (_MySqlBaseEditors._IsUserDatabase(rval) ? (MySqlBaseDatabaseItem) rval! : null);
	}


	/// <summary>Gets if an item is an object of a kind outside the system databases.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns TRUE for views (tables of the kind) and other objects of the kind that are not system objects.</returns>
	private static bool _IsUserObject(ICatalogItem item, CatalogKind kind)
	{
		if(item.Kind != kind) { return false; }
		if(kind == CatalogKind.View) { return ((item is MySqlBaseTableItem) && (!item.Flags.HasFlag(CatalogItemFlag.SYSTEM))); }
		return ((item is MySqlBaseObjectItem) && (!item.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <summary>Gets if an item is the folder of a kind of accounts or one of its accounts.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Kind: <see cref="CatalogKind.User"/> or <see cref="CatalogKind.Role"/>.</param>
	/// <returns>Returns TRUE for the server, the folder "Users" or "Roles" and their accounts.</returns>
	private static bool _IsAccountPlace(ICatalogItem item, CatalogKind kind)
	{
		return ((item is MySqlBaseServerItem) || ((item is CatalogFolder f) && (f.ContentKind == kind)) || ((item is MySqlBaseAccountItem) && (item.Kind == kind)));
	}


	/// <summary>Gets the database and the selected kind of the grant wizard.</summary>
	/// <param name="item">Item: a user database or one of its folders of tables, views, sequences, functions or procedures.</param>
	/// <returns>Returns the database and the content kind of the folder (NULL for the database itself); NULL if the grant wizard
	///          is not available for the item.</returns>
	private static (MySqlBaseDatabaseItem Database, CatalogKind? Kind)? _GetWizardTarget(ICatalogItem item)
	{
		if(item is MySqlBaseDatabaseItem) { return (_MySqlBaseEditors._IsUserDatabase(item) ? ((MySqlBaseDatabaseItem) item, null) : null); }
		if((item is CatalogFolder folder) && _WizardKinds.Contains(folder.ContentKind) && _MySqlBaseEditors._IsUserDatabase(folder.Parent))
		{
			return ((MySqlBaseDatabaseItem) folder.Parent!, folder.ContentKind);
		}
		return null;
	}


	/// <summary>Gets the table of an item for the commands of the "New" submenu: the table itself or one of its folders.</summary>
	/// <param name="item">Item.</param>
	/// <param name="contentKind">Content kind of the folder.</param>
	/// <returns>Returns the user table, NULL if there is none.</returns>
	private static MySqlBaseTableItem? _GetNewTable(ICatalogItem item, CatalogKind contentKind)
	{
		return ((item is MySqlBaseTableItem or CatalogFolder) ? _MySqlBaseEditors._GetTable(item, contentKind) : null);
	}


	/// <summary>Gets the index of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the index if it belongs to a user table, otherwise NULL.</returns>
	private static MySqlBaseObjectItem? _GetIndex(ICatalogItem item)
	{
		return (((item is MySqlBaseObjectItem index) && (index.Kind == CatalogKind.Index) && _MySqlBaseEditors._IsUserTable(_MySqlBaseEditors._GetOwner(index))) ? index : null);
	}


	/// <summary>Gets the table of an item that the command works on.</summary>
	/// <param name="key">Key of the command.</param>
	/// <param name="item">Item.</param>
	/// <returns>Returns the table, NULL if the command is not available for the item.</returns>
	private static MySqlBaseTableItem? _GetTable(string key, ICatalogItem item)
	{
		return key switch
		{
			"properties.table" => (_MySqlBaseEditors._IsUserTable(item) ? (MySqlBaseTableItem) item : null),
			"properties.column" => ((item is MySqlBaseColumnItem) ? _MySqlBaseEditors._GetTable(item, CatalogKind.Column) : null),
			"properties.constraint" => ((item is MySqlBaseConstraintItem) ? _MySqlBaseEditors._GetTable(item, CatalogKind.Constraint) : null),
			"new.column" => _GetNewTable(item, CatalogKind.Column),
			"new.unique" or "new.foreignkey" => _GetNewTable(item, CatalogKind.Constraint),
			"new.check" => ((((MySqlBaseCatalog) item.Catalog).Features.SupportsCheckConstraints) ? _GetNewTable(item, CatalogKind.Constraint) : null),
			"new.index" => _GetNewTable(item, CatalogKind.Index),
			"new.trigger" => _GetNewTable(item, CatalogKind.Trigger),
			_ => null
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get;
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get;
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return _Symbol.LookUp(_DefaultText); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get;
	}


	/// <inheritdoc/>
	public bool IsAvailable(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		if(item.Catalog is not MySqlBaseCatalog catalog) { return false; }

		if(_DatabaseKinds.TryGetValue(Key, out CatalogKind kind))
		{
			if((kind == CatalogKind.Sequence) && (!catalog.Features.SupportsSequences)) { return false; }
			return (Key.StartsWith("new.", StringComparison.Ordinal) ? (_GetDatabase(item, kind) is not null) : _IsUserObject(item, kind));
		}

		return Key switch
		{
			"new.user" => _IsAccountPlace(item, CatalogKind.User),
			"new.role" => _IsAccountPlace(item, CatalogKind.Role),
			"properties.user" => ((item is MySqlBaseAccountItem u) && (u.Kind == CatalogKind.User)),
			"properties.role" => ((item is MySqlBaseAccountItem r) && (r.Kind == CatalogKind.Role)),
			"privileges" => MySqlBasePrivileges.HasPrivileges(item),
			"grantwizard" => (_GetWizardTarget(item) is not null),
			"statistics" => ((item is MySqlBaseServerItem) || _MySqlBaseEditors._IsUserDatabase(item)),
			"new.table" => (_GetDatabase(item) is not null),
			"properties.index" => (_GetIndex(item) is not null),
			_ => (_GetTable(Key, item) is not null)
		};
	}


	/// <inheritdoc/>
	/// <exception cref="InvalidOperationException">Thrown when the command is not available for the item or the object no longer
	///                                              exists.</exception>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		if(!IsAvailable(context.Item)) { throw new InvalidOperationException("The command is not available for the item."); }

		if(Key == "new.table")
		{
			MySqlBaseDatabaseItem database = _GetDatabase(context.Item)!;
			CatalogFolder? folder = ((context.Item as CatalogFolder) ?? await _MySqlBaseEditors._GetFolderAsync(database, CatalogKind.Table, context.CancellationToken));
			return await _TableEditor._CreateAsync(database, folder, context);
		}
		if(Key == "properties.index") { return await _IndexEditor._EditAsync(_GetIndex(context.Item)!, context); }
		if(Key is "new.user" or "new.role") { return await _AccountEditor._CreateAsync((MySqlBaseCatalog) context.Item.Catalog, (Key == "new.role"), context); }
		if(Key is "properties.user" or "properties.role") { return await _AccountEditor._EditAsync((MySqlBaseAccountItem) context.Item, context); }
		if(Key == "statistics")
		{
			_StatisticsWindow._Show(context.Item, context);
			return CatalogCommandResult.None;
		}
		if(Key == "privileges") { return await _PrivilegesEditor._EditAsync(context.Item, context); }
		if(Key == "grantwizard")
		{
			(MySqlBaseDatabaseItem database, CatalogKind? selected) = _GetWizardTarget(context.Item)!.Value;
			MySqlBaseGrantWizard wizard = await MySqlBaseGrantWizard.LoadAsync(database.Catalog, database.Name, context.CancellationToken);
			using _GrantWizardEditor editor = new(database.Catalog, wizard, selected);
			return CatalogObjectDialog.Show(editor, context);
		}

		if(_DatabaseKinds.TryGetValue(Key, out CatalogKind kind))
		{
			if(Key.StartsWith("new.", StringComparison.Ordinal))
			{
				MySqlBaseDatabaseItem db = _GetDatabase(context.Item, kind)!;
				if(kind == CatalogKind.View) { return await _ViewEditor._CreateAsync(db, context); }
				if(kind == CatalogKind.Sequence) { return await _SequenceEditor._CreateAsync(db, context); }
				if(kind == MySqlBaseKinds.Event) { return await _EventEditor._CreateAsync(db, context); }
				return await _RoutineEditor._CreateAsync(db, (kind == CatalogKind.Function), context);
			}

			if(kind == CatalogKind.View) { return await _ViewEditor._EditAsync((MySqlBaseTableItem) context.Item, context); }
			MySqlBaseObjectItem item = (MySqlBaseObjectItem) context.Item;
			if(kind == CatalogKind.Sequence) { return await _SequenceEditor._EditAsync(item, context); }
			if(kind == MySqlBaseKinds.Event) { return await _EventEditor._EditAsync(item, context); }
			if(kind == CatalogKind.Trigger) { return await _TriggerEditor._EditAsync(item, context); }
			return await _RoutineEditor._EditAsync(item, context);
		}

		MySqlBaseTableItem table = _GetTable(Key, context.Item)!;
		switch(Key)
		{
			case "new.index": return await _IndexEditor._CreateAsync(table, context);
			case "new.trigger": return await _TriggerEditor._CreateAsync(table, context);
			case "properties.column": return await _TableEditor._EditAsync(table, context, column: context.Item.Name);
			case "new.column": return await _TableEditor._EditAsync(table, context, newColumn: true);
			case "new.unique": return await _TableEditor._EditAsync(table, context, newConstraint: CatalogConstraintType.UNIQUE);
			case "new.check": return await _TableEditor._EditAsync(table, context, newConstraint: CatalogConstraintType.CHECK);
			case "new.foreignkey": return await _TableEditor._EditAsync(table, context, newConstraint: CatalogConstraintType.FOREIGN_KEY);
			case "properties.constraint":
				MySqlBaseConstraintItem constraint = (MySqlBaseConstraintItem) context.Item;
				if(constraint.ConstraintType == CatalogConstraintType.PRIMARY_KEY) { return await _TableEditor._EditAsync(table, context, column: constraint.Columns.FirstOrDefault()); }
				return await _TableEditor._EditAsync(table, context, constraint: constraint.Name);
			default: return await _TableEditor._EditAsync(table, context);
		}
	}
}
