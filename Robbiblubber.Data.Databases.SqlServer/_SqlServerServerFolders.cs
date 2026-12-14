namespace Robbiblubber.Data.Databases.SqlServer;

using System.Data.Common;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class creates the folders of a SQL Server catalog that belong to the server: logins, server roles, credentials,
///          linked servers, server triggers and the jobs of the SQL Server Agent.</summary>
/// <remarks>The folders load on demand. Objects that SQL Server creates (logins such as <c>##MS_PolicyEventProcessingLogin##</c>,
///          <c>NT SERVICE\…</c> and <c>NT AUTHORITY\…</c>, fixed server roles) have the flag <see cref="CatalogItemFlag.SYSTEM"/>; disabled
///          logins, triggers and jobs have the flag <see cref="CatalogItemFlag.INVALID"/>.</remarks>
internal static class _SqlServerServerFolders
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a folder that loads on demand.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Server item.</param>
	/// <param name="symbol">Locale symbol.</param>
	/// <param name="text">Default text.</param>
	/// <param name="kind">Kind of the items.</param>
	/// <param name="load">Function that loads the items.</param>
	/// <returns>Returns the folder.</returns>
	private static CatalogFolder _Folder(SqlServerCatalog catalog, ICatalogItem parent, string symbol, string text, CatalogKind kind,
										 Func<CatalogFolder, CancellationToken, Task<IReadOnlyList<ICatalogItem>>> load)
	{
		return new CatalogFolder(catalog, parent, symbol, text, load, CatalogItemFlag.ON_DEMAND, kind);
	}


	/// <summary>Gets a property list.</summary>
	/// <param name="properties">Properties.</param>
	/// <returns>Returns the function that returns the properties.</returns>
	private static Func<CancellationToken, Task<IReadOnlyList<CatalogProperty>>> _Fixed(IReadOnlyList<CatalogProperty> properties)
	{
		return m => Task.FromResult(properties);
	}


	/// <summary>Gets the statements that add the members of a server role.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="column">Column of <c>sys.server_role_members</c> to filter: <c>role_principal_id</c> or
	///                      <c>member_principal_id</c>.</param>
	/// <param name="id">Principal ID.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements.</returns>
	private static async Task<List<string>> _GetServerRoleMembersAsync(SqlServerCatalog catalog, string column, long id, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync(null, "SELECT r.name, m.name FROM sys.server_role_members x JOIN sys.server_principals r ON r.principal_id = x.role_principal_id " +
															   "JOIN sys.server_principals m ON m.principal_id = x.member_principal_id WHERE x." + column + " = " + id + " ORDER BY 1, 2",
														 cancellationToken).ConfigureAwait(false);
		return rows.Select(m => "ALTER SERVER ROLE " + SqlServerCatalog._Quote(SqlServerCatalog._String(m[0])!) + " ADD MEMBER " + SqlServerCatalog._Quote(SqlServerCatalog._String(m[1])!) + ";")
				   .ToList();
	}


	/// <summary>Loads the logins.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the logins.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadLoginsAsync(SqlServerCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		_SqlServerSession session = await catalog._GetSessionAsync(cancellationToken).ConfigureAwait(false);
		List<object?[]> rows = await catalog._QueryAsync(null, "SELECT p.name, p.type, p.type_desc, p.is_disabled, p.default_database_name, p.default_language_name, p.create_date, " +
															   "p.modify_date, l.is_policy_checked, l.is_expiration_checked, p.principal_id FROM sys.server_principals p " +
															   "LEFT JOIN sys.sql_logins l ON l.principal_id = p.principal_id WHERE p.type IN ('S', 'U', 'G', 'E', 'X', 'C', 'K') ORDER BY p.name",
														 cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!, type = (SqlServerCatalog._String(m[1]) ?? "S").Trim();
			bool disabled = SqlServerCatalog._Bool(m[3]);
			bool system = (name.StartsWith("##", StringComparison.Ordinal) || name.StartsWith("NT SERVICE\\", StringComparison.OrdinalIgnoreCase) ||
						   name.StartsWith("NT AUTHORITY\\", StringComparison.OrdinalIgnoreCase));
			long id = (SqlServerCatalog._Long(m[10]) ?? 0);
			List<CatalogProperty> properties = [new("type", "databases:property.type".LookUp("Type"), SqlServerCatalog._String(m[2])),
												new("enabled", "sqlserver:property.enabled".LookUp("Enabled"), !disabled),
												new("defaultdatabase", "sqlserver:property.defaultdatabase".LookUp("Default database"), m[4]),
												new("language", "sqlserver:property.language".LookUp("Default language"), m[5]),
												new("created", "sqlserver:property.created".LookUp("Created"), m[6]),
												new("changed", "sqlserver:property.changed".LookUp("Last changed"), m[7])];
			if(type == "S")
			{
				properties.Add(new("policy", "sqlserver:property.policy".LookUp("Password policy"), SqlServerCatalog._Bool(m[8])));
				properties.Add(new("expiration", "sqlserver:property.expiration".LookUp("Password expiration"), SqlServerCatalog._Bool(m[9])));
			}

			return (ICatalogItem) new SqlServerObjectItem(catalog, folder, SqlServerKinds.Login, null, null, name, "LOGIN",
														  ((system ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE) | (disabled ? CatalogItemFlag.INVALID : CatalogItemFlag.NONE)),
														  qualifiedName: SqlServerCatalog._Quote(name))
			{
				IsEnabled = !disabled,
				_Properties = _Fixed(properties),
				_Actions = n => _SqlServerActions._ForLogin(name, !disabled, (system || string.Equals(name, session.Login, StringComparison.OrdinalIgnoreCase))),
				_Definition = async n =>
				{
					string quoted = SqlServerCatalog._Quote(name);
					string options = (((SqlServerCatalog._String(m[4]) is string db) ? (" DEFAULT_DATABASE = " + SqlServerCatalog._Quote(db)) : string.Empty) +
									  ((SqlServerCatalog._String(m[5]) is string lang) ? (", DEFAULT_LANGUAGE = " + SqlServerCatalog._Quote(lang)) : string.Empty)).TrimStart(',', ' ');
					StringBuilder rval = new();
					switch(type)
					{
						case "S":
							rval.Append("-- ").Append("sqlserver:definition.password".LookUp("The password cannot be read; replace it.")).Append('\n');
							rval.Append("CREATE LOGIN ").Append(quoted).Append(" WITH PASSWORD = N'<password>'").Append((options.Length > 0) ? (", " + options) : string.Empty)
								.Append(", CHECK_POLICY = ").Append(SqlServerCatalog._Bool(m[8]) ? "ON" : "OFF").Append(", CHECK_EXPIRATION = ").Append(SqlServerCatalog._Bool(m[9]) ? "ON" : "OFF")
								.Append(";\n");
							break;
						case "U" or "G":
							rval.Append("CREATE LOGIN ").Append(quoted).Append(" FROM WINDOWS").Append((options.Length > 0) ? (" WITH " + options) : string.Empty).Append(";\n");
							break;
						case "E" or "X":
							rval.Append("CREATE LOGIN ").Append(quoted).Append(" FROM EXTERNAL PROVIDER").Append((options.Length > 0) ? (" WITH " + options) : string.Empty).Append(";\n");
							break;
						default:
							return null;
					}
					if(disabled) { rval.Append("ALTER LOGIN ").Append(quoted).Append(" DISABLE;\n"); }
					foreach(string i in await _GetServerRoleMembersAsync(catalog, "member_principal_id", id, n).ConfigureAwait(false)) { rval.Append(i).Append('\n'); }
					return rval.ToString();
				}
			};
		}).ToList();
	}


	/// <summary>Loads the server roles.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the server roles.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadServerRolesAsync(SqlServerCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync(null, "SELECT p.name, p.is_fixed_role, p.principal_id, p.create_date, (SELECT COUNT(*) FROM sys.server_role_members x " +
															   "WHERE x.role_principal_id = p.principal_id) FROM sys.server_principals p WHERE p.type = 'R' ORDER BY p.name",
														 cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!;
			bool fixedRole = (SqlServerCatalog._Bool(m[1]) || (name == "public"));
			long id = (SqlServerCatalog._Long(m[2]) ?? 0);
			return (ICatalogItem) new SqlServerObjectItem(catalog, folder, SqlServerKinds.ServerRole, null, null, name, "SERVER ROLE", (fixedRole ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE),
														  qualifiedName: SqlServerCatalog._Quote(name))
			{
				_Properties = _Fixed([new("fixed", "sqlserver:property.fixedrole".LookUp("Fixed role"), fixedRole),
									  new("members", "sqlserver:property.members".LookUp("Members"), SqlServerCatalog._Long(m[4])),
									  new("created", "sqlserver:property.created".LookUp("Created"), m[3])]),
				_Actions = n => (fixedRole ? [] : _SqlServerActions._ForServerObject("DROP SERVER ROLE " + SqlServerCatalog._Quote(name))),
				_Definition = async n =>
				{
					StringBuilder rval = new();
					if(!fixedRole) { rval.Append("CREATE SERVER ROLE ").Append(SqlServerCatalog._Quote(name)).Append(";\n"); }
					foreach(string i in await _GetServerRoleMembersAsync(catalog, "role_principal_id", id, n).ConfigureAwait(false)) { rval.Append(i).Append('\n'); }
					return ((rval.Length == 0) ? null : rval.ToString());
				}
			};
		}).ToList();
	}


	/// <summary>Loads the credentials.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the credentials.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadCredentialsAsync(SqlServerCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync(null, "SELECT c.name, c.credential_identity, c.create_date, c.modify_date FROM sys.credentials c ORDER BY c.name",
														 cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!, identity = (SqlServerCatalog._String(m[1]) ?? string.Empty);
			CatalogItemFlag flags = (name.StartsWith("##", StringComparison.Ordinal) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE);
			return (ICatalogItem) new SqlServerObjectItem(catalog, folder, SqlServerKinds.Credential, null, null, name, "CREDENTIAL", flags, qualifiedName: SqlServerCatalog._Quote(name))
			{
				_Properties = _Fixed([new("identity", "sqlserver:property.identity".LookUp("Identity"), identity),
									  new("created", "sqlserver:property.created".LookUp("Created"), m[2]),
									  new("changed", "sqlserver:property.changed".LookUp("Last changed"), m[3])]),
				_Actions = n => (flags.HasFlag(CatalogItemFlag.SYSTEM) ? [] : _SqlServerActions._ForServerObject("DROP CREDENTIAL " + SqlServerCatalog._Quote(name))),
				_Definition = n => Task.FromResult<string?>("-- " + "sqlserver:definition.secret".LookUp("The secret cannot be read; replace it.") + "\n" +
															"CREATE CREDENTIAL " + SqlServerCatalog._Quote(name) + " WITH IDENTITY = " + SqlServerCatalog._Literal(identity) +
															", SECRET = N'<secret>';\n")
			};
		}).ToList();
	}


	/// <summary>Loads the linked servers.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the linked servers.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadLinkedServersAsync(SqlServerCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync(null, "SELECT s.name, s.product, s.provider, s.data_source, s.catalog, s.is_rpc_out_enabled, s.is_data_access_enabled, s.modify_date " +
															   "FROM sys.servers s WHERE s.is_linked = 1 ORDER BY s.name", cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!;
			string? text(int i) => SqlServerCatalog._NullIfEmpty(SqlServerCatalog._String(m[i]));
			return (ICatalogItem) new SqlServerObjectItem(catalog, folder, SqlServerKinds.LinkedServer, null, null, name, "LINKED SERVER", CatalogItemFlag.NONE,
														  qualifiedName: SqlServerCatalog._Quote(name))
			{
				_Properties = _Fixed([new("product", "sqlserver:property.product".LookUp("Product"), text(1)),
									  new("provider", "sqlserver:property.provider".LookUp("Provider"), text(2)),
									  new("datasource", "sqlserver:property.datasource".LookUp("Data source"), text(3)),
									  new("catalog", "sqlserver:property.catalog".LookUp("Catalog"), text(4)),
									  new("rpcout", "sqlserver:property.rpcout".LookUp("RPC out"), SqlServerCatalog._Bool(m[5])),
									  new("dataaccess", "sqlserver:property.dataaccess".LookUp("Data access"), SqlServerCatalog._Bool(m[6])),
									  new("changed", "sqlserver:property.changed".LookUp("Last changed"), m[7])]),
				_Actions = n => _SqlServerActions._ForServerObject("EXEC master.dbo.sp_dropserver @server = " + SqlServerCatalog._Literal(name) + ", @droplogins = 'droplogins'"),
				_Definition = n =>
				{
					StringBuilder rval = new("EXEC master.dbo.sp_addlinkedserver @server = " + SqlServerCatalog._Literal(name));
					void add(string parameter, string? value)
					{
						if(value is not null) { rval.Append(", ").Append(parameter).Append(" = ").Append(SqlServerCatalog._Literal(value)); }
					}
					add("@srvproduct", (text(1) ?? ((text(2) is null) ? null : string.Empty)));
					add("@provider", text(2));
					add("@datasrc", text(3));
					add("@catalog", text(4));
					return Task.FromResult<string?>(rval.Append(";\n").ToString());
				}
			};
		}).ToList();
	}


	/// <summary>Loads the server triggers.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the triggers.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadServerTriggersAsync(SqlServerCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync(null, "SELECT t.name, t.object_id, t.is_disabled, t.is_ms_shipped, t.create_date, t.modify_date, (SELECT STRING_AGG(e.type_desc, ', ') " +
															   "FROM sys.server_trigger_events e WHERE e.object_id = t.object_id) FROM sys.server_triggers t ORDER BY t.name",
														 cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!;
			long id = (SqlServerCatalog._Long(m[1]) ?? 0);
			bool disabled = SqlServerCatalog._Bool(m[2]), system = SqlServerCatalog._Bool(m[3]);
			return (ICatalogItem) new SqlServerObjectItem(catalog, folder, CatalogKind.Trigger, null, null, name, "TR",
														  ((system ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE) | (disabled ? CatalogItemFlag.INVALID : CatalogItemFlag.NONE)),
														  id, SqlServerCatalog._Quote(name))
			{
				IsEnabled = !disabled,
				_Properties = _Fixed([new("enabled", "sqlserver:property.enabled".LookUp("Enabled"), !disabled),
									  new("events", "sqlserver:property.events".LookUp("Events"), m[6]),
									  new("created", "sqlserver:property.created".LookUp("Created"), m[4]),
									  new("changed", "sqlserver:property.changed".LookUp("Last changed"), m[5])]),
				_Actions = n => _SqlServerActions._ForTrigger(null, SqlServerCatalog._Quote(name), "ALL SERVER", !disabled, system),
				_Definition = async n =>
				{
					List<object?[]> def = await catalog._QueryAsync(null, "SELECT definition FROM sys.server_sql_modules WHERE object_id = " + id, n).ConfigureAwait(false);
					return SqlServerObjectItem._Terminate(SqlServerCatalog._String(def.FirstOrDefault()?[0]));
				}
			};
		}).ToList();
	}


	/// <summary>Loads the jobs of the SQL Server Agent.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the jobs; running jobs are named with a mark.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _LoadJobsAsync(SqlServerCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync(null, "SELECT j.name, j.enabled, j.description, c.name, SUSER_SNAME(j.owner_sid), j.date_created, j.date_modified, " +
															   "CASE WHEN EXISTS (SELECT 1 FROM msdb.dbo.sysjobactivity a WHERE a.job_id = j.job_id AND a.session_id = " +
															   "(SELECT MAX(s.session_id) FROM msdb.dbo.syssessions s) AND a.start_execution_date IS NOT NULL AND a.stop_execution_date IS NULL) " +
															   "THEN 1 ELSE 0 END, h.run_status, msdb.dbo.agent_datetime(h.run_date, h.run_time), " +
															   "(SELECT STRING_AGG(sc.name, ', ') FROM msdb.dbo.sysjobschedules js JOIN msdb.dbo.sysschedules sc ON sc.schedule_id = js.schedule_id " +
															   "WHERE js.job_id = j.job_id) FROM msdb.dbo.sysjobs j LEFT JOIN msdb.dbo.syscategories c ON c.category_id = j.category_id " +
															   "OUTER APPLY (SELECT TOP (1) x.run_status, x.run_date, x.run_time FROM msdb.dbo.sysjobhistory x WHERE x.job_id = j.job_id " +
															   "AND x.step_id = 0 ORDER BY x.instance_id DESC) h ORDER BY j.name", cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string name = SqlServerCatalog._String(m[0])!;
			bool enabled = SqlServerCatalog._Bool(m[1]), running = SqlServerCatalog._Bool(m[7]);
			string? outcome = SqlServerCatalog._Long(m[8]) switch
			{
				0 => "sqlserver:job.failed".LookUp("Failed"),
				1 => "sqlserver:job.succeeded".LookUp("Succeeded"),
				2 => "sqlserver:job.retry".LookUp("Retry"),
				3 => "sqlserver:job.canceled".LookUp("Cancelled"),
				4 => "sqlserver:job.running".LookUp("Running"),
				_ => null
			};
			return (ICatalogItem) new SqlServerObjectItem(catalog, folder, SqlServerKinds.AgentJob, null, null, name, "JOB", (enabled ? CatalogItemFlag.NONE : CatalogItemFlag.INVALID),
														  qualifiedName: SqlServerCatalog._Quote(name))
			{
				IsEnabled = enabled,
				_DisplayName = (running ? (name + " (" + "sqlserver:job.running".LookUp("Running") + ")") : null),
				_Properties = _Fixed([new("enabled", "sqlserver:property.enabled".LookUp("Enabled"), enabled),
									  new("running", "sqlserver:property.running".LookUp("Running"), running),
									  new("description", "sqlserver:property.description".LookUp("Description"), SqlServerCatalog._NullIfEmpty(SqlServerCatalog._String(m[2]))),
									  new("category", "sqlserver:property.category".LookUp("Category"), m[3]),
									  new("owner", "sqlserver:property.owner".LookUp("Owner"), m[4]),
									  new("schedules", "sqlserver:property.schedules".LookUp("Schedules"), m[10]),
									  new("lastrun", "sqlserver:property.lastrun".LookUp("Last run"), m[9]),
									  new("outcome", "sqlserver:property.outcome".LookUp("Last outcome"), outcome),
									  new("created", "sqlserver:property.created".LookUp("Created"), m[5]),
									  new("changed", "sqlserver:property.changed".LookUp("Last changed"), m[6])]),
				_Actions = n => _SqlServerActions._ForJob(name),
				_Definition = async n =>
				{
					string job = SqlServerCatalog._Literal(name);
					List<object?[]> steps = await catalog._QueryAsync(null, "SELECT s.step_id, s.step_name, s.subsystem, s.command, s.database_name, s.on_success_action, s.on_fail_action, " +
																			"s.retry_attempts, s.retry_interval FROM msdb.dbo.sysjobsteps s JOIN msdb.dbo.sysjobs j ON j.job_id = s.job_id " +
																			"WHERE j.name = " + job + " ORDER BY s.step_id", n).ConfigureAwait(false);
					StringBuilder rval = new("EXEC msdb.dbo.sp_add_job @job_name = " + job + ", @enabled = " + (enabled ? "1" : "0"));
					if(SqlServerCatalog._NullIfEmpty(SqlServerCatalog._String(m[2])) is string description) { rval.Append(", @description = ").Append(SqlServerCatalog._Literal(description)); }
					if(SqlServerCatalog._String(m[3]) is string category) { rval.Append(", @category_name = ").Append(SqlServerCatalog._Literal(category)); }
					rval.Append(";\n");
					foreach(object?[] i in steps)
					{
						rval.Append("EXEC msdb.dbo.sp_add_jobstep @job_name = ").Append(job).Append(", @step_id = ").Append(SqlServerCatalog._Long(i[0]))
							.Append(", @step_name = ").Append(SqlServerCatalog._Literal(SqlServerCatalog._String(i[1]) ?? string.Empty))
							.Append(", @subsystem = ").Append(SqlServerCatalog._Literal(SqlServerCatalog._String(i[2]) ?? "TSQL"));
						if(SqlServerCatalog._String(i[4]) is string db) { rval.Append(", @database_name = ").Append(SqlServerCatalog._Literal(db)); }
						rval.Append(", @on_success_action = ").Append(SqlServerCatalog._Long(i[5])).Append(", @on_fail_action = ").Append(SqlServerCatalog._Long(i[6]))
							.Append(", @retry_attempts = ").Append(SqlServerCatalog._Long(i[7])).Append(", @retry_interval = ").Append(SqlServerCatalog._Long(i[8]))
							.Append(",\n    @command = ").Append(SqlServerCatalog._Literal(SqlServerCatalog._String(i[3]) ?? string.Empty)).Append(";\n");
					}
					rval.Append("EXEC msdb.dbo.sp_add_jobserver @job_name = ").Append(job).Append(";\n");
					return rval.ToString();
				}
			};
		}).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the folders of the server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Server item.</param>
	/// <param name="session">Session information.</param>
	/// <returns>Returns the folders.</returns>
	internal static IReadOnlyList<ICatalogItem> _Create(SqlServerCatalog catalog, ICatalogItem parent, _SqlServerSession session)
	{
		return [_Folder(catalog, parent, "sqlserver:folder.logins", "Logins", SqlServerKinds.Login, (m, n) => _LoadLoginsAsync(catalog, m, n)),
				_Folder(catalog, parent, "sqlserver:folder.serverroles", "Server Roles", SqlServerKinds.ServerRole, (m, n) => _LoadServerRolesAsync(catalog, m, n)),
				_Folder(catalog, parent, "sqlserver:folder.credentials", "Credentials", SqlServerKinds.Credential, (m, n) => _LoadCredentialsAsync(catalog, m, n)),
				_Folder(catalog, parent, "sqlserver:folder.linkedservers", "Linked Servers", SqlServerKinds.LinkedServer, (m, n) => _LoadLinkedServersAsync(catalog, m, n)),
				_Folder(catalog, parent, "sqlserver:folder.servertriggers", "Server Triggers", CatalogKind.Trigger, (m, n) => _LoadServerTriggersAsync(catalog, m, n)),
				_Folder(catalog, parent, "sqlserver:folder.jobs", "SQL Server Agent Jobs", SqlServerKinds.AgentJob, (m, n) => _LoadJobsAsync(catalog, m, n))];
	}
}
