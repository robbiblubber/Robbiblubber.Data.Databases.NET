namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Text;



/// <summary>This class loads the casts, procedural languages, event triggers, publications, subscriptions and foreign data objects
///          (wrappers, servers and user mappings) of the database of a connection.</summary>
/// <remarks><para>The items are <see cref="PostgreSqlObjectItem"/>s; their definitions are written when they are shown.</para>
///          <para>The connection string of a subscription can only be read by superusers; for other users, the definition has
///          an empty connection string and a comment.</para>
///          <para>Casts and languages of the system (object identifiers below 16384) and of extensions are flagged
///          <see cref="CatalogItemFlag.SYSTEM"/>, so they are hidden with the system objects and have no actions.</para></remarks>
internal static class _PostgreSqlServerObjects
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Indentation of continued lines in definitions.</summary>
	private const string _INDENT = "\n    ";

	/// <summary>First object identifier of objects that are not created with the database cluster.</summary>
	private const long _FIRST_NORMAL_OID = 16384;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an OPTIONS clause of options as PostgreSQL stores them (<c>name=value</c>).</summary>
	/// <param name="options">Options.</param>
	/// <returns>Returns the clause with a leading line break and indentation, empty if there are no options.</returns>
	internal static string _Options(IReadOnlyList<string> options)
	{
		if(options.Count == 0) { return string.Empty; }

		IEnumerable<string> parts = options.Select(m =>
		{
			int n = m.IndexOf('=');
			return ((n < 0) ? (PostgreSqlCatalog._Quote(m) + " ''") : (PostgreSqlCatalog._Quote(m[..n]) + " " + PostgreSqlCatalog._Literal(m[(n + 1)..])));
		});
		return (_INDENT + "OPTIONS (" + string.Join(", ", parts) + ")");
	}


	/// <summary>Loads the casts of the database.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the casts, sorted by source and target type; the name is <c>source AS target</c>, the qualified name the
	///          same in parentheses, as it is written in <c>DROP CAST</c>.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadCastsAsync(PostgreSqlCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT c.oid::bigint, format_type(c.castsource, NULL), format_type(c.casttarget, NULL), c.castcontext::text, c.castmethod::text, " +
														 "CASE WHEN c.castfunc <> 0 THEN quote_ident(n.nspname) || '.' || quote_ident(p.proname) || '(' || pg_get_function_identity_arguments(p.oid) || ')' END, " +
														 "obj_description(c.oid, 'pg_cast'), (c.oid < " + _FIRST_NORMAL_OID.ToString() + " OR NOT " + _PostgreSqlObjects._NotInExtension("pg_cast", "c") + ") " +
														 "FROM pg_cast c LEFT JOIN pg_proc p ON p.oid = c.castfunc LEFT JOIN pg_namespace n ON n.oid = p.pronamespace ORDER BY 8, 2, 3",
														 cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string source = PostgreSqlCatalog._String(i[1])!, target = PostgreSqlCatalog._String(i[2])!, name = (source + " AS " + target), qualified = ("(" + name + ")");
			string context = (PostgreSqlCatalog._String(i[3]) ?? "e"), method = (PostgreSqlCatalog._String(i[4]) ?? "f");
			string? function = PostgreSqlCatalog._String(i[5]), comment = PostgreSqlCatalog._String(i[6]);

			string how = method switch { "b" => "WITHOUT FUNCTION", "i" => "WITH INOUT", _ => ("WITH FUNCTION " + function) };
			string when = context switch { "a" => "ASSIGNMENT", "i" => "IMPLICIT", _ => "EXPLICIT" };
			StringBuilder def = new StringBuilder("CREATE CAST ").Append(qualified).Append(_INDENT).Append(how);
			if(context != "e") { def.Append(_INDENT).Append("AS ").Append(when); }
			string definition = def.Append(";\n").Append(_PostgreSqlObjects._Comment("CAST", qualified, comment)).ToString();

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.Cast, PostgreSqlCatalog._Long(i[0]), null, name, qualified, (source + " → " + target),
											  (PostgreSqlCatalog._Bool(i[7]) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE), m => Task.FromResult<string?>(definition),
											  [_PostgreSqlObjects._Property("source", "Source type", source),
											   _PostgreSqlObjects._Property("target", "Target type", target),
											   _PostgreSqlObjects._Property("castcontext", "Applied", when),
											   _PostgreSqlObjects._Property("castmethod", "Method", method switch { "b" => "WITHOUT FUNCTION", "i" => "INOUT", _ => "FUNCTION" }),
											   _PostgreSqlObjects._Property("function", "Function", function),
											   _PostgreSqlObjects._Property("comment", "Comment", comment)]));
		}
		return rval;
	}


	/// <summary>Loads the procedural languages of the database.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the languages, user languages first; <c>internal</c>, <c>c</c> and <c>sql</c> are built in, so their
	///          definition is only a comment.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadLanguagesAsync(PostgreSqlCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT l.oid::bigint, l.lanname::text, l.lanpltrusted, l.lanispl, pg_get_userbyid(l.lanowner)::text, " +
														 _QualifiedProc("l.lanplcallfoid") + ", " + _QualifiedProc("l.laninline") + ", " + _QualifiedProc("l.lanvalidator") + ", " +
														 "obj_description(l.oid, 'pg_language'), (l.oid < " + _FIRST_NORMAL_OID.ToString() + " OR NOT " + _PostgreSqlObjects._NotInExtension("pg_language", "l") + "), " +
														 "(SELECT x.extname::text FROM pg_depend e JOIN pg_extension x ON x.oid = e.refobjid WHERE e.classid = 'pg_language'::regclass " +
														 "AND e.objid = l.oid AND e.refclassid = 'pg_extension'::regclass AND e.deptype = 'e' LIMIT 1), " +
														 "(SELECT count(*) FROM pg_proc f WHERE f.prolang = l.oid) " +
														 "FROM pg_language l ORDER BY 10, 2", cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!, quoted = PostgreSqlCatalog._Quote(name), owner = (PostgreSqlCatalog._String(i[4]) ?? string.Empty);
			bool trusted = PostgreSqlCatalog._Bool(i[2]), procedural = PostgreSqlCatalog._Bool(i[3]);
			string? handler = PostgreSqlCatalog._String(i[5]), inline = PostgreSqlCatalog._String(i[6]), validator = PostgreSqlCatalog._String(i[7]);
			string? comment = PostgreSqlCatalog._String(i[8]), extension = PostgreSqlCatalog._String(i[10]);

			StringBuilder def = new();
			if(!procedural)
			{
				def.Append("-- ").Append(quoted).Append(" is built into PostgreSQL; it has no CREATE LANGUAGE.\n");
			}
			else
			{
				if(extension is not null) { def.Append("-- ").Append(quoted).Append(" belongs to the extension ").Append(PostgreSqlCatalog._Quote(extension)).Append(".\n"); }
				def.Append("CREATE ").Append(trusted ? "TRUSTED " : string.Empty).Append("LANGUAGE ").Append(quoted);
				if(handler is not null) { def.Append(_INDENT).Append("HANDLER ").Append(handler); }
				if(inline is not null) { def.Append(_INDENT).Append("INLINE ").Append(inline); }
				if(validator is not null) { def.Append(_INDENT).Append("VALIDATOR ").Append(validator); }
				def.Append(";\n");
				if(owner.Length > 0) { def.Append("ALTER LANGUAGE ").Append(quoted).Append(" OWNER TO ").Append(PostgreSqlCatalog._Quote(owner)).Append(";\n"); }
				def.Append(_PostgreSqlObjects._Comment("LANGUAGE", quoted, comment));
			}
			string definition = def.ToString();

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.Language, PostgreSqlCatalog._Long(i[0]), null, name, quoted, null,
											  (PostgreSqlCatalog._Bool(i[9]) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE), m => Task.FromResult<string?>(definition),
											  [_PostgreSqlObjects._Property("trusted", "Trusted", trusted),
											   _PostgreSqlObjects._Property("procedural", "Procedural", procedural),
											   _PostgreSqlObjects._Property("handler", "Handler", handler),
											   _PostgreSqlObjects._Property("inline", "Inline handler", inline),
											   _PostgreSqlObjects._Property("validator", "Validator", validator),
											   _PostgreSqlObjects._Property("extension", "Extension", extension),
											   _PostgreSqlObjects._Property("functioncount", "Functions", PostgreSqlCatalog._Long(i[11])),
											   _PostgreSqlObjects._Property("owner", "Owner", owner),
											   _PostgreSqlObjects._Property("comment", "Comment", comment)]));
		}
		return rval;
	}


	/// <summary>Loads the event triggers of the database.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the event triggers; disabled ones are flagged <see cref="CatalogItemFlag.INVALID"/>.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadEventTriggersAsync(PostgreSqlCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT e.oid::bigint, e.evtname::text, e.evtevent::text, pg_get_userbyid(e.evtowner)::text, " + _QualifiedProc("e.evtfoid") + ", " +
														 "e.evtenabled::text, e.evttags, obj_description(e.oid, 'pg_event_trigger') FROM pg_event_trigger e ORDER BY e.evtname",
														 cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!, quoted = PostgreSqlCatalog._Quote(name), enabled = (PostgreSqlCatalog._String(i[5]) ?? "O");
			IReadOnlyList<string> tags = PostgreSqlCatalog._Strings(i[6]);
			string? comment = PostgreSqlCatalog._String(i[7]);

			StringBuilder def = new StringBuilder("CREATE EVENT TRIGGER ").Append(quoted).Append(" ON ").Append(PostgreSqlCatalog._String(i[2]));
			if(tags.Count > 0) { def.Append(_INDENT).Append("WHEN TAG IN (").Append(string.Join(", ", tags.Select(PostgreSqlCatalog._Literal))).Append(')'); }
			def.Append(_INDENT).Append("EXECUTE FUNCTION ").Append(PostgreSqlCatalog._String(i[4])).Append("();\n");
			switch(enabled)
			{
				case "D": def.Append("ALTER EVENT TRIGGER ").Append(quoted).Append(" DISABLE;\n"); break;
				case "R": def.Append("ALTER EVENT TRIGGER ").Append(quoted).Append(" ENABLE REPLICA;\n"); break;
				case "A": def.Append("ALTER EVENT TRIGGER ").Append(quoted).Append(" ENABLE ALWAYS;\n"); break;
			}
			string definition = def.Append(_PostgreSqlObjects._Comment("EVENT TRIGGER", quoted, comment)).ToString();

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.EventTrigger, PostgreSqlCatalog._Long(i[0]), null, name, quoted, null,
											  ((enabled == "D") ? CatalogItemFlag.INVALID : CatalogItemFlag.NONE), m => Task.FromResult<string?>(definition),
											  [_PostgreSqlObjects._Property("event", "Event", PostgreSqlCatalog._String(i[2])),
											   _PostgreSqlObjects._Property("tags", "Tags", ((tags.Count == 0) ? null : string.Join(", ", tags))),
											   _PostgreSqlObjects._Property("function", "Function", PostgreSqlCatalog._String(i[4])),
											   _PostgreSqlObjects._Property("enabled", "Enabled", (enabled != "D")),
											   _PostgreSqlObjects._Property("owner", "Owner", PostgreSqlCatalog._String(i[3])),
											   _PostgreSqlObjects._Property("comment", "Comment", comment)]));
		}
		return rval;
	}


	/// <summary>Loads the publications of the database.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the publications.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadPublicationsAsync(PostgreSqlCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT p.oid::bigint, p.pubname::text, pg_get_userbyid(p.pubowner)::text, p.puballtables, p.pubinsert, p.pubupdate, p.pubdelete, " +
														 "COALESCE((to_jsonb(p) ->> 'pubtruncate')::boolean, false), COALESCE((to_jsonb(p) ->> 'pubviaroot')::boolean, false), " +
														 "obj_description(p.oid, 'pg_publication'), current_setting('server_version_num')::int, " +
														 "(SELECT count(*) FROM pg_publication_rel r WHERE r.prpubid = p.oid) " +
														 "FROM pg_publication p ORDER BY p.pubname", cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			long oid = PostgreSqlCatalog._Long(i[0]);
			string name = PostgreSqlCatalog._String(i[1])!, quoted = PostgreSqlCatalog._Quote(name);
			bool all = PostgreSqlCatalog._Bool(i[3]), root = PostgreSqlCatalog._Bool(i[8]);
			string? comment = PostgreSqlCatalog._String(i[9]);
			int version = (int) PostgreSqlCatalog._Long(i[10]);

			List<string> publish = [];
			if(PostgreSqlCatalog._Bool(i[4])) { publish.Add("insert"); }
			if(PostgreSqlCatalog._Bool(i[5])) { publish.Add("update"); }
			if(PostgreSqlCatalog._Bool(i[6])) { publish.Add("delete"); }
			if(PostgreSqlCatalog._Bool(i[7])) { publish.Add("truncate"); }

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.Publication, oid, null, name, quoted, null, CatalogItemFlag.NONE,
											  m => _GetPublicationDefinitionAsync(catalog, oid, quoted, all, publish, root, comment, version, m),
											  [_PostgreSqlObjects._Property("alltables", "All tables", all),
											   _PostgreSqlObjects._Property("tablecount", "Tables", (all ? null : PostgreSqlCatalog._Long(i[11]))),
											   _PostgreSqlObjects._Property("publish", "Publishes", string.Join(", ", publish)),
											   _PostgreSqlObjects._Property("viaroot", "Via partition root", root),
											   _PostgreSqlObjects._Property("owner", "Owner", PostgreSqlCatalog._String(i[2])),
											   _PostgreSqlObjects._Property("comment", "Comment", comment)]));
		}
		return rval;
	}


	/// <summary>Loads the subscriptions of the database.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the subscriptions; disabled ones are flagged <see cref="CatalogItemFlag.INVALID"/>.</returns>
	/// <remarks>The connection string is only read if the user may read it.</remarks>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadSubscriptionsAsync(PostgreSqlCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		object?[] head = (await catalog._QueryAsync("SELECT has_column_privilege('pg_subscription', 'subconninfo', 'SELECT'), current_setting('server_version_num')::int",
													cancellationToken).ConfigureAwait(false))[0];
		bool conninfo = PostgreSqlCatalog._Bool(head[0]);
		int version = (int) PostgreSqlCatalog._Long(head[1]);

		List<object?[]> rows = await catalog._QueryAsync("SELECT s.oid::bigint, s.subname::text, pg_get_userbyid(s.subowner)::text, s.subenabled, s.subslotname::text, " +
														 "s.subsynccommit, s.subpublications, obj_description(s.oid, 'pg_subscription'), " +
														 (conninfo ? "s.subconninfo" : "NULL::text") + ", " +
														 ((version >= 140000) ? "s.subbinary, s.substream::text" : "false, 'f'") + ", " +
														 ((version >= 150000) ? "s.subdisableonerr" : "false") + " " +
														 "FROM pg_subscription s WHERE s.subdbid = (SELECT d.oid FROM pg_database d WHERE d.datname = current_database()) " +
														 "ORDER BY s.subname", cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!, quoted = PostgreSqlCatalog._Quote(name);
			bool enabled = PostgreSqlCatalog._Bool(i[3]), binary = PostgreSqlCatalog._Bool(i[9]), disableOnError = PostgreSqlCatalog._Bool(i[11]);
			string? slot = PostgreSqlCatalog._String(i[4]), comment = PostgreSqlCatalog._String(i[7]), connection = PostgreSqlCatalog._String(i[8]);
			string sync = (PostgreSqlCatalog._String(i[5]) ?? "off");
			string streaming = (PostgreSqlCatalog._String(i[10]) switch { "t" or "true" => "on", "p" => "parallel", _ => "off" });
			IReadOnlyList<string> publications = PostgreSqlCatalog._Strings(i[6]);

			List<string> options = [];
			if(!enabled) { options.Add("enabled = false"); }
			if(slot != name) { options.Add("slot_name = " + ((slot is null) ? "NONE" : PostgreSqlCatalog._Literal(slot))); }
			if(sync != "off") { options.Add("synchronous_commit = " + PostgreSqlCatalog._Literal(sync)); }
			if(binary) { options.Add("binary = true"); }
			if(streaming != ((version >= 180000) ? "parallel" : "off")) { options.Add("streaming = " + streaming); }
			if(disableOnError) { options.Add("disable_on_error = true"); }

			StringBuilder def = new();
			if(connection is null) { def.Append("-- ").Append("The connection string can only be read by superusers.").Append('\n'); }
			def.Append("CREATE SUBSCRIPTION ").Append(quoted)
			   .Append(_INDENT).Append("CONNECTION ").Append(PostgreSqlCatalog._Literal(connection ?? string.Empty))
			   .Append(_INDENT).Append("PUBLICATION ").Append(string.Join(", ", publications.Select(PostgreSqlCatalog._Quote)));
			if(options.Count > 0) { def.Append(_INDENT).Append("WITH (").Append(string.Join(", ", options)).Append(')'); }
			string definition = def.Append(";\n").Append(_PostgreSqlObjects._Comment("SUBSCRIPTION", quoted, comment)).ToString();

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.Subscription, PostgreSqlCatalog._Long(i[0]), null, name, quoted, null,
											  (enabled ? CatalogItemFlag.NONE : CatalogItemFlag.INVALID), m => Task.FromResult<string?>(definition),
											  [_PostgreSqlObjects._Property("publications", "Publications", string.Join(", ", publications)),
											   _PostgreSqlObjects._Property("enabled", "Enabled", enabled),
											   _PostgreSqlObjects._Property("slot", "Replication slot", slot),
											   _PostgreSqlObjects._Property("synchronouscommit", "Synchronous commit", sync),
											   _PostgreSqlObjects._Property("owner", "Owner", PostgreSqlCatalog._String(i[2])),
											   _PostgreSqlObjects._Property("comment", "Comment", comment)]));
		}
		return rval;
	}


	/// <summary>Loads the foreign data wrappers of the database.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the foreign data wrappers.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadForeignDataWrappersAsync(PostgreSqlCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT w.oid::bigint, w.fdwname::text, pg_get_userbyid(w.fdwowner)::text, " +
														 _QualifiedProc("w.fdwhandler") + ", " + _QualifiedProc("w.fdwvalidator") + ", w.fdwoptions, " +
														 "obj_description(w.oid, 'pg_foreign_data_wrapper'), " +
														 "(SELECT count(*) FROM pg_foreign_server s WHERE s.srvfdw = w.oid) " +
														 "FROM pg_foreign_data_wrapper w ORDER BY w.fdwname", cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!, quoted = PostgreSqlCatalog._Quote(name);
			string? handler = PostgreSqlCatalog._String(i[3]), validator = PostgreSqlCatalog._String(i[4]), comment = PostgreSqlCatalog._String(i[6]);
			IReadOnlyList<string> options = PostgreSqlCatalog._Strings(i[5]);

			StringBuilder def = new StringBuilder("CREATE FOREIGN DATA WRAPPER ").Append(quoted);
			if(handler is not null) { def.Append(_INDENT).Append("HANDLER ").Append(handler); }
			if(validator is not null) { def.Append(_INDENT).Append("VALIDATOR ").Append(validator); }
			string definition = def.Append(_Options(options)).Append(";\n").Append(_PostgreSqlObjects._Comment("FOREIGN DATA WRAPPER", quoted, comment)).ToString();

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.ForeignDataWrapper, PostgreSqlCatalog._Long(i[0]), null, name, quoted, null, CatalogItemFlag.NONE,
											  m => Task.FromResult<string?>(definition),
											  [_PostgreSqlObjects._Property("handler", "Handler", handler),
											   _PostgreSqlObjects._Property("validator", "Validator", validator),
											   _PostgreSqlObjects._Property("options", "Options", ((options.Count == 0) ? null : string.Join(", ", options))),
											   _PostgreSqlObjects._Property("servercount", "Servers", PostgreSqlCatalog._Long(i[7])),
											   _PostgreSqlObjects._Property("owner", "Owner", PostgreSqlCatalog._String(i[2])),
											   _PostgreSqlObjects._Property("comment", "Comment", comment)]));
		}
		return rval;
	}


	/// <summary>Loads the foreign servers of the database.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the foreign servers.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadForeignServersAsync(PostgreSqlCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT s.oid::bigint, s.srvname::text, w.fdwname::text, pg_get_userbyid(s.srvowner)::text, s.srvtype, s.srvversion, " +
														 "s.srvoptions, obj_description(s.oid, 'pg_foreign_server') " +
														 "FROM pg_foreign_server s JOIN pg_foreign_data_wrapper w ON w.oid = s.srvfdw ORDER BY s.srvname", cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!, quoted = PostgreSqlCatalog._Quote(name), wrapper = PostgreSqlCatalog._String(i[2])!;
			string? type = PostgreSqlCatalog._String(i[4]), version = PostgreSqlCatalog._String(i[5]), comment = PostgreSqlCatalog._String(i[7]);
			IReadOnlyList<string> options = PostgreSqlCatalog._Strings(i[6]);

			StringBuilder def = new StringBuilder("CREATE SERVER ").Append(quoted);
			if(type is not null) { def.Append(" TYPE ").Append(PostgreSqlCatalog._Literal(type)); }
			if(version is not null) { def.Append(" VERSION ").Append(PostgreSqlCatalog._Literal(version)); }
			def.Append(_INDENT).Append("FOREIGN DATA WRAPPER ").Append(PostgreSqlCatalog._Quote(wrapper));
			string definition = def.Append(_Options(options)).Append(";\n").Append(_PostgreSqlObjects._Comment("SERVER", quoted, comment)).ToString();

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.ForeignServer, PostgreSqlCatalog._Long(i[0]), null, name, quoted, null, CatalogItemFlag.NONE,
											  m => Task.FromResult<string?>(definition),
											  [_PostgreSqlObjects._Property("wrapper", "Foreign data wrapper", wrapper),
											   _PostgreSqlObjects._Property("servertype", "Type", type),
											   _PostgreSqlObjects._Property("serverversion", "Server version", version),
											   _PostgreSqlObjects._Property("options", "Options", ((options.Count == 0) ? null : string.Join(", ", options))),
											   _PostgreSqlObjects._Property("owner", "Owner", PostgreSqlCatalog._String(i[3])),
											   _PostgreSqlObjects._Property("comment", "Comment", comment)]));
		}
		return rval;
	}


	/// <summary>Loads the user mappings of the database.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the user mappings, named after their roles (<c>PUBLIC</c> for all roles) and shown as <c>role @ server</c>.</returns>
	/// <remarks>The options are only shown to the users PostgreSQL shows them to (<c>pg_user_mappings</c>): the owner of the
	///          server and the user of the mapping.</remarks>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadUserMappingsAsync(PostgreSqlCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT u.umid::bigint, u.srvname::text, CASE WHEN u.umuser = 0 THEN NULL ELSE u.usename::text END, u.umoptions " +
														 "FROM pg_user_mappings u ORDER BY u.srvname, u.usename", cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string server = PostgreSqlCatalog._String(i[1])!;
			string? user = PostgreSqlCatalog._String(i[2]);
			string name = (user ?? "PUBLIC"), sqlName = ("FOR " + ((user is null) ? "PUBLIC" : PostgreSqlCatalog._Quote(user)) + " SERVER " + PostgreSqlCatalog._Quote(server));
			IReadOnlyList<string> options = PostgreSqlCatalog._Strings(i[3]);
			string definition = ("CREATE USER MAPPING " + sqlName + _Options(options) + ";\n");

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.UserMapping, PostgreSqlCatalog._Long(i[0]), null, name, sqlName, (name + " @ " + server),
											  CatalogItemFlag.NONE, m => Task.FromResult<string?>(definition),
											  [_PostgreSqlObjects._Property("server", "Server", server),
											   _PostgreSqlObjects._Property("user", "User", name),
											   _PostgreSqlObjects._Property("options", "Options", ((options.Count == 0) ? null : string.Join(", ", options)))]));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the SQL expression of the qualified name of a function, independent of the search path.</summary>
	/// <param name="column">Column with the object identifier of the function, 0 for none.</param>
	/// <returns>Returns the expression; its value is the schema and the name, quoted where needed, or NULL for 0.</returns>
	private static string _QualifiedProc(string column)
	{
		return ("(SELECT quote_ident(fn.nspname) || '.' || quote_ident(fp.proname) FROM pg_proc fp JOIN pg_namespace fn ON fn.oid = fp.pronamespace WHERE fp.oid = " +
				column + ")");
	}


	/// <summary>Gets the definition of a publication.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="oid">Object identifier.</param>
	/// <param name="quoted">Name as it is written in SQL.</param>
	/// <param name="all">Determines if the publication publishes all tables.</param>
	/// <param name="publish">Operations that are published.</param>
	/// <param name="viaRoot">Determines if changes of partitions are published as changes of their partitioned table.</param>
	/// <param name="comment">Comment, NULL for none.</param>
	/// <param name="version">Version of the server.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition: tables with column lists and row filters, and schemas (PostgreSQL 15 and later).</returns>
	private static async Task<string?> _GetPublicationDefinitionAsync(PostgreSqlCatalog catalog, long oid, string quoted, bool all, IReadOnlyList<string> publish, bool viaRoot,
																	  string? comment, int version, CancellationToken cancellationToken)
	{
		List<string> objects = [];
		if(!all)
		{
			string extra = ((version >= 150000) ? ("CASE WHEN r.prqual IS NOT NULL THEN pg_get_expr(r.prqual, r.prrelid) END, " +
												   "(SELECT string_agg(quote_ident(a.attname), ', ' ORDER BY a.attnum) FROM pg_attribute a " +
												   "WHERE a.attrelid = r.prrelid AND a.attnum = ANY(r.prattrs))")
												: "NULL::text, NULL::text");
			foreach(object?[] i in await catalog._QueryAsync("SELECT quote_ident(n.nspname) || '.' || quote_ident(c.relname), " + extra + " FROM pg_publication_rel r JOIN pg_class c ON c.oid = r.prrelid " +
															 "JOIN pg_namespace n ON n.oid = c.relnamespace WHERE r.prpubid = @o::oid ORDER BY 1",
															 cancellationToken, ("o", oid)).ConfigureAwait(false))
			{
				string table = ("TABLE " + PostgreSqlCatalog._String(i[0]));
				if(PostgreSqlCatalog._String(i[2]) is string columns) { table += " (" + columns + ")"; }
				if(PostgreSqlCatalog._String(i[1]) is string filter) { table += " WHERE (" + filter + ")"; }
				objects.Add(table);
			}
			if(version >= 150000)
			{
				foreach(object?[] i in await catalog._QueryAsync("SELECT n.nspname::text FROM pg_publication_namespace x JOIN pg_namespace n ON n.oid = x.pnnspid " +
																 "WHERE x.pnpubid = @o::oid ORDER BY 1", cancellationToken, ("o", oid)).ConfigureAwait(false))
				{
					objects.Add("TABLES IN SCHEMA " + PostgreSqlCatalog._Quote(PostgreSqlCatalog._String(i[0])!));
				}
			}
		}

		StringBuilder rval = new StringBuilder("CREATE PUBLICATION ").Append(quoted);
		if(all) { rval.Append(_INDENT).Append("FOR ALL TABLES"); }
		else if(objects.Count > 0) { rval.Append(_INDENT).Append("FOR ").Append(string.Join("," + _INDENT + "    ", objects)); }

		List<string> options = [];
		if(publish.Count < 4) { options.Add("publish = " + PostgreSqlCatalog._Literal(string.Join(", ", publish))); }
		if(viaRoot) { options.Add("publish_via_partition_root = true"); }
		if(options.Count > 0) { rval.Append(_INDENT).Append("WITH (").Append(string.Join(", ", options)).Append(')'); }

		return rval.Append(";\n").Append(_PostgreSqlObjects._Comment("PUBLICATION", quoted, comment)).ToString();
	}
}
