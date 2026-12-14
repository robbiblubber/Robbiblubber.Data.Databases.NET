namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class represents a database of a SQL Server catalog.</summary>
/// <remarks><para>Its children are the schemas (<see cref="SqlServerSchemaItem"/>): the default schema of the user, <c>dbo</c>,
///          the other schemas that users have created or that own objects, and <c>INFORMATION_SCHEMA</c> and <c>sys</c> with the
///          flags <see cref="CatalogItemFlag.SYSTEM"/> and <see cref="CatalogItemFlag.ON_DEMAND"/>. Then follow the folders for
///          database triggers, security (users, roles, application roles) and storage (filegroups, files, partition functions,
///          partition schemes, full-text catalogs), which load on demand.</para>
///          <para>The database reads the lists of its objects, tables, synonyms, types and XML schema collections with one query
///          each when the first schema needs them; the schemas share them. A database that is not online or that the login may not
///          access has the flag <see cref="CatalogItemFlag.INVALID"/>; loading its children fails with a message.</para></remarks>
public sealed class SqlServerDatabaseItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the lists.</summary>
	private readonly object _Lock = new();

	/// <summary>Load of the object list, NULL if it has not been requested.</summary>
	private Task<List<object?[]>>? _Objects = null;

	/// <summary>Load of the table list, NULL if it has not been requested.</summary>
	private Task<List<object?[]>>? _Tables = null;

	/// <summary>Load of the synonym list, NULL if it has not been requested.</summary>
	private Task<List<object?[]>>? _Synonyms = null;

	/// <summary>Load of the type list, NULL if it has not been requested.</summary>
	private Task<List<object?[]>>? _Types = null;

	/// <summary>Load of the list of XML schema collections, NULL if it has not been requested.</summary>
	private Task<List<object?[]>>? _XmlCollections = null;

	/// <summary>Load of the default schema and collation, NULL if it has not been requested.</summary>
	private Task<List<object?[]>>? _Session = null;

	/// <summary>Folders of the database.</summary>
	private readonly IReadOnlyList<CatalogFolder> _Folders;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Folder of the databases.</param>
	/// <param name="name">Name.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="isHome">Determines if the database is the database of the catalog connection.</param>
	/// <param name="isAccessible">Determines if the database is online and the login may access it.</param>
	/// <param name="state">State, for example <c>ONLINE</c>.</param>
	internal SqlServerDatabaseItem(SqlServerCatalog catalog, ICatalogItem parent, string name, CatalogItemFlag flags, bool isHome, bool isAccessible, string state):
								   base(catalog, parent, name, CatalogKind.Database, true, flags)
	{
		IsHome = isHome;
		IsAccessible = isAccessible;
		State = state;

		CatalogFolder folder(ICatalogItem p, string symbol, string text, CatalogKind kind, Func<CatalogFolder, CancellationToken, Task<IReadOnlyList<ICatalogItem>>> load)
		{
			return new CatalogFolder(catalog, p, symbol, text, load, CatalogItemFlag.ON_DEMAND, kind);
		}

		CatalogFolder security = folder(this, "sqlserver:folder.security", "Security", CatalogKind.Folder, (m, n) => Task.FromResult<IReadOnlyList<ICatalogItem>>(
										[folder(m, "databases:folder.users", "Users", CatalogKind.User, (o, p) => _LoadPrincipalsAsync(o, "USER", p)),
										 folder(m, "databases:folder.roles", "Roles", CatalogKind.Role, (o, p) => _LoadPrincipalsAsync(o, "ROLE", p)),
										 folder(m, "sqlserver:folder.approles", "Application Roles", SqlServerKinds.ApplicationRole, (o, p) => _LoadPrincipalsAsync(o, "APPLICATION ROLE", p))]));
		CatalogFolder storage = folder(this, "sqlserver:folder.storage", "Storage", CatalogKind.Folder, (m, n) => Task.FromResult<IReadOnlyList<ICatalogItem>>(
									   [folder(m, "sqlserver:folder.filegroups", "Filegroups", SqlServerKinds.Filegroup, _LoadFilegroupsAsync),
										folder(m, "sqlserver:folder.files", "Files", SqlServerKinds.DatabaseFile, _LoadFilesAsync),
										folder(m, "sqlserver:folder.partitionfunctions", "Partition Functions", SqlServerKinds.PartitionFunction, _LoadPartitionFunctionsAsync),
										folder(m, "sqlserver:folder.partitionschemes", "Partition Schemes", SqlServerKinds.PartitionScheme, _LoadPartitionSchemesAsync),
										folder(m, "sqlserver:folder.fulltextcatalogs", "Full-Text Catalogs", SqlServerKinds.FullTextCatalog, _LoadFullTextCatalogsAsync)]));
		_Folders = [folder(this, "sqlserver:folder.databasetriggers", "Database Triggers", CatalogKind.Trigger, _LoadTriggersAsync), security, storage];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a list that is loaded once.</summary>
	/// <param name="field">Field of the load.</param>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	private Task<List<object?[]>> _GetList(ref Task<List<object?[]>>? field, string sql, CancellationToken cancellationToken)
	{
		Task<List<object?[]>> rval;
		lock(_Lock)
		{
			if((field is null) || field.IsFaulted || field.IsCanceled) { field = _QueryAsync(sql, CancellationToken.None); }
			rval = field;
		}
		return rval.WaitAsync(cancellationToken);
	}


	/// <summary>Loads the schemas.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the schemas.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadSchemasAsync(CancellationToken cancellationToken)
	{
		List<object?[]> rows = await _QueryAsync("SELECT s.name, s.schema_id, USER_NAME(s.principal_id), CASE WHEN EXISTS (SELECT 1 FROM sys.objects o WHERE o.schema_id = s.schema_id) " +
												 "OR EXISTS (SELECT 1 FROM sys.types t WHERE t.schema_id = s.schema_id AND t.is_user_defined = 1) THEN 1 ELSE 0 END " +
												 "FROM sys.schemas s ORDER BY s.name", cancellationToken).ConfigureAwait(false);
		string current = await _GetDefaultSchemaAsync(cancellationToken).ConfigureAwait(false);

		List<(int Order, ICatalogItem Item)> rval = [];
		foreach(object?[] i in rows)
		{
			string name = SqlServerCatalog._String(i[0])!;
			long id = (SqlServerCatalog._Long(i[1]) ?? 0);
			bool used = SqlServerCatalog._Bool(i[3]), system = (id is 3 or 4);
			if((!system) && (!used) && ((id == 2) || (id >= 16384)) && (!string.Equals(name, current, StringComparison.OrdinalIgnoreCase))) { continue; }

			int order = (system ? 3 : (string.Equals(name, current, StringComparison.OrdinalIgnoreCase) ? 0 : ((id == 1) ? 1 : 2)));
			CatalogItemFlag flags = (system ? (CatalogItemFlag.SYSTEM | CatalogItemFlag.ON_DEMAND) : (Flags & CatalogItemFlag.SYSTEM));
			rval.Add((order, new SqlServerSchemaItem(Catalog, this, name, id, SqlServerCatalog._String(i[2]), flags)));
		}
		return [.. rval.OrderBy(m => m.Order).Select(m => m.Item), .. _Folders];
	}


	/// <summary>Loads the database triggers.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the triggers.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadTriggersAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await _QueryAsync("SELECT t.name, t.object_id, t.is_disabled, t.is_ms_shipped, t.create_date, t.modify_date, (SELECT STRING_AGG(e.type_desc, ', ') " +
												 "FROM sys.trigger_events e WHERE e.object_id = t.object_id) FROM sys.triggers t WHERE t.parent_class = 0 ORDER BY t.name",
												 cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!;
			bool disabled = SqlServerCatalog._Bool(m[2]), system = SqlServerCatalog._Bool(m[3]);
			return (ICatalogItem) new SqlServerObjectItem(Catalog, folder, CatalogKind.Trigger, this, null, name, "TR",
														  ((system ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE) | (disabled ? CatalogItemFlag.INVALID : CatalogItemFlag.NONE)),
														  SqlServerCatalog._Long(m[1]), _Prefix + SqlServerCatalog._Quote(name))
			{
				IsEnabled = !disabled,
				_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new("enabled", "sqlserver:property.enabled".LookUp("Enabled"), !disabled),
																					 new("events", "sqlserver:property.events".LookUp("Events"), m[6]),
																					 new("created", "sqlserver:property.created".LookUp("Created"), m[4]),
																					 new("changed", "sqlserver:property.changed".LookUp("Last changed"), m[5])]),
				_Actions = n => _SqlServerActions._ForTrigger(this, SqlServerCatalog._Quote(name), "DATABASE", !disabled, system)
			};
		}).ToList();
	}


	/// <summary>Loads the users, roles or application roles.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="keyword">Kind of principals: <c>USER</c>, <c>ROLE</c> or <c>APPLICATION ROLE</c>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the principals.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadPrincipalsAsync(CatalogFolder folder, string keyword, CancellationToken cancellationToken)
	{
		string types = keyword switch { "ROLE" => "'R'", "APPLICATION ROLE" => "'A'", _ => "'S', 'U', 'G', 'E', 'X', 'C', 'K'" };
		List<object?[]> rows = await _QueryAsync("SELECT p.name, p.type_desc, p.default_schema_name, SUSER_SNAME(p.sid), p.create_date, p.modify_date, p.is_fixed_role, " +
												 "p.principal_id, p.authentication_type_desc, USER_NAME(p.owning_principal_id), " +
												 "(SELECT STRING_AGG(r.name, ', ') FROM sys.database_role_members x JOIN sys.database_principals r ON r.principal_id = x.role_principal_id " +
												 "WHERE x.member_principal_id = p.principal_id), (SELECT STRING_AGG(u.name, ', ') FROM sys.database_role_members x " +
												 "JOIN sys.database_principals u ON u.principal_id = x.member_principal_id WHERE x.role_principal_id = p.principal_id) " +
												 "FROM sys.database_principals p WHERE p.type IN (" + types + ") ORDER BY p.name", cancellationToken).ConfigureAwait(false);
		CatalogKind kind = keyword switch { "ROLE" => CatalogKind.Role, "APPLICATION ROLE" => SqlServerKinds.ApplicationRole, _ => CatalogKind.User };

		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!;
			long id = (SqlServerCatalog._Long(m[7]) ?? 0);
			bool system = (SqlServerCatalog._Bool(m[6]) || (name is "dbo" or "guest" or "INFORMATION_SCHEMA" or "sys" or "public") || ((id > 0) && (id < 5)));
			List<CatalogProperty> properties = [new("type", "databases:property.type".LookUp("Type"), SqlServerCatalog._String(m[1]))];
			if(keyword == "USER")
			{
				properties.Add(new("login", "sqlserver:property.login".LookUp("Login"), m[3]));
				properties.Add(new("defaultschema", "sqlserver:property.defaultschema".LookUp("Default schema"), m[2]));
				properties.Add(new("authentication", "sqlserver:property.authentication".LookUp("Authentication"), m[8]));
				properties.Add(new("memberof", "sqlserver:property.memberof".LookUp("Member of"), m[10]));
			}
			else
			{
				properties.Add(new("owner", "sqlserver:property.owner".LookUp("Owner"), m[9]));
				if(keyword == "ROLE") { properties.Add(new("members", "sqlserver:property.members".LookUp("Members"), m[11])); }
				properties.Add(new("defaultschema", "sqlserver:property.defaultschema".LookUp("Default schema"), m[2]));
			}
			properties.Add(new("created", "sqlserver:property.created".LookUp("Created"), m[4]));
			properties.Add(new("changed", "sqlserver:property.changed".LookUp("Last changed"), m[5]));

			return (ICatalogItem) new SqlServerObjectItem(Catalog, folder, kind, this, null, name, keyword, (system ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE),
														  qualifiedName: _Prefix + SqlServerCatalog._Quote(name))
			{
				_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>(properties),
				_Actions = n => _SqlServerActions._ForPrincipal(this, name, keyword, system),
				_Definition = n => Task.FromResult(_GetPrincipalDefinition(keyword, name, m, system))
			};
		}).ToList();
	}


	/// <summary>Gets the definition of a user or role.</summary>
	/// <param name="keyword">Kind of principal.</param>
	/// <param name="name">Name.</param>
	/// <param name="row">Row of the principal.</param>
	/// <param name="system">Determines if the principal is fixed or a system principal.</param>
	/// <returns>Returns the statements, NULL if there are none.</returns>
	private static string? _GetPrincipalDefinition(string keyword, string name, object?[] row, bool system)
	{
		string quoted = SqlServerCatalog._Quote(name);
		StringBuilder rval = new();
		if(!system)
		{
			switch(keyword)
			{
				case "USER":
					string type = (SqlServerCatalog._String(row[1]) ?? string.Empty);
					rval.Append("CREATE USER ").Append(quoted);
					if(SqlServerCatalog._String(row[3]) is string login) { rval.Append(" FOR LOGIN ").Append(SqlServerCatalog._Quote(login)); }
					else if(type.StartsWith("EXTERNAL", StringComparison.Ordinal)) { rval.Append(" FROM EXTERNAL PROVIDER"); }
					else if(SqlServerCatalog._String(row[8]) == "NONE") { rval.Append(" WITHOUT LOGIN"); }
					if(SqlServerCatalog._String(row[2]) is string schema) { rval.Append(" WITH DEFAULT_SCHEMA = ").Append(SqlServerCatalog._Quote(schema)); }
					rval.Append(";\n");
					break;
				case "ROLE":
					rval.Append("CREATE ROLE ").Append(quoted);
					if(SqlServerCatalog._String(row[9]) is string owner) { rval.Append(" AUTHORIZATION ").Append(SqlServerCatalog._Quote(owner)); }
					rval.Append(";\n");
					break;
				default:
					rval.Append("-- ").Append("sqlserver:definition.password".LookUp("The password cannot be read; replace it.")).Append('\n');
					rval.Append("CREATE APPLICATION ROLE ").Append(quoted).Append(" WITH PASSWORD = N'<password>'");
					if(SqlServerCatalog._String(row[2]) is string defaultSchema) { rval.Append(", DEFAULT_SCHEMA = ").Append(SqlServerCatalog._Quote(defaultSchema)); }
					rval.Append(";\n");
					break;
			}
		}
		if((keyword == "USER") && (SqlServerCatalog._String(row[10]) is string roles))
		{
			foreach(string i in roles.Split(", ")) { rval.Append("ALTER ROLE ").Append(SqlServerCatalog._Quote(i)).Append(" ADD MEMBER ").Append(quoted).Append(";\n"); }
		}
		return ((rval.Length == 0) ? null : rval.ToString());
	}


	/// <summary>Loads the filegroups.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the filegroups.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadFilegroupsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await _QueryAsync("SELECT g.name, g.type_desc, g.is_default, g.is_read_only, (SELECT COUNT(*) FROM sys.database_files f WHERE f.data_space_id = g.data_space_id), " +
												 "(SELECT SUM(CAST(f.size AS bigint)) * 8 / 1024 FROM sys.database_files f WHERE f.data_space_id = g.data_space_id) FROM sys.filegroups g ORDER BY g.data_space_id",
												 cancellationToken).ConfigureAwait(false);
		return rows.Select(m => (ICatalogItem) new SqlServerObjectItem(Catalog, folder, SqlServerKinds.Filegroup, this, null, SqlServerCatalog._String(m[0])!, "FILEGROUP", CatalogItemFlag.NONE,
																	   qualifiedName: _Prefix + SqlServerCatalog._Quote(SqlServerCatalog._String(m[0])!))
		{
			_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new("type", "databases:property.type".LookUp("Type"), m[1]),
																				 new("default", "sqlserver:property.defaultfilegroup".LookUp("Default"), SqlServerCatalog._Bool(m[2])),
																				 new("readonly", "sqlserver:property.readonly".LookUp("Read only"), SqlServerCatalog._Bool(m[3])),
																				 new("files", "sqlserver:property.files".LookUp("Files"), SqlServerCatalog._Long(m[4])),
																				 new("size", "sqlserver:property.sizemb".LookUp("Size (MB)"), SqlServerCatalog._Long(m[5]))])
		}).ToList();
	}


	/// <summary>Loads the files.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the data and log files.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadFilesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await _QueryAsync("SELECT f.name, f.type_desc, f.physical_name, CAST(f.size AS bigint) * 8 / 1024, f.max_size, f.growth, f.is_percent_growth, g.name, f.state_desc " +
												 "FROM sys.database_files f LEFT JOIN sys.filegroups g ON g.data_space_id = f.data_space_id ORDER BY f.file_id", cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			long growth = (SqlServerCatalog._Long(m[5]) ?? 0), max = (SqlServerCatalog._Long(m[4]) ?? 0);
			string growthText = (SqlServerCatalog._Bool(m[6]) ? (growth.ToString(CultureInfo.CurrentCulture) + " %") : ((growth * 8 / 1024).ToString(CultureInfo.CurrentCulture) + " MB"));
			string maxText = ((max < 0) ? "sqlserver:file.unlimited".LookUp("Unlimited") : ((max * 8 / 1024).ToString(CultureInfo.CurrentCulture) + " MB"));
			return (ICatalogItem) new SqlServerObjectItem(Catalog, folder, SqlServerKinds.DatabaseFile, this, null, SqlServerCatalog._String(m[0])!, "FILE", CatalogItemFlag.NONE,
														  qualifiedName: _Prefix + SqlServerCatalog._Quote(SqlServerCatalog._String(m[0])!))
			{
				_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new("type", "databases:property.type".LookUp("Type"), m[1]),
																					 new("file", "databases:property.file".LookUp("File"), m[2]),
																					 new("size", "sqlserver:property.sizemb".LookUp("Size (MB)"), SqlServerCatalog._Long(m[3])),
																					 new("growth", "sqlserver:property.growth".LookUp("Growth"), growthText),
																					 new("maxsize", "sqlserver:property.maxsize".LookUp("Maximum size"), maxText),
																					 new("filegroup", "sqlserver:property.filegroup".LookUp("Filegroup"), m[7]),
																					 new("state", "sqlserver:property.state".LookUp("State"), m[8])])
			};
		}).ToList();
	}


	/// <summary>Gets the SQL text of a boundary value of a partition function.</summary>
	/// <param name="value">Value as text (style 121 for dates).</param>
	/// <param name="type">Base type of the value.</param>
	/// <returns>Returns the literal; numbers without quotes.</returns>
	internal static string _BoundaryLiteral(string? value, string? type)
	{
		if(value is null) { return "NULL"; }
		if(type is "int" or "bigint" or "smallint" or "tinyint" or "decimal" or "numeric" or "float" or "real" or "money" or "smallmoney" or "bit") { return value; }
		return SqlServerCatalog._Literal(value);
	}


	/// <summary>Loads the partition functions.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the partition functions.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadPartitionFunctionsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await _QueryAsync("SELECT f.name, f.function_id, f.boundary_value_on_right, f.fanout, f.create_date, f.modify_date, " +
												 "(SELECT TOP (1) TYPE_NAME(p.system_type_id) + CASE WHEN TYPE_NAME(p.system_type_id) IN ('decimal', 'numeric') " +
												 "THEN '(' + CAST(p.precision AS varchar(3)) + ', ' + CAST(p.scale AS varchar(3)) + ')' WHEN TYPE_NAME(p.system_type_id) IN ('datetime2', 'time', 'datetimeoffset') " +
												 "THEN '(' + CAST(p.scale AS varchar(3)) + ')' WHEN TYPE_NAME(p.system_type_id) IN ('char', 'varchar', 'binary', 'varbinary') " +
												 "THEN '(' + CAST(p.max_length AS varchar(5)) + ')' WHEN TYPE_NAME(p.system_type_id) IN ('nchar', 'nvarchar') " +
												 "THEN '(' + CAST(p.max_length / 2 AS varchar(5)) + ')' ELSE '' END FROM sys.partition_parameters p WHERE p.function_id = f.function_id), " +
												 "(SELECT TOP (1) TYPE_NAME(p.system_type_id) FROM sys.partition_parameters p WHERE p.function_id = f.function_id) " +
												 "FROM sys.partition_functions f ORDER BY f.name", cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!;
			long id = (SqlServerCatalog._Long(m[1]) ?? 0);
			bool right = SqlServerCatalog._Bool(m[2]);
			return (ICatalogItem) new SqlServerObjectItem(Catalog, folder, SqlServerKinds.PartitionFunction, this, null, name, "PARTITION FUNCTION", CatalogItemFlag.NONE,
														  qualifiedName: _Prefix + SqlServerCatalog._Quote(name))
			{
				_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new("datatype", "databases:property.datatype".LookUp("Data type"), m[6]),
																					 new("range", "sqlserver:property.range".LookUp("Range"), (right ? "RIGHT" : "LEFT")),
																					 new("partitions", "sqlserver:property.partitions".LookUp("Partitions"), SqlServerCatalog._Long(m[3])),
																					 new("created", "sqlserver:property.created".LookUp("Created"), m[4]),
																					 new("changed", "sqlserver:property.changed".LookUp("Last changed"), m[5])]),
				_Actions = n => [_SqlServerActions._Drop(_Wrap("DROP PARTITION FUNCTION " + SqlServerCatalog._Quote(name)))],
				_Definition = async n =>
				{
					List<object?[]> values = await _QueryAsync("SELECT CONVERT(nvarchar(4000), v.value, 121) FROM sys.partition_range_values v WHERE v.function_id = " + id +
															   " ORDER BY v.boundary_id", n).ConfigureAwait(false);
					return ("CREATE PARTITION FUNCTION " + SqlServerCatalog._Quote(name) + " (" + SqlServerCatalog._String(m[6]) + ") AS RANGE " + (right ? "RIGHT" : "LEFT") +
							" FOR VALUES (" + string.Join(", ", values.Select(o => _BoundaryLiteral(SqlServerCatalog._String(o[0]), SqlServerCatalog._String(m[7])))) + ");\n");
				}
			};
		}).ToList();
	}


	/// <summary>Loads the partition schemes.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the partition schemes.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadPartitionSchemesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await _QueryAsync("SELECT s.name, f.name, (SELECT STRING_AGG(QUOTENAME(g.name), ', ') WITHIN GROUP (ORDER BY d.destination_id) FROM sys.destination_data_spaces d " +
												 "JOIN sys.filegroups g ON g.data_space_id = d.data_space_id WHERE d.partition_scheme_id = s.data_space_id) " +
												 "FROM sys.partition_schemes s JOIN sys.partition_functions f ON f.function_id = s.function_id ORDER BY s.name", cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!, function = (SqlServerCatalog._String(m[1]) ?? string.Empty);
			return (ICatalogItem) new SqlServerObjectItem(Catalog, folder, SqlServerKinds.PartitionScheme, this, null, name, "PARTITION SCHEME", CatalogItemFlag.NONE,
														  qualifiedName: _Prefix + SqlServerCatalog._Quote(name))
			{
				_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new("function", "sqlserver:property.partitionfunction".LookUp("Partition function"), function),
																					 new("filegroups", "sqlserver:property.filegroups".LookUp("Filegroups"), m[2])]),
				_Actions = n => [_SqlServerActions._Drop(_Wrap("DROP PARTITION SCHEME " + SqlServerCatalog._Quote(name)))],
				_Definition = n => Task.FromResult<string?>("CREATE PARTITION SCHEME " + SqlServerCatalog._Quote(name) + " AS PARTITION " + SqlServerCatalog._Quote(function) +
															" TO (" + SqlServerCatalog._String(m[2]) + ");\n")
			};
		}).ToList();
	}


	/// <summary>Loads the full-text catalogs.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the full-text catalogs.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadFullTextCatalogsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await _QueryAsync("SELECT c.name, c.is_default, c.is_accent_sensitivity_on, USER_NAME(c.principal_id) FROM sys.fulltext_catalogs c ORDER BY c.name",
												 cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!;
			bool accent = SqlServerCatalog._Bool(m[2]), isDefault = SqlServerCatalog._Bool(m[1]);
			return (ICatalogItem) new SqlServerObjectItem(Catalog, folder, SqlServerKinds.FullTextCatalog, this, null, name, "FULLTEXT CATALOG", CatalogItemFlag.NONE,
														  qualifiedName: _Prefix + SqlServerCatalog._Quote(name))
			{
				_Properties = n => Task.FromResult<IReadOnlyList<CatalogProperty>>([new("default", "sqlserver:property.defaultcatalog".LookUp("Default"), isDefault),
																					 new("accent", "sqlserver:property.accent".LookUp("Accent sensitive"), accent),
																					 new("owner", "sqlserver:property.owner".LookUp("Owner"), m[3])]),
				_Actions = n => [_SqlServerActions._Drop(_Wrap("DROP FULLTEXT CATALOG " + SqlServerCatalog._Quote(name)))],
				_Definition = n => Task.FromResult<string?>("CREATE FULLTEXT CATALOG " + SqlServerCatalog._Quote(name) + " WITH ACCENT_SENSITIVITY = " + (accent ? "ON" : "OFF") +
															(isDefault ? " AS DEFAULT" : string.Empty) + ";\n")
			};
		}).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the database for queries of the catalog: NULL for the home database.</summary>
	internal string? _Database
	{
		get { return (IsHome ? null : Name); }
	}


	/// <summary>Gets the prefix of qualified names: empty for the home database, otherwise the quoted name and a dot.</summary>
	internal string _Prefix
	{
		get { return (IsHome ? string.Empty : (SqlServerCatalog._Quote(Name) + ".")); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a query in the database.</summary>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	internal Task<List<object?[]>> _QueryAsync(string sql, CancellationToken cancellationToken)
	{
		return Catalog._QueryAsync(_Database, sql, cancellationToken);
	}


	/// <summary>Gets the statement that executes a statement in the database.</summary>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the statement, wrapped in <c>sp_executesql</c> of the database if it is not the home database.</returns>
	internal string _Wrap(string sql)
	{
		return SqlServerCatalog._InDatabase(_Database, sql);
	}


	/// <summary>Gets the object list: schema ID, name, type, object ID, system object, created and changed of the objects that
	///          belong to no other object; system tables, internal tables and table types are left out.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	internal Task<List<object?[]>> _GetObjectsAsync(CancellationToken cancellationToken)
	{
		return _GetList(ref _Objects, "SELECT o.schema_id, o.name, o.type, o.object_id, o.is_ms_shipped, o.create_date, o.modify_date FROM sys.all_objects o " +
									  "WHERE o.parent_object_id = 0 AND o.type NOT IN ('S', 'IT', 'TT') ORDER BY o.name", cancellationToken);
	}


	/// <summary>Gets the table list: object ID, temporal type, ID of the history table, memory-optimized, external, node, edge,
	///          ledger type, has foreign keys, partitioned.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	internal async Task<List<object?[]>> _GetTablesAsync(CancellationToken cancellationToken)
	{
		_SqlServerSession session = await Catalog._GetSessionAsync(cancellationToken).ConfigureAwait(false);
		return await _GetList(ref _Tables, "SELECT t.object_id, t.temporal_type, t.history_table_id, t.is_memory_optimized, t.is_external, t.is_node, t.is_edge, " +
										   (session.Has2022 ? "t.ledger_type" : "0") + ", CASE WHEN EXISTS (SELECT 1 FROM sys.foreign_keys f WHERE f.parent_object_id = t.object_id) " +
										   "THEN 1 ELSE 0 END, CASE WHEN EXISTS (SELECT 1 FROM sys.indexes i JOIN sys.partition_schemes ps ON ps.data_space_id = i.data_space_id " +
										   "WHERE i.object_id = t.object_id AND i.index_id IN (0, 1)) THEN 1 ELSE 0 END FROM sys.tables t", cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the synonym list: object ID, target, type of the target if it is in the database.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	internal Task<List<object?[]>> _GetSynonymsAsync(CancellationToken cancellationToken)
	{
		return _GetList(ref _Synonyms, "SELECT s.object_id, s.base_object_name, CASE WHEN PARSENAME(s.base_object_name, 4) IS NULL AND (PARSENAME(s.base_object_name, 3) IS NULL " +
									   "OR PARSENAME(s.base_object_name, 3) = DB_NAME()) THEN (SELECT o.type FROM sys.all_objects o WHERE o.object_id = OBJECT_ID(s.base_object_name)) END " +
									   "FROM sys.synonyms s", cancellationToken);
	}


	/// <summary>Gets the type list: schema ID, name, user type ID, table type, base type, maximum length, precision, scale,
	///          nullable, object ID of the table type, CLR type.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	internal Task<List<object?[]>> _GetTypesAsync(CancellationToken cancellationToken)
	{
		return _GetList(ref _Types, "SELECT t.schema_id, t.name, t.user_type_id, t.is_table_type, TYPE_NAME(t.system_type_id), t.max_length, t.precision, t.scale, t.is_nullable, " +
									"tt.type_table_object_id, t.is_assembly_type FROM sys.types t LEFT JOIN sys.table_types tt ON tt.user_type_id = t.user_type_id " +
									"WHERE t.is_user_defined = 1 ORDER BY t.name", cancellationToken);
	}


	/// <summary>Gets the list of XML schema collections: schema ID, name, ID, created, changed.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	internal Task<List<object?[]>> _GetXmlCollectionsAsync(CancellationToken cancellationToken)
	{
		return _GetList(ref _XmlCollections, "SELECT x.schema_id, x.name, x.xml_collection_id, x.create_date, x.modify_date FROM sys.xml_schema_collections x " +
											 "WHERE x.xml_collection_id > 1 ORDER BY x.name", cancellationToken);
	}


	/// <summary>Discards the lists of objects, tables, synonyms, types and XML schema collections, so that they are read again.</summary>
	internal void _ResetLists()
	{
		lock(_Lock)
		{
			_Objects = _Tables = _Synonyms = _Types = _XmlCollections = null;
		}
	}


	/// <summary>Gets the default schema of the user in the database.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the name of the schema.</returns>
	internal async Task<string> _GetDefaultSchemaAsync(CancellationToken cancellationToken)
	{
		if(!IsAccessible) { return "dbo"; }
		List<object?[]> rows = await _GetList(ref _Session, "SELECT SCHEMA_NAME(), CAST(DATABASEPROPERTYEX(DB_NAME(), 'Collation') AS nvarchar(128))", cancellationToken).ConfigureAwait(false);
		return (SqlServerCatalog._String(rows.FirstOrDefault()?[0]) ?? "dbo");
	}


	/// <summary>Gets the collation of the database.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the collation, NULL if it is unknown.</returns>
	internal async Task<string?> _GetCollationAsync(CancellationToken cancellationToken)
	{
		if(!IsAccessible) { return null; }
		List<object?[]> rows = await _GetList(ref _Session, "SELECT SCHEMA_NAME(), CAST(DATABASEPROPERTYEX(DB_NAME(), 'Collation') AS nvarchar(128))", cancellationToken).ConfigureAwait(false);
		return SqlServerCatalog._String(rows.FirstOrDefault()?[1]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new SqlServerCatalog Catalog
	{
		get { return (SqlServerCatalog) base.Catalog; }
	}


	/// <summary>Gets if the database is the database of the catalog connection.</summary>
	public bool IsHome
	{
		get;
	}


	/// <summary>Gets if the database is online and the login may access it.</summary>
	public bool IsAccessible
	{
		get;
	}


	/// <summary>Gets the state of the database, for example <c>ONLINE</c>.</summary>
	public string State
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The home database is not part of qualified names.</remarks>
	public override string QualifiedName
	{
		get { return (IsHome ? string.Empty : SqlServerCatalog._Quote(Name)); }
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		base.Invalidate();
		lock(_Lock)
		{
			_Objects = _Tables = _Synonyms = _Types = _XmlCollections = _Session = null;
		}
		foreach(CatalogFolder i in _Folders) { i.Invalidate(); }
	}


	/// <inheritdoc/>
	/// <exception cref="InvalidOperationException">Thrown when the database is not online or the login may not access it.</exception>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		if(!IsAccessible)
		{
			throw new InvalidOperationException((State == "ONLINE") ? "sqlserver:database.noaccess".LookUp("The login may not access the database $name.", ("name", Name))
																	: "sqlserver:database.offline".LookUp("The database $name is not online ($state).", ("name", Name), ("state", State)));
		}
		return _LoadSchemasAsync(cancellationToken);
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		object?[]? row = (await Catalog._QueryAsync(null, "SELECT d.state_desc, d.recovery_model_desc, d.compatibility_level, d.collation_name, d.create_date, SUSER_SNAME(d.owner_sid), " +
														  "d.is_read_only, d.snapshot_isolation_state_desc, d.is_read_committed_snapshot_on, d.containment_desc, d.user_access_desc " +
														  "FROM sys.databases d WHERE d.name = " + SqlServerCatalog._Literal(Name), cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		List<CatalogProperty> rval = [new("home", "sqlserver:property.home".LookUp("Database of the connection"), IsHome),
									  new("access", "sqlserver:property.access".LookUp("Accessible"), IsAccessible)];
		if(row is null) { return rval; }

		rval.Add(new("state", "sqlserver:property.state".LookUp("State"), row[0]));
		rval.Add(new("recovery", "sqlserver:property.recovery".LookUp("Recovery model"), row[1]));
		rval.Add(new("compatibility", "sqlserver:property.compatibility".LookUp("Compatibility level"), SqlServerCatalog._Long(row[2])));
		rval.Add(new("collation", "sqlserver:property.collation".LookUp("Collation"), row[3]));
		rval.Add(new("owner", "sqlserver:property.owner".LookUp("Owner"), row[5]));
		rval.Add(new("created", "sqlserver:property.created".LookUp("Created"), row[4]));
		rval.Add(new("readonly", "sqlserver:property.readonly".LookUp("Read only"), SqlServerCatalog._Bool(row[6])));
		rval.Add(new("snapshot", "sqlserver:property.snapshot".LookUp("Snapshot isolation"), row[7]));
		rval.Add(new("rcsi", "sqlserver:property.rcsi".LookUp("Read committed snapshot"), SqlServerCatalog._Bool(row[8])));
		rval.Add(new("containment", "sqlserver:property.containment".LookUp("Containment"), row[9]));
		rval.Add(new("useraccess", "sqlserver:property.useraccess".LookUp("User access"), row[10]));

		if(IsAccessible)
		{
			try
			{
				object? size = (await _QueryAsync("SELECT SUM(CAST(size AS bigint)) * 8 / 1024 FROM sys.database_files", cancellationToken).ConfigureAwait(false)).FirstOrDefault()?[0];
				rval.Add(new("size", "sqlserver:property.sizemb".LookUp("Size (MB)"), SqlServerCatalog._Long(size)));
			}
			catch(System.Data.Common.DbException) {}
		}
		return rval;
	}
}
