namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class creates the actions of the items of a SQL Server catalog.</summary>
/// <remarks>Statements on objects of other databases than the home database are sent through
///          <c>[database].sys.sp_executesql</c>; renames use <c>sp_rename</c> of the database.</remarks>
internal static class _SqlServerActions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of objects listed in a notice.</summary>
	private const int _MAX_LISTED = 25;

	/// <summary>Options of drop actions.</summary>
	private const CatalogActionOption _DROP_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT);

	/// <summary>Options of drop actions of objects of tables.</summary>
	private const CatalogActionOption _DROP_PART_OPTIONS = (_DROP_OPTIONS | CatalogActionOption.REFRESH_OWNER);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Appends a list of objects to a notice.</summary>
	/// <param name="text">Notice.</param>
	/// <param name="header">Header of the list.</param>
	/// <param name="objects">Objects.</param>
	private static void _AppendList(StringBuilder text, string header, IReadOnlyList<string> objects)
	{
		if(objects.Count == 0) { return; }

		if(text.Length > 0) { text.Append("\n\n"); }
		text.Append(header).Append('\n');
		foreach(string i in objects.Take(_MAX_LISTED)) { text.Append("\n• ").Append(i); }
		if(objects.Count > _MAX_LISTED)
		{
			text.Append("\n… ").Append("sqlserver:notice.more".LookUp("and $n more", ("n", (objects.Count - _MAX_LISTED).ToString(CultureInfo.CurrentCulture))));
		}
	}


	/// <summary>Gets a fixed notice.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the function that returns the notice.</returns>
	private static Func<ICatalogItem, CancellationToken, Task<string?>> _Notice(string text)
	{
		return (m, n) => Task.FromResult<string?>(text);
	}


	/// <summary>Gets the notice for dropping or truncating a table or dropping a view: the tables that refer to it with foreign keys
	///          and the objects that use it.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="truncate">Determines if the table is truncated.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice, NULL if nothing refers to the table.</returns>
	private static async Task<string?> _GetTableNoticeAsync(SqlServerTableItem table, bool truncate, CancellationToken cancellationToken)
	{
		string id = table.ObjectId.ToString(CultureInfo.InvariantCulture);
		List<object?[]> keys = ((table.Kind == CatalogKind.Table) ? await table.Database._QueryAsync("SELECT DISTINCT SCHEMA_NAME(o.schema_id), o.name FROM sys.foreign_keys f " +
																									 "JOIN sys.objects o ON o.object_id = f.parent_object_id WHERE f.referenced_object_id = " +
																									 id + " AND f.parent_object_id <> " + id + " ORDER BY 1, 2", cancellationToken).ConfigureAwait(false) : []);
		List<object?[]> users = (truncate ? [] : await table.Database._QueryAsync("SELECT DISTINCT SCHEMA_NAME(o.schema_id), o.name, o.type, OBJECTPROPERTY(o.object_id, 'IsSchemaBound') " +
																				   "FROM sys.sql_expression_dependencies d JOIN sys.objects o ON o.object_id = d.referencing_id " +
																				   "WHERE d.referenced_id = " + id + " AND d.referencing_id <> " + id + " ORDER BY 1, 2",
																				   cancellationToken).ConfigureAwait(false));
		StringBuilder rval = new();
		if(table.TemporalType == 2)
		{
			rval.Append(truncate ? "sqlserver:notice.temporal.truncate".LookUp("The table is system-versioned: truncating it fails while system versioning is on.")
								 : "sqlserver:notice.temporal.drop".LookUp("The table is system-versioned: dropping it fails while system versioning is on."));
		}
		_AppendList(rval, (truncate ? "sqlserver:notice.foreignkeys.truncate".LookUp("The following tables refer to it with foreign keys, so it cannot be truncated:")
									: "sqlserver:notice.foreignkeys".LookUp("The following tables refer to it with foreign keys, so the statement fails while they exist:")),
					keys.Select(m => SqlServerCatalog._Qualify(SqlServerCatalog._String(m[0])!, SqlServerCatalog._String(m[1])!)).ToList());
		_AppendList(rval, "sqlserver:notice.schemabound".LookUp("The following objects are bound to it, so the statement fails while they exist:"),
					users.Where(m => SqlServerCatalog._Bool(m[3])).Select(m => SqlServerCatalog._Qualify(SqlServerCatalog._String(m[0])!, SqlServerCatalog._String(m[1])!) + " (" +
																			  SqlServerObjectItem._GetTypeText(SqlServerCatalog._String(m[2])?.Trim() ?? string.Empty) + ")").ToList());
		_AppendList(rval, "sqlserver:notice.dependents".LookUp("The following objects use it and fail once it is gone:"),
					users.Where(m => !SqlServerCatalog._Bool(m[3])).Select(m => SqlServerCatalog._Qualify(SqlServerCatalog._String(m[0])!, SqlServerCatalog._String(m[1])!) + " (" +
																			   SqlServerObjectItem._GetTypeText(SqlServerCatalog._String(m[2])?.Trim() ?? string.Empty) + ")").ToList());
		return ((rval.Length == 0) ? null : rval.ToString());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a drop action.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="options">Options.</param>
	/// <param name="notice">Function that gets the notice, NULL for none.</param>
	/// <param name="related">Function that gets the related items, NULL for none.</param>
	/// <returns>Returns the action.</returns>
	internal static CatalogSqlAction _Drop(string statement, CatalogActionOption options = _DROP_OPTIONS, Func<ICatalogItem, CancellationToken, Task<string?>>? notice = null,
										   Func<ICatalogItem, CancellationToken, Task<IReadOnlyList<ICatalogItem>>>? related = null)
	{
		return new CatalogSqlAction("drop", "databases:action.drop", "Drop", options, m => statement, notice, related);
	}


	/// <summary>Creates the action that enables or disables an object.</summary>
	/// <param name="enabled">Determines if the object is enabled.</param>
	/// <param name="enable">Statement that enables the object.</param>
	/// <param name="disable">Statement that disables the object.</param>
	/// <param name="notice">Function that gets the notice for disabling, NULL for none.</param>
	/// <returns>Returns the action: disable for an enabled object, otherwise enable.</returns>
	internal static CatalogSqlAction _Switch(bool enabled, string enable, string disable, Func<ICatalogItem, CancellationToken, Task<string?>>? notice = null)
	{
		return (enabled ? new CatalogSqlAction("disable", "sqlserver:action.disable", "Disable", ((notice is null) ? CatalogActionOption.REFRESH_PARENT : (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_PARENT)),
											   m => disable, notice)
						: new CatalogSqlAction("enable", "sqlserver:action.enable", "Enable", CatalogActionOption.REFRESH_PARENT, m => enable));
	}


	/// <summary>Gets the statement that renames an object with <c>sp_rename</c>.</summary>
	/// <param name="database">Database.</param>
	/// <param name="objectName">Current name, qualified as <c>sp_rename</c> expects it.</param>
	/// <param name="name">New name.</param>
	/// <param name="type">Type for <c>sp_rename</c>, for example <c>COLUMN</c>; NULL for objects.</param>
	/// <returns>Returns the statement.</returns>
	internal static string _SpRename(SqlServerDatabaseItem database, string objectName, string name, string? type = null)
	{
		return ("EXEC " + (database.IsHome ? string.Empty : (SqlServerCatalog._Quote(database.Name) + ".")) + "sys.sp_rename " + SqlServerCatalog._Literal(objectName) + ", " +
				SqlServerCatalog._Literal(name) + ((type is null) ? string.Empty : (", " + SqlServerCatalog._Literal(type))));
	}


	/// <summary>Gets the actions of a table or view.</summary>
	/// <param name="table">Table or view.</param>
	/// <returns>Returns the actions.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForTable(SqlServerTableItem table)
	{
		if(table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		SqlServerDatabaseItem db = table.Database;
		string name = table.LocalName;
		if(table.Kind == CatalogKind.View) { return [_Drop(db._Wrap("DROP VIEW " + name), notice: (m, n) => _GetTableNoticeAsync(table, false, n))]; }
		if(table.IsExternal) { return [_Drop(db._Wrap("DROP EXTERNAL TABLE " + name))]; }

		return [_Drop(db._Wrap("DROP TABLE " + name), notice: (m, n) => _GetTableNoticeAsync(table, false, n)),
				new CatalogSqlAction("truncate", "databases:action.truncate", "Truncate", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_ITEM),
									 m => db._Wrap("TRUNCATE TABLE " + name), (m, n) => _GetTableNoticeAsync(table, true, n)),
				new CatalogSqlAction("rebuild", "sqlserver:action.rebuild", "Rebuild", (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_ITEM), m => db._Wrap("ALTER TABLE " + name + " REBUILD"),
									 _Notice("sqlserver:notice.rebuild.table".LookUp("The table and its indexes are built again; this can take a while for large tables.")))];
	}


	/// <summary>Gets the actions of a column.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the actions.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForColumn(SqlServerColumnItem column)
	{
		if((column.Table.Kind != CatalogKind.Table) || column.Table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		return [_Drop(column.Table.Database._Wrap("ALTER TABLE " + column.Table.LocalName + " DROP COLUMN " + SqlServerCatalog._Quote(column.Name)), _DROP_PART_OPTIONS)];
	}


	/// <summary>Gets the actions of a constraint.</summary>
	/// <param name="constraint">Constraint.</param>
	/// <returns>Returns the actions; foreign keys and check constraints can be enabled and disabled.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForConstraint(SqlServerConstraintItem constraint)
	{
		if(constraint.Table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		SqlServerDatabaseItem db = constraint.Table.Database;
		string alter = ("ALTER TABLE " + constraint.Table.LocalName + " "), name = SqlServerCatalog._Quote(constraint.Name);
		List<ICatalogAction> rval = [_Drop(db._Wrap(alter + "DROP CONSTRAINT " + name), _DROP_PART_OPTIONS,
										   (constraint.ConstraintType is CatalogConstraintType.PRIMARY_KEY or CatalogConstraintType.UNIQUE)
										   ? _Notice("sqlserver:notice.constraint.drop".LookUp("The index of the constraint is dropped with it. The statement fails while foreign keys refer to it."))
										   : null)];
		if(constraint.ConstraintType is CatalogConstraintType.FOREIGN_KEY or CatalogConstraintType.CHECK)
		{
			rval.Add(_Switch(constraint.IsEnabled, db._Wrap(alter + "WITH CHECK CHECK CONSTRAINT " + name), db._Wrap(alter + "NOCHECK CONSTRAINT " + name)));
		}
		return rval;
	}


	/// <summary>Gets the actions of a default constraint.</summary>
	/// <param name="table">Table.</param>
	/// <param name="name">Name of the constraint.</param>
	/// <returns>Returns the actions.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForDefault(SqlServerTableItem table, string name)
	{
		if(table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		return [_Drop(table.Database._Wrap("ALTER TABLE " + table.LocalName + " DROP CONSTRAINT " + SqlServerCatalog._Quote(name)), _DROP_PART_OPTIONS)];
	}


	/// <summary>Gets the actions of an index.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="name">Name of the index.</param>
	/// <param name="constraint">Determines if the index belongs to a primary key or unique constraint.</param>
	/// <param name="clustered">Determines if the index is clustered.</param>
	/// <param name="enabled">Determines if the index is enabled.</param>
	/// <returns>Returns drop (not for indexes of constraints), rebuild and enable or disable.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForIndex(SqlServerTableItem table, string name, bool constraint, bool clustered, bool enabled)
	{
		if(table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		SqlServerDatabaseItem db = table.Database;
		string on = (SqlServerCatalog._Quote(name) + " ON " + table.LocalName);
		List<ICatalogAction> rval = [];
		if(!constraint) { rval.Add(_Drop(db._Wrap("DROP INDEX " + on), _DROP_PART_OPTIONS)); }
		rval.Add(new CatalogSqlAction("rebuild", "sqlserver:action.rebuild", "Rebuild", (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_PARENT), m => db._Wrap("ALTER INDEX " + on + " REBUILD"),
									  _Notice("sqlserver:notice.rebuild.index".LookUp("The index is built again; this can take a while for large tables."))));
		rval.Add(enabled ? new CatalogSqlAction("disable", "sqlserver:action.disable", "Disable", (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_PARENT),
												m => db._Wrap("ALTER INDEX " + on + " DISABLE"),
												_Notice(clustered ? "sqlserver:notice.disable.clustered".LookUp("The table cannot be read or written while its clustered index is disabled. Rebuilding the index enables it again.")
																  : "sqlserver:notice.disable.index".LookUp("A disabled index is not maintained; rebuilding it enables it again.")))
						 : new CatalogSqlAction("enable", "sqlserver:action.enable", "Enable", CatalogActionOption.REFRESH_PARENT, m => db._Wrap("ALTER INDEX " + on + " REBUILD")));
		return rval;
	}


	/// <summary>Gets the actions of a trigger.</summary>
	/// <param name="database">Database, NULL for a server trigger.</param>
	/// <param name="name">Name of the trigger, qualified with its schema for triggers of tables and views.</param>
	/// <param name="on">Target of <c>ENABLE TRIGGER</c>: the table, <c>DATABASE</c> or <c>ALL SERVER</c>.</param>
	/// <param name="enabled">Determines if the trigger is enabled.</param>
	/// <param name="system">Determines if the trigger is a system object.</param>
	/// <returns>Returns drop and enable or disable.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForTrigger(SqlServerDatabaseItem? database, string name, string on, bool enabled, bool system)
	{
		if(system) { return []; }

		string wrap(string sql) => ((database is null) ? sql : database._Wrap(sql));
		bool dml = (on is not ("DATABASE" or "ALL SERVER"));
		return [_Drop(wrap("DROP TRIGGER " + name + (dml ? string.Empty : (" ON " + on))), (dml ? _DROP_PART_OPTIONS : _DROP_OPTIONS)),
				_Switch(enabled, wrap("ENABLE TRIGGER " + name + " ON " + on), wrap("DISABLE TRIGGER " + name + " ON " + on))];
	}


	/// <summary>Gets the actions of statistics.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="name">Name of the statistics.</param>
	/// <param name="index">Determines if the statistics belong to an index.</param>
	/// <returns>Returns drop for statistics that do not belong to an index.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForStatistic(SqlServerTableItem table, string name, bool index)
	{
		if(index || table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		return [_Drop(table.Database._Wrap("DROP STATISTICS " + table.LocalName + "." + SqlServerCatalog._Quote(name)), _DROP_PART_OPTIONS)];
	}


	/// <summary>Gets the actions of a partition.</summary>
	/// <param name="table">Table.</param>
	/// <param name="number">Number of the partition.</param>
	/// <returns>Returns truncate.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForPartition(SqlServerTableItem table, long number)
	{
		if(table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		return [new CatalogSqlAction("truncate", "databases:action.truncate", "Truncate", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT),
									 m => table.Database._Wrap("TRUNCATE TABLE " + table.LocalName + " WITH (PARTITIONS (" + number.ToString(CultureInfo.InvariantCulture) + "))"))];
	}


	/// <summary>Gets the actions of an object of a schema that has no class of its own.</summary>
	/// <param name="item">Object.</param>
	/// <returns>Returns drop.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForObject(SqlServerObjectItem item)
	{
		if(item.Flags.HasFlag(CatalogItemFlag.SYSTEM) || (item.Database is null)) { return []; }

		string? keyword = item.ObjectType switch
		{
			"P" or "PC" or "RF" => "PROCEDURE",
			"X" => "PROCEDURE",
			"FN" or "IF" or "TF" or "FS" or "FT" => "FUNCTION",
			"AF" => "AGGREGATE",
			"SO" => "SEQUENCE",
			"R" => "RULE",
			"D" => "DEFAULT",
			"SQ" => "QUEUE",
			"SP" => "SECURITY POLICY",
			"TYPE" => "TYPE",
			"XML" => "XML SCHEMA COLLECTION",
			_ => null
		};
		if(keyword is null) { return []; }
		return [_Drop(item.Database._Wrap("DROP " + keyword + " " + item.LocalName))];
	}


	/// <summary>Gets the actions of a synonym.</summary>
	/// <param name="synonym">Synonym.</param>
	/// <returns>Returns drop.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForSynonym(SqlServerSynonymItem synonym)
	{
		if(synonym.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		return [_Drop(synonym.Database._Wrap("DROP SYNONYM " + synonym.LocalName))];
	}


	/// <summary>Gets the actions of a schema.</summary>
	/// <param name="schema">Schema.</param>
	/// <returns>Returns drop for schemas that users have created.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForSchema(SqlServerSchemaItem schema)
	{
		if(schema.Flags.HasFlag(CatalogItemFlag.SYSTEM) || (schema.SchemaId < 5) || (schema.SchemaId >= 16384)) { return []; }
		return [_Drop(schema.Database._Wrap("DROP SCHEMA " + SqlServerCatalog._Quote(schema.Name)),
					  notice: _Notice("sqlserver:notice.schema.drop".LookUp("The schema can only be dropped if it is empty.")))];
	}


	/// <summary>Gets the actions of a user or role of a database.</summary>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	/// <param name="keyword">Keyword: <c>USER</c>, <c>ROLE</c> or <c>APPLICATION ROLE</c>.</param>
	/// <param name="system">Determines if the principal is fixed or a system principal.</param>
	/// <returns>Returns drop.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForPrincipal(SqlServerDatabaseItem database, string name, string keyword, bool system)
	{
		if(system) { return []; }
		return [_Drop(database._Wrap("DROP " + keyword + " " + SqlServerCatalog._Quote(name)),
					  notice: ((keyword == "USER") ? _Notice("sqlserver:notice.user.drop".LookUp("The user can only be dropped if it owns no schema and no other object.")) : null))];
	}


	/// <summary>Gets the actions of a login.</summary>
	/// <param name="name">Name.</param>
	/// <param name="enabled">Determines if the login is enabled.</param>
	/// <param name="system">Determines if the login is a system login or the login of the session.</param>
	/// <returns>Returns drop and enable or disable.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForLogin(string name, bool enabled, bool system)
	{
		if(system) { return []; }

		string quoted = SqlServerCatalog._Quote(name);
		return [_Drop("DROP LOGIN " + quoted, notice: _Notice("sqlserver:notice.login.drop".LookUp("The users of the login in the databases stay; they cannot sign in any more."))),
				_Switch(enabled, "ALTER LOGIN " + quoted + " ENABLE", "ALTER LOGIN " + quoted + " DISABLE")];
	}


	/// <summary>Gets the actions of an object of the server.</summary>
	/// <param name="statement">Statement that drops the object.</param>
	/// <returns>Returns drop.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForServerObject(string statement)
	{
		return [_Drop(statement)];
	}


	/// <summary>Gets the actions of a job of the SQL Server Agent.</summary>
	/// <param name="name">Name of the job.</param>
	/// <returns>Returns start and stop.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForJob(string name)
	{
		string job = SqlServerCatalog._Literal(name);
		return [new CatalogSqlAction("start", "sqlserver:action.start", "Start", CatalogActionOption.REFRESH_ITEM, m => "EXEC msdb.dbo.sp_start_job @job_name = " + job),
				new CatalogSqlAction("stop", "sqlserver:action.stop", "Stop", (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_ITEM), m => "EXEC msdb.dbo.sp_stop_job @job_name = " + job,
									 _Notice("sqlserver:notice.job.stop".LookUp("The job is cancelled at its current step.")))];
	}
}
