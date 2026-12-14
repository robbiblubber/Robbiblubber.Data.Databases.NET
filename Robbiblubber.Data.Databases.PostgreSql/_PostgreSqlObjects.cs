namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class loads the objects of a PostgreSQL schema that have no parts of their own: routines, sequences, types,
///          domains, collations, operators and text search objects.</summary>
/// <remarks><para>Each loader reads the objects of one folder with their properties; definitions are read when they are
///          requested. Objects that belong to an extension are not shown, like <c>pg_dump</c> does not write them, and neither are
///          functions that PostgreSQL creates with another object, for example the constructors of range types.</para>
///          <para>Definitions are written like <c>pg_dump</c> writes them, followed by the comment of the object.</para></remarks>
internal static class _PostgreSqlObjects
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Indentation of definitions.</summary>
	private const string _INDENT = "    ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a condition that excludes the objects that belong to an extension.</summary>
	/// <param name="catalogTable">System catalog of the objects, for example <c>pg_proc</c>.</param>
	/// <param name="alias">Alias of the system catalog in the query.</param>
	/// <returns>Returns the condition.</returns>
	internal static string _NotInExtension(string catalogTable, string alias)
	{
		return ("NOT EXISTS (SELECT 1 FROM pg_depend e WHERE e.classid = '" + catalogTable + "'::regclass AND e.objid = " + alias + ".oid AND e.deptype = 'e')");
	}


	/// <summary>Creates a PostgreSQL-specific property.</summary>
	/// <param name="key">Key; the text is looked up with <c>postgresql:property.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="value">Value.</param>
	/// <returns>Returns the property.</returns>
	internal static CatalogProperty _Property(string key, string text, object? value)
	{
		return new CatalogProperty(key, ("postgresql:property." + key).LookUp(text), value);
	}


	/// <summary>Creates a common property.</summary>
	/// <param name="key">Key; the text is looked up with <c>databases:property.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="value">Value.</param>
	/// <returns>Returns the property.</returns>
	internal static CatalogProperty _CommonProperty(string key, string text, object? value)
	{
		return new CatalogProperty(key, ("databases:property." + key).LookUp(text), value);
	}


	/// <summary>Gets a <c>COMMENT ON</c> statement.</summary>
	/// <param name="objectType">Object type, for example <c>FUNCTION</c>.</param>
	/// <param name="name">Name of the object as it is written in SQL.</param>
	/// <param name="comment">Comment, NULL for none.</param>
	/// <returns>Returns the statement with a line break, an empty string if there is no comment.</returns>
	internal static string _Comment(string objectType, string name, string? comment)
	{
		return ((comment is null) ? string.Empty : ("\nCOMMENT ON " + objectType + " " + name + " IS " + PostgreSqlCatalog._Literal(comment) + ";\n"));
	}


	/// <summary>Loads the routines of a schema.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="schemaOid">Object identifier of the schema.</param>
	/// <param name="schema">Name of the schema.</param>
	/// <param name="kind">Kind: <see cref="CatalogKind.Function"/>, <see cref="PostgreSqlKinds.TriggerFunction"/>,
	///                    <see cref="CatalogKind.Procedure"/> or <see cref="PostgreSqlKinds.Aggregate"/>.</param>
	/// <param name="flags">Flags of the items.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the routines.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadRoutinesAsync(PostgreSqlCatalog catalog, CatalogFolder folder, long schemaOid, string schema, CatalogKind kind,
																				 CatalogItemFlag flags, CancellationToken cancellationToken)
	{
		string filter;
		if(kind == CatalogKind.Procedure) { filter = "p.prokind = 'p'"; }
		else if(kind == PostgreSqlKinds.Aggregate) { filter = "p.prokind = 'a'"; }
		else if(kind == PostgreSqlKinds.TriggerFunction) { filter = "p.prokind = 'f' AND p.prorettype IN ('trigger'::regtype, 'event_trigger'::regtype)"; }
		else { filter = "p.prokind IN ('f', 'w') AND p.prorettype NOT IN ('trigger'::regtype, 'event_trigger'::regtype)"; }

		List<object?[]> rows = await catalog._QueryAsync("SELECT p.oid::bigint, p.proname::text, pg_get_function_identity_arguments(p.oid), pg_get_function_result(p.oid), " +
														 "l.lanname::text, p.provolatile::text, p.prosecdef, pg_get_userbyid(p.proowner)::text, obj_description(p.oid, 'pg_proc'), " +
														 "p.prokind::text, p.proisstrict, p.proparallel::text " +
														 "FROM pg_proc p JOIN pg_language l ON l.oid = p.prolang " +
														 "WHERE p.pronamespace = @o::oid AND " + filter + " AND " + _NotInExtension("pg_proc", "p") + " " +
														 "AND NOT EXISTS (SELECT 1 FROM pg_depend d WHERE d.classid = 'pg_proc'::regclass AND d.objid = p.oid AND d.deptype = 'i') " +
														 "ORDER BY p.proname, 3",
														 cancellationToken, ("o", schemaOid)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			long oid = PostgreSqlCatalog._Long(i[0]);
			string name = PostgreSqlCatalog._String(i[1])!, arguments = (PostgreSqlCatalog._String(i[2]) ?? string.Empty), prokind = (PostgreSqlCatalog._String(i[9]) ?? "f");
			string signature = (PostgreSqlCatalog._Qualify(schema, name) + "(" + arguments + ")");
			string? comment = PostgreSqlCatalog._String(i[8]);
			string objectType = ((prokind == "p") ? "PROCEDURE" : ((prokind == "a") ? "AGGREGATE" : "FUNCTION"));
			string commentName = ((prokind == "a") && (arguments.Length == 0)) ? (PostgreSqlCatalog._Qualify(schema, name) + "(*)") : signature;

			List<CatalogProperty> props = [_CommonProperty("type", "Type", kind.Text),
										   _Property("schema", "Schema", schema),
										   _Property("arguments", "Arguments", arguments)];
			if(prokind != "p") { props.Add(_Property("returns", "Returns", PostgreSqlCatalog._String(i[3]))); }
			if(prokind != "a")
			{
				props.Add(_Property("language", "Language", PostgreSqlCatalog._String(i[4])));
				if(prokind != "p")
				{
					props.Add(_Property("volatility", "Volatility", PostgreSqlCatalog._String(i[5]) switch { "i" => "IMMUTABLE", "s" => "STABLE", _ => "VOLATILE" }));
					props.Add(_Property("strict", "Strict", PostgreSqlCatalog._Bool(i[10])));
					props.Add(_Property("parallel", "Parallel", PostgreSqlCatalog._String(i[11]) switch { "s" => "SAFE", "r" => "RESTRICTED", _ => "UNSAFE" }));
				}
				props.Add(_Property("securitydefiner", "Security definer", PostgreSqlCatalog._Bool(i[6])));
			}
			props.Add(_Property("owner", "Owner", PostgreSqlCatalog._String(i[7])));
			props.Add(_Property("comment", "Comment", comment));

			rval.Add(new PostgreSqlObjectItem(catalog, folder, kind, oid, schema, name, signature, (name + "(" + arguments + ")"), flags,
											  async m =>
											  {
												  string? def = ((prokind == "a") ? await _GetAggregateDefinitionAsync(catalog, oid, PostgreSqlCatalog._Qualify(schema, name), m).ConfigureAwait(false)
																				  : PostgreSqlCatalog._String(await catalog._ScalarAsync("SELECT pg_get_functiondef(@o::oid)", m, ("o", oid)).ConfigureAwait(false)));
												  if(def is null) { return null; }
												  def = def.TrimEnd();
												  if(!def.EndsWith(';')) { def += ";"; }
												  return (def + "\n" + _Comment(objectType, commentName, comment));
											  }, props));
		}
		return rval;
	}


	/// <summary>Loads the sequences of a schema.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="schemaOid">Object identifier of the schema.</param>
	/// <param name="schema">Name of the schema.</param>
	/// <param name="flags">Flags of the items.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the sequences.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadSequencesAsync(PostgreSqlCatalog catalog, CatalogFolder folder, long schemaOid, string schema, CatalogItemFlag flags,
																				  CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT c.oid::bigint, c.relname::text, format_type(s.seqtypid, NULL), s.seqstart, s.seqincrement, s.seqmin, s.seqmax, " +
														 "s.seqcache, s.seqcycle, quote_ident(tn.nspname) || '.' || quote_ident(t.relname), a.attname::text, d.deptype::text, " +
														 "pg_get_userbyid(c.relowner)::text, obj_description(c.oid, 'pg_class'), " +
														 "CASE WHEN has_sequence_privilege(c.oid, 'SELECT,USAGE') THEN pg_sequence_last_value(c.oid) END " +
														 "FROM pg_sequence s JOIN pg_class c ON c.oid = s.seqrelid " +
														 "LEFT JOIN pg_depend d ON d.classid = 'pg_class'::regclass AND d.objid = c.oid AND d.refclassid = 'pg_class'::regclass " +
														 "AND d.refobjsubid > 0 AND d.deptype IN ('a', 'i') " +
														 "LEFT JOIN pg_class t ON t.oid = d.refobjid LEFT JOIN pg_namespace tn ON tn.oid = t.relnamespace " +
														 "LEFT JOIN pg_attribute a ON a.attrelid = d.refobjid AND a.attnum = d.refobjsubid " +
														 "WHERE c.relnamespace = @o::oid AND " + _NotInExtension("pg_class", "c") + " ORDER BY c.relname",
														 cancellationToken, ("o", schemaOid)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!, qualified = PostgreSqlCatalog._Qualify(schema, name);
			string? comment = PostgreSqlCatalog._String(i[13]);
			string? ownedBy = ((i[9] is null) ? null : (PostgreSqlCatalog._String(i[9]) + "." + PostgreSqlCatalog._Quote(PostgreSqlCatalog._String(i[10])!)));
			bool identity = (PostgreSqlCatalog._String(i[11]) == "i");

			StringBuilder sql = new();
			if(identity) { sql.Append("-- Identity sequence of ").Append(ownedBy).Append("; PostgreSQL creates it with the column.\n"); }
			sql.Append("CREATE SEQUENCE ").Append(qualified)
			   .Append('\n').Append(_INDENT).Append("AS ").Append(PostgreSqlCatalog._String(i[2]))
			   .Append('\n').Append(_INDENT).Append("START WITH ").Append(PostgreSqlCatalog._Long(i[3]))
			   .Append('\n').Append(_INDENT).Append("INCREMENT BY ").Append(PostgreSqlCatalog._Long(i[4]))
			   .Append('\n').Append(_INDENT).Append("MINVALUE ").Append(PostgreSqlCatalog._Long(i[5]))
			   .Append('\n').Append(_INDENT).Append("MAXVALUE ").Append(PostgreSqlCatalog._Long(i[6]))
			   .Append('\n').Append(_INDENT).Append("CACHE ").Append(PostgreSqlCatalog._Long(i[7]));
			if(PostgreSqlCatalog._Bool(i[8])) { sql.Append('\n').Append(_INDENT).Append("CYCLE"); }
			sql.Append(";\n");
			if((ownedBy is not null) && (!identity)) { sql.Append("\nALTER SEQUENCE ").Append(qualified).Append(" OWNED BY ").Append(ownedBy).Append(";\n"); }
			sql.Append(_Comment("SEQUENCE", qualified, comment));
			string definition = sql.ToString();

			rval.Add(new PostgreSqlObjectItem(catalog, folder, CatalogKind.Sequence, PostgreSqlCatalog._Long(i[0]), schema, name, qualified, null, flags,
											  m => Task.FromResult<string?>(definition),
											  [_CommonProperty("datatype", "Data type", PostgreSqlCatalog._String(i[2])),
											   _Property("start", "Start", PostgreSqlCatalog._Long(i[3])),
											   _Property("increment", "Increment", PostgreSqlCatalog._Long(i[4])),
											   _Property("minimum", "Minimum", PostgreSqlCatalog._Long(i[5])),
											   _Property("maximum", "Maximum", PostgreSqlCatalog._Long(i[6])),
											   _Property("cache", "Cache", PostgreSqlCatalog._Long(i[7])),
											   _Property("cycle", "Cycle", PostgreSqlCatalog._Bool(i[8])),
											   _Property("lastvalue", "Last value", ((i[14] is null) ? null : PostgreSqlCatalog._Long(i[14]))),
											   _Property("ownedby", "Owned by", ownedBy),
											   _Property("identity", "Identity", identity),
											   _Property("owner", "Owner", PostgreSqlCatalog._String(i[12])),
											   _Property("comment", "Comment", comment)]));
		}
		return rval;
	}


	/// <summary>Loads the types of a schema: base, composite, enumeration and range types.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="schemaOid">Object identifier of the schema.</param>
	/// <param name="schema">Name of the schema.</param>
	/// <param name="flags">Flags of the items.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the types.</returns>
	/// <remarks>Array types, multirange types and the row types of tables are not shown.</remarks>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadTypesAsync(PostgreSqlCatalog catalog, CatalogFolder folder, long schemaOid, string schema, CatalogItemFlag flags,
																			  CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT t.oid::bigint, t.typname::text, t.typtype::text, pg_get_userbyid(t.typowner)::text, obj_description(t.oid, 'pg_type'), " +
														 "(SELECT array_agg(x.enumlabel::text ORDER BY x.enumsortorder) FROM pg_enum x WHERE x.enumtypid = t.oid), " +
														 "(SELECT format_type(r.rngsubtype, NULL) FROM pg_range r WHERE r.rngtypid = t.oid) " +
														 "FROM pg_type t WHERE t.typnamespace = @o::oid AND t.typtype IN ('b', 'c', 'e', 'r') " +
														 "AND (t.typtype <> 'c' OR EXISTS (SELECT 1 FROM pg_class c WHERE c.oid = t.typrelid AND c.relkind = 'c')) " +
														 "AND NOT EXISTS (SELECT 1 FROM pg_type a WHERE a.typarray = t.oid) AND " + _NotInExtension("pg_type", "t") + " ORDER BY t.typname",
														 cancellationToken, ("o", schemaOid)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			long oid = PostgreSqlCatalog._Long(i[0]);
			string name = PostgreSqlCatalog._String(i[1])!, qualified = PostgreSqlCatalog._Qualify(schema, name), type = (PostgreSqlCatalog._String(i[2]) ?? "b");
			string? comment = PostgreSqlCatalog._String(i[4]);

			List<CatalogProperty> props = [_CommonProperty("type", "Type", type switch { "c" => "COMPOSITE", "e" => "ENUM", "r" => "RANGE", _ => "BASE" }),
										   _Property("schema", "Schema", schema)];
			if(type == "e") { props.Add(_Property("values", "Values", string.Join(", ", PostgreSqlCatalog._Strings(i[5])))); }
			if(type == "r") { props.Add(_Property("subtype", "Subtype", PostgreSqlCatalog._String(i[6]))); }
			props.Add(_Property("owner", "Owner", PostgreSqlCatalog._String(i[3])));
			props.Add(_Property("comment", "Comment", comment));

			IReadOnlyList<string> labels = PostgreSqlCatalog._Strings(i[5]);
			rval.Add(new PostgreSqlObjectItem(catalog, folder, CatalogKind.UserDefinedType, oid, schema, name, qualified, null, flags,
											  async m =>
											  {
												  string? def = type switch
												  {
													  "e" => ("CREATE TYPE " + qualified + " AS ENUM (" +
															  ((labels.Count == 0) ? string.Empty : ("\n" + _INDENT + string.Join(",\n" + _INDENT, labels.Select(PostgreSqlCatalog._Literal)) + "\n")) + ");\n"),
													  "c" => await _GetCompositeDefinitionAsync(catalog, oid, qualified, m).ConfigureAwait(false),
													  "r" => await _GetRangeDefinitionAsync(catalog, oid, qualified, m).ConfigureAwait(false),
													  _ => await _GetBaseTypeDefinitionAsync(catalog, oid, qualified, m).ConfigureAwait(false)
												  };
												  return ((def is null) ? null : (def + _Comment("TYPE", qualified, comment)));
											  }, props));
		}
		return rval;
	}


	/// <summary>Loads the domains of a schema.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="schemaOid">Object identifier of the schema.</param>
	/// <param name="schema">Name of the schema.</param>
	/// <param name="flags">Flags of the items.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the domains.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadDomainsAsync(PostgreSqlCatalog catalog, CatalogFolder folder, long schemaOid, string schema, CatalogItemFlag flags,
																				CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT t.oid::bigint, t.typname::text, format_type(t.typbasetype, t.typtypmod), t.typnotnull, t.typdefault, " +
														 "CASE WHEN t.typcollation <> 0 AND t.typcollation <> b.typcollation THEN quote_ident(cn.nspname) || '.' || quote_ident(co.collname) END, " +
														 "(SELECT array_agg('CONSTRAINT ' || quote_ident(k.conname) || ' ' || pg_get_constraintdef(k.oid, true) ORDER BY k.conname) " +
														 "FROM pg_constraint k WHERE k.contypid = t.oid AND k.contype = 'c'), " +
														 "pg_get_userbyid(t.typowner)::text, obj_description(t.oid, 'pg_type') " +
														 "FROM pg_type t JOIN pg_type b ON b.oid = t.typbasetype " +
														 "LEFT JOIN pg_collation co ON co.oid = t.typcollation LEFT JOIN pg_namespace cn ON cn.oid = co.collnamespace " +
														 "WHERE t.typnamespace = @o::oid AND t.typtype = 'd' AND " + _NotInExtension("pg_type", "t") + " ORDER BY t.typname",
														 cancellationToken, ("o", schemaOid)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!, qualified = PostgreSqlCatalog._Qualify(schema, name);
			string? def = PostgreSqlCatalog._String(i[4]), collation = PostgreSqlCatalog._String(i[5]), comment = PostgreSqlCatalog._String(i[8]);
			IReadOnlyList<string> checks = PostgreSqlCatalog._Strings(i[6]);
			bool notNull = PostgreSqlCatalog._Bool(i[3]);

			StringBuilder sql = new StringBuilder("CREATE DOMAIN ").Append(qualified).Append(" AS ").Append(PostgreSqlCatalog._String(i[2]));
			if(collation is not null) { sql.Append('\n').Append(_INDENT).Append("COLLATE ").Append(collation); }
			if(def is not null) { sql.Append('\n').Append(_INDENT).Append("DEFAULT ").Append(def); }
			if(notNull) { sql.Append('\n').Append(_INDENT).Append("NOT NULL"); }
			foreach(string k in checks) { sql.Append('\n').Append(_INDENT).Append(k); }
			sql.Append(";\n").Append(_Comment("DOMAIN", qualified, comment));
			string definition = sql.ToString();

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.Domain, PostgreSqlCatalog._Long(i[0]), schema, name, qualified, null,
											  (flags | (notNull ? CatalogItemFlag.NOT_NULL : CatalogItemFlag.NONE)), m => Task.FromResult<string?>(definition),
											  [_CommonProperty("datatype", "Data type", PostgreSqlCatalog._String(i[2])),
											   _Property("schema", "Schema", schema),
											   _CommonProperty("notnull", "Not null", notNull),
											   _CommonProperty("default", "Default", def),
											   _Property("collation", "Collation", collation),
											   _Property("checks", "Checks", ((checks.Count == 0) ? null : string.Join("\n", checks))),
											   _Property("owner", "Owner", PostgreSqlCatalog._String(i[7])),
											   _Property("comment", "Comment", comment)]));
		}
		return rval;
	}


	/// <summary>Loads the collations of a schema.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="schemaOid">Object identifier of the schema.</param>
	/// <param name="schema">Name of the schema.</param>
	/// <param name="flags">Flags of the items.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the collations.</returns>
	/// <remarks>Only collations that can be used with the encoding of the database are shown. The locale columns are read with
	///          <c>to_jsonb</c>, because their names differ between the versions of PostgreSQL.</remarks>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadCollationsAsync(PostgreSqlCatalog catalog, CatalogFolder folder, long schemaOid, string schema, CatalogItemFlag flags,
																				   CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT c.oid::bigint, c.collname::text, c.collprovider::text, c.collisdeterministic, " +
														 "to_jsonb(c) ->> 'collcollate', to_jsonb(c) ->> 'collctype', COALESCE(to_jsonb(c) ->> 'colllocale', to_jsonb(c) ->> 'colliculocale'), " +
														 "to_jsonb(c) ->> 'collicurules', pg_get_userbyid(c.collowner)::text, obj_description(c.oid, 'pg_collation') " +
														 "FROM pg_collation c WHERE c.collnamespace = @o::oid " +
														 "AND c.collencoding IN (-1, (SELECT encoding FROM pg_database WHERE datname = current_database())) " +
														 "AND " + _NotInExtension("pg_collation", "c") + " ORDER BY c.collname",
														 cancellationToken, ("o", schemaOid)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!, qualified = PostgreSqlCatalog._Qualify(schema, name), provider = (PostgreSqlCatalog._String(i[2]) ?? "c");
			string? collate = PostgreSqlCatalog._String(i[4]), ctype = PostgreSqlCatalog._String(i[5]), rules = PostgreSqlCatalog._String(i[7]), comment = PostgreSqlCatalog._String(i[9]);
			string? locale = PostgreSqlCatalog._String(i[6]);
			bool deterministic = PostgreSqlCatalog._Bool(i[3]);
			string providerName = provider switch { "i" => "icu", "b" => "builtin", "d" => "default", _ => "libc" };
			if((provider == "i") && string.IsNullOrEmpty(locale)) { locale = collate; }

			StringBuilder sql = new();
			if(provider == "d") { sql.Append("-- ").Append(qualified).Append(" uses the default collation of the database.\n"); }
			else
			{
				List<string> parts = ["PROVIDER = " + providerName];
				if((provider == "c") && (collate != ctype))
				{
					parts.Add("LC_COLLATE = " + PostgreSqlCatalog._Literal(collate ?? string.Empty));
					parts.Add("LC_CTYPE = " + PostgreSqlCatalog._Literal(ctype ?? string.Empty));
				}
				else { parts.Add("LOCALE = " + PostgreSqlCatalog._Literal(((provider == "c") ? collate : locale) ?? string.Empty)); }
				if(!deterministic) { parts.Add("DETERMINISTIC = false"); }
				if(rules is not null) { parts.Add("RULES = " + PostgreSqlCatalog._Literal(rules)); }
				sql.Append("CREATE COLLATION ").Append(qualified).Append(" (\n").Append(_INDENT).Append(string.Join(",\n" + _INDENT, parts)).Append("\n);\n");
			}
			sql.Append(_Comment("COLLATION", qualified, comment));
			string definition = sql.ToString();

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.Collation, PostgreSqlCatalog._Long(i[0]), schema, name, qualified, null, flags,
											  m => Task.FromResult<string?>(definition),
											  [_Property("provider", "Provider", providerName),
											   _Property("locale", "Locale", ((provider == "c") ? collate : locale)),
											   _Property("ctype", "Character classification", ((provider == "c") ? ctype : null)),
											   _Property("deterministic", "Deterministic", deterministic),
											   _Property("owner", "Owner", PostgreSqlCatalog._String(i[8])),
											   _Property("comment", "Comment", comment)]));
		}
		return rval;
	}


	/// <summary>Loads the operators of a schema.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="schemaOid">Object identifier of the schema.</param>
	/// <param name="schema">Name of the schema.</param>
	/// <param name="flags">Flags of the items.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the operators.</returns>
	/// <remarks>The qualified name of an operator includes its argument types, for example <c>public.===(integer, integer)</c>;
	///          a missing argument is written as <c>NONE</c>.</remarks>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadOperatorsAsync(PostgreSqlCatalog catalog, CatalogFolder folder, long schemaOid, string schema, CatalogItemFlag flags,
																				  CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT o.oid::bigint, o.oprname::text, CASE WHEN o.oprleft <> 0 THEN format_type(o.oprleft, NULL) END, " +
														 "CASE WHEN o.oprright <> 0 THEN format_type(o.oprright, NULL) END, format_type(o.oprresult, NULL), o.oprcode::regproc::text, " +
														 "(SELECT 'OPERATOR(' || quote_ident(n.nspname) || '.' || x.oprname || ')' FROM pg_operator x JOIN pg_namespace n ON n.oid = x.oprnamespace WHERE x.oid = o.oprcom), " +
														 "(SELECT 'OPERATOR(' || quote_ident(n.nspname) || '.' || x.oprname || ')' FROM pg_operator x JOIN pg_namespace n ON n.oid = x.oprnamespace WHERE x.oid = o.oprnegate), " +
														 "CASE WHEN o.oprrest <> 0 THEN o.oprrest::regproc::text END, CASE WHEN o.oprjoin <> 0 THEN o.oprjoin::regproc::text END, " +
														 "o.oprcanhash, o.oprcanmerge, pg_get_userbyid(o.oprowner)::text, obj_description(o.oid, 'pg_operator') " +
														 "FROM pg_operator o WHERE o.oprnamespace = @o::oid AND " + _NotInExtension("pg_operator", "o") + " ORDER BY o.oprname, 3, 4",
														 cancellationToken, ("o", schemaOid)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!;
			string? left = PostgreSqlCatalog._String(i[2]), right = PostgreSqlCatalog._String(i[3]), comment = PostgreSqlCatalog._String(i[13]);
			string arguments = ("(" + (left ?? "NONE") + ", " + (right ?? "NONE") + ")");
			string qualified = (PostgreSqlCatalog._Quote(schema) + "." + name + arguments);

			List<string> parts = ["FUNCTION = " + PostgreSqlCatalog._String(i[5])];
			if(left is not null) { parts.Add("LEFTARG = " + left); }
			if(right is not null) { parts.Add("RIGHTARG = " + right); }
			if(PostgreSqlCatalog._String(i[6]) is string commutator) { parts.Add("COMMUTATOR = " + commutator); }
			if(PostgreSqlCatalog._String(i[7]) is string negator) { parts.Add("NEGATOR = " + negator); }
			if(PostgreSqlCatalog._String(i[8]) is string restrict) { parts.Add("RESTRICT = " + restrict); }
			if(PostgreSqlCatalog._String(i[9]) is string join) { parts.Add("JOIN = " + join); }
			if(PostgreSqlCatalog._Bool(i[10])) { parts.Add("HASHES"); }
			if(PostgreSqlCatalog._Bool(i[11])) { parts.Add("MERGES"); }
			string definition = ("CREATE OPERATOR " + PostgreSqlCatalog._Quote(schema) + "." + name + " (\n" + _INDENT + string.Join(",\n" + _INDENT, parts) + "\n);\n" +
								 _Comment("OPERATOR", (PostgreSqlCatalog._Quote(schema) + "." + name + " " + arguments), comment));

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.Operator, PostgreSqlCatalog._Long(i[0]), schema, name, qualified, (name + " " + arguments), flags,
											  m => Task.FromResult<string?>(definition),
											  [_Property("schema", "Schema", schema),
											   _Property("leftargument", "Left argument", left),
											   _Property("rightargument", "Right argument", right),
											   _Property("returns", "Returns", PostgreSqlCatalog._String(i[4])),
											   _Property("function", "Function", PostgreSqlCatalog._String(i[5])),
											   _Property("owner", "Owner", PostgreSqlCatalog._String(i[12])),
											   _Property("comment", "Comment", comment)]));
		}
		return rval;
	}


	/// <summary>Loads text search objects of a schema.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="schemaOid">Object identifier of the schema.</param>
	/// <param name="schema">Name of the schema.</param>
	/// <param name="kind">Kind: <see cref="PostgreSqlKinds.TextSearchConfiguration"/>, <see cref="PostgreSqlKinds.TextSearchDictionary"/>,
	///                    <see cref="PostgreSqlKinds.TextSearchParser"/> or <see cref="PostgreSqlKinds.TextSearchTemplate"/>.</param>
	/// <param name="flags">Flags of the items.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadTextSearchAsync(PostgreSqlCatalog catalog, CatalogFolder folder, long schemaOid, string schema, CatalogKind kind,
																				   CatalogItemFlag flags, CancellationToken cancellationToken)
	{
		string sql, table, objectType;
		if(kind == PostgreSqlKinds.TextSearchConfiguration)
		{
			table = "pg_ts_config";
			objectType = "TEXT SEARCH CONFIGURATION";
			sql = "SELECT x.oid::bigint, x.cfgname::text, quote_ident(pn.nspname) || '.' || quote_ident(p.prsname), NULL, NULL, NULL, NULL, " +
				  "pg_get_userbyid(x.cfgowner)::text, obj_description(x.oid, 'pg_ts_config') " +
				  "FROM pg_ts_config x JOIN pg_ts_parser p ON p.oid = x.cfgparser JOIN pg_namespace pn ON pn.oid = p.prsnamespace WHERE x.cfgnamespace = @o::oid";
		}
		else if(kind == PostgreSqlKinds.TextSearchDictionary)
		{
			table = "pg_ts_dict";
			objectType = "TEXT SEARCH DICTIONARY";
			sql = "SELECT x.oid::bigint, x.dictname::text, quote_ident(tn.nspname) || '.' || quote_ident(t.tmplname), x.dictinitoption, NULL, NULL, NULL, " +
				  "pg_get_userbyid(x.dictowner)::text, obj_description(x.oid, 'pg_ts_dict') " +
				  "FROM pg_ts_dict x JOIN pg_ts_template t ON t.oid = x.dicttemplate JOIN pg_namespace tn ON tn.oid = t.tmplnamespace WHERE x.dictnamespace = @o::oid";
		}
		else if(kind == PostgreSqlKinds.TextSearchParser)
		{
			table = "pg_ts_parser";
			objectType = "TEXT SEARCH PARSER";
			sql = "SELECT x.oid::bigint, x.prsname::text, x.prsstart::regproc::text, x.prstoken::regproc::text, x.prsend::regproc::text, x.prslextype::regproc::text, " +
				  "CASE WHEN x.prsheadline <> 0 THEN x.prsheadline::regproc::text END, NULL, obj_description(x.oid, 'pg_ts_parser') " +
				  "FROM pg_ts_parser x WHERE x.prsnamespace = @o::oid";
		}
		else
		{
			table = "pg_ts_template";
			objectType = "TEXT SEARCH TEMPLATE";
			sql = "SELECT x.oid::bigint, x.tmplname::text, CASE WHEN x.tmplinit <> 0 THEN x.tmplinit::regproc::text END, x.tmpllexize::regproc::text, NULL, NULL, NULL, NULL, " +
				  "obj_description(x.oid, 'pg_ts_template') FROM pg_ts_template x WHERE x.tmplnamespace = @o::oid";
		}

		List<object?[]> rows = await catalog._QueryAsync(sql + " AND " + _NotInExtension(table, "x") + " ORDER BY 2", cancellationToken, ("o", schemaOid)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			long oid = PostgreSqlCatalog._Long(i[0]);
			string name = PostgreSqlCatalog._String(i[1])!, qualified = PostgreSqlCatalog._Qualify(schema, name);
			string? comment = PostgreSqlCatalog._String(i[8]);
			List<CatalogProperty> props = [_Property("schema", "Schema", schema)];
			List<string> parts = new();

			if(kind == PostgreSqlKinds.TextSearchConfiguration)
			{
				parts.Add("PARSER = " + PostgreSqlCatalog._String(i[2]));
				props.Add(_Property("parser", "Parser", PostgreSqlCatalog._String(i[2])));
			}
			else if(kind == PostgreSqlKinds.TextSearchDictionary)
			{
				parts.Add("TEMPLATE = " + PostgreSqlCatalog._String(i[2]));
				if(PostgreSqlCatalog._String(i[3]) is string options) { parts.Add(options); }
				props.Add(_Property("template", "Template", PostgreSqlCatalog._String(i[2])));
				props.Add(_Property("options", "Options", PostgreSqlCatalog._String(i[3])));
			}
			else if(kind == PostgreSqlKinds.TextSearchParser)
			{
				parts.Add("START = " + PostgreSqlCatalog._String(i[2]));
				parts.Add("GETTOKEN = " + PostgreSqlCatalog._String(i[3]));
				parts.Add("END = " + PostgreSqlCatalog._String(i[4]));
				parts.Add("LEXTYPES = " + PostgreSqlCatalog._String(i[5]));
				if(PostgreSqlCatalog._String(i[6]) is string headline) { parts.Add("HEADLINE = " + headline); }
			}
			else
			{
				if(PostgreSqlCatalog._String(i[2]) is string init) { parts.Add("INIT = " + init); }
				parts.Add("LEXIZE = " + PostgreSqlCatalog._String(i[3]));
			}
			if(i[7] is not null) { props.Add(_Property("owner", "Owner", PostgreSqlCatalog._String(i[7]))); }
			props.Add(_Property("comment", "Comment", comment));

			string head = ("CREATE " + objectType + " " + qualified + " (\n" + _INDENT + string.Join(",\n" + _INDENT, parts) + "\n);\n");
			bool configuration = (kind == PostgreSqlKinds.TextSearchConfiguration);
			rval.Add(new PostgreSqlObjectItem(catalog, folder, kind, oid, schema, name, qualified, null, flags,
											  async m =>
											  {
												  StringBuilder def = new(head);
												  if(configuration)
												  {
													  List<object?[]> maps = await catalog._QueryAsync("SELECT t.alias, string_agg(m.mapdict::regdictionary::text, ', ' ORDER BY m.mapseqno) " +
																									   "FROM pg_ts_config c CROSS JOIN LATERAL ts_token_type(c.cfgparser) t " +
																									   "JOIN pg_ts_config_map m ON m.mapcfg = c.oid AND m.maptokentype = t.tokid " +
																									   "WHERE c.oid = @o::oid GROUP BY t.alias, m.maptokentype ORDER BY m.maptokentype",
																									   m, ("o", oid)).ConfigureAwait(false);
													  foreach(object?[] k in maps)
													  {
														  def.Append("\nALTER TEXT SEARCH CONFIGURATION ").Append(qualified).Append('\n').Append(_INDENT)
															 .Append("ADD MAPPING FOR ").Append(PostgreSqlCatalog._String(k[0])).Append(" WITH ").Append(PostgreSqlCatalog._String(k[1])).Append(';');
													  }
													  if(maps.Count > 0) { def.Append('\n'); }
												  }
												  return def.Append(_Comment(objectType, qualified, comment)).ToString();
											  }, props));
		}
		return rval;
	}


	/// <summary>Loads the extensions of the database.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the extensions.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadExtensionsAsync(PostgreSqlCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT e.oid::bigint, e.extname::text, n.nspname::text, e.extversion, e.extrelocatable, pg_get_userbyid(e.extowner)::text, " +
														 "obj_description(e.oid, 'pg_extension'), x.default_version " +
														 "FROM pg_extension e JOIN pg_namespace n ON n.oid = e.extnamespace " +
														 "LEFT JOIN pg_available_extensions x ON x.name = e.extname ORDER BY e.extname", cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!, schema = PostgreSqlCatalog._String(i[2])!, version = (PostgreSqlCatalog._String(i[3]) ?? string.Empty);
			string? comment = PostgreSqlCatalog._String(i[6]);
			string definition = ("CREATE EXTENSION IF NOT EXISTS " + PostgreSqlCatalog._Quote(name) + " WITH SCHEMA " + PostgreSqlCatalog._Quote(schema) +
								 " VERSION " + PostgreSqlCatalog._Literal(version) + ";\n" + _Comment("EXTENSION", PostgreSqlCatalog._Quote(name), comment));

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.Extension, PostgreSqlCatalog._Long(i[0]), null, name, PostgreSqlCatalog._Quote(name), null,
											  CatalogItemFlag.NONE, m => Task.FromResult<string?>(definition),
											  [_Property("schema", "Schema", schema),
											   _Property("version", "Version", version),
											   _Property("defaultversion", "Available version", PostgreSqlCatalog._String(i[7])),
											   _Property("relocatable", "Relocatable", PostgreSqlCatalog._Bool(i[4])),
											   _Property("owner", "Owner", PostgreSqlCatalog._String(i[5])),
											   _Property("comment", "Comment", comment)]));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the definition of an aggregate.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="oid">Object identifier of the aggregate.</param>
	/// <param name="qualified">Qualified name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the aggregate does not exist anymore.</returns>
	private static async Task<string?> _GetAggregateDefinitionAsync(PostgreSqlCatalog catalog, long oid, string qualified, CancellationToken cancellationToken)
	{
		object?[]? row = (await catalog._QueryAsync("SELECT a.aggtransfn::regproc::text, format_type(a.aggtranstype, NULL), " +
													"CASE WHEN a.aggfinalfn <> 0 THEN a.aggfinalfn::regproc::text END, " +
													"CASE WHEN a.aggcombinefn <> 0 THEN a.aggcombinefn::regproc::text END, a.agginitval, " +
													"(SELECT x.oprname::text FROM pg_operator x WHERE x.oid = a.aggsortop), a.aggkind::text, a.aggfinalextra, " +
													"pg_get_function_arguments(a.aggfnoid) " +
													"FROM pg_aggregate a WHERE a.aggfnoid = @o::oid", cancellationToken, ("o", oid)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		List<string> parts = ["SFUNC = " + PostgreSqlCatalog._String(row[0]), "STYPE = " + PostgreSqlCatalog._String(row[1])];
		if(PostgreSqlCatalog._String(row[2]) is string final)
		{
			parts.Add("FINALFUNC = " + final);
			if(PostgreSqlCatalog._Bool(row[7])) { parts.Add("FINALFUNC_EXTRA"); }
		}
		if(PostgreSqlCatalog._String(row[3]) is string combine) { parts.Add("COMBINEFUNC = " + combine); }
		if(PostgreSqlCatalog._String(row[4]) is string init) { parts.Add("INITCOND = " + PostgreSqlCatalog._Literal(init)); }
		if(PostgreSqlCatalog._String(row[5]) is string sort) { parts.Add("SORTOP = " + sort); }
		if(PostgreSqlCatalog._String(row[6]) == "h") { parts.Add("HYPOTHETICAL"); }

		string arguments = (PostgreSqlCatalog._String(row[8]) ?? string.Empty);
		return ("CREATE AGGREGATE " + qualified + "(" + ((arguments.Length == 0) ? "*" : arguments) + ") (\n" + _INDENT + string.Join(",\n" + _INDENT, parts) + "\n);");
	}


	/// <summary>Gets the definition of a composite type.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="oid">Object identifier of the type.</param>
	/// <param name="qualified">Qualified name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition.</returns>
	private static async Task<string?> _GetCompositeDefinitionAsync(PostgreSqlCatalog catalog, long oid, string qualified, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT a.attname::text, format_type(a.atttypid, a.atttypmod), " +
														 "CASE WHEN a.attcollation <> 0 AND a.attcollation <> t.typcollation THEN quote_ident(cn.nspname) || '.' || quote_ident(co.collname) END " +
														 "FROM pg_type x JOIN pg_attribute a ON a.attrelid = x.typrelid JOIN pg_type t ON t.oid = a.atttypid " +
														 "LEFT JOIN pg_collation co ON co.oid = a.attcollation LEFT JOIN pg_namespace cn ON cn.oid = co.collnamespace " +
														 "WHERE x.oid = @o::oid AND a.attnum > 0 AND NOT a.attisdropped ORDER BY a.attnum", cancellationToken, ("o", oid)).ConfigureAwait(false);
		IEnumerable<string> lines = rows.Select(m => (PostgreSqlCatalog._Quote(PostgreSqlCatalog._String(m[0])!) + " " + PostgreSqlCatalog._String(m[1]) +
													  ((m[2] is null) ? string.Empty : (" COLLATE " + PostgreSqlCatalog._String(m[2])))));
		return ("CREATE TYPE " + qualified + " AS (" + ((rows.Count == 0) ? string.Empty : ("\n" + _INDENT + string.Join(",\n" + _INDENT, lines) + "\n")) + ");\n");
	}


	/// <summary>Gets the definition of a range type.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="oid">Object identifier of the type.</param>
	/// <param name="qualified">Qualified name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the type does not exist anymore.</returns>
	private static async Task<string?> _GetRangeDefinitionAsync(PostgreSqlCatalog catalog, long oid, string qualified, CancellationToken cancellationToken)
	{
		object?[]? row = (await catalog._QueryAsync("SELECT format_type(r.rngsubtype, NULL), " +
													"(SELECT quote_ident(n.nspname) || '.' || quote_ident(o.opcname) FROM pg_opclass o JOIN pg_namespace n ON n.oid = o.opcnamespace " +
													"WHERE o.oid = r.rngsubopc AND NOT o.opcdefault), " +
													"CASE WHEN r.rngcollation <> 0 AND r.rngcollation <> s.typcollation THEN " +
													"(SELECT quote_ident(n.nspname) || '.' || quote_ident(c.collname) FROM pg_collation c JOIN pg_namespace n ON n.oid = c.collnamespace WHERE c.oid = r.rngcollation) END, " +
													"CASE WHEN r.rngcanonical <> 0 THEN r.rngcanonical::regproc::text END, CASE WHEN r.rngsubdiff <> 0 THEN r.rngsubdiff::regproc::text END, " +
													"(SELECT quote_ident(n.nspname) || '.' || quote_ident(m.typname) FROM pg_type m JOIN pg_namespace n ON n.oid = m.typnamespace " +
													"WHERE m.oid = (to_jsonb(r) ->> 'rngmultitypid')::oid) " +
													"FROM pg_range r JOIN pg_type s ON s.oid = r.rngsubtype WHERE r.rngtypid = @o::oid", cancellationToken, ("o", oid)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		List<string> parts = ["SUBTYPE = " + PostgreSqlCatalog._String(row[0])];
		if(PostgreSqlCatalog._String(row[1]) is string opclass) { parts.Add("SUBTYPE_OPCLASS = " + opclass); }
		if(PostgreSqlCatalog._String(row[2]) is string collation) { parts.Add("COLLATION = " + collation); }
		if(PostgreSqlCatalog._String(row[3]) is string canonical) { parts.Add("CANONICAL = " + canonical); }
		if(PostgreSqlCatalog._String(row[4]) is string diff) { parts.Add("SUBTYPE_DIFF = " + diff); }
		if(PostgreSqlCatalog._String(row[5]) is string multirange) { parts.Add("MULTIRANGE_TYPE_NAME = " + multirange); }
		return ("CREATE TYPE " + qualified + " AS RANGE (\n" + _INDENT + string.Join(",\n" + _INDENT, parts) + "\n);\n");
	}


	/// <summary>Gets the definition of a base type.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="oid">Object identifier of the type.</param>
	/// <param name="qualified">Qualified name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the type does not exist anymore.</returns>
	private static async Task<string?> _GetBaseTypeDefinitionAsync(PostgreSqlCatalog catalog, long oid, string qualified, CancellationToken cancellationToken)
	{
		object?[]? row = (await catalog._QueryAsync("SELECT t.typinput::regproc::text, t.typoutput::regproc::text, " +
													"CASE WHEN t.typreceive <> 0 THEN t.typreceive::regproc::text END, CASE WHEN t.typsend <> 0 THEN t.typsend::regproc::text END, " +
													"CASE WHEN t.typmodin <> 0 THEN t.typmodin::regproc::text END, CASE WHEN t.typmodout <> 0 THEN t.typmodout::regproc::text END, " +
													"CASE WHEN t.typanalyze <> 0 THEN t.typanalyze::regproc::text END, t.typlen::int, t.typbyval, t.typalign::text, t.typstorage::text, " +
													"t.typcategory::text, t.typispreferred, t.typdefault, CASE WHEN t.typelem <> 0 THEN format_type(t.typelem, NULL) END, t.typdelim::text, " +
													"t.typcollation <> 0 FROM pg_type t WHERE t.oid = @o::oid", cancellationToken, ("o", oid)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		List<string> parts = ["INPUT = " + PostgreSqlCatalog._String(row[0]), "OUTPUT = " + PostgreSqlCatalog._String(row[1])];
		if(PostgreSqlCatalog._String(row[2]) is string receive) { parts.Add("RECEIVE = " + receive); }
		if(PostgreSqlCatalog._String(row[3]) is string send) { parts.Add("SEND = " + send); }
		if(PostgreSqlCatalog._String(row[4]) is string modIn) { parts.Add("TYPMOD_IN = " + modIn); }
		if(PostgreSqlCatalog._String(row[5]) is string modOut) { parts.Add("TYPMOD_OUT = " + modOut); }
		if(PostgreSqlCatalog._String(row[6]) is string analyze) { parts.Add("ANALYZE = " + analyze); }

		long length = PostgreSqlCatalog._Long(row[7]);
		parts.Add("INTERNALLENGTH = " + ((length < 0) ? "VARIABLE" : length.ToString(System.Globalization.CultureInfo.InvariantCulture)));
		if(PostgreSqlCatalog._Bool(row[8])) { parts.Add("PASSEDBYVALUE"); }
		parts.Add("ALIGNMENT = " + PostgreSqlCatalog._String(row[9]) switch { "c" => "char", "s" => "int2", "d" => "double", _ => "int4" });
		parts.Add("STORAGE = " + PostgreSqlCatalog._String(row[10]) switch { "e" => "external", "x" => "extended", "m" => "main", _ => "plain" });
		parts.Add("CATEGORY = " + PostgreSqlCatalog._Literal(PostgreSqlCatalog._String(row[11]) ?? "U"));
		if(PostgreSqlCatalog._Bool(row[12])) { parts.Add("PREFERRED = true"); }
		if(PostgreSqlCatalog._String(row[13]) is string def) { parts.Add("DEFAULT = " + PostgreSqlCatalog._Literal(def)); }
		if(PostgreSqlCatalog._String(row[14]) is string element) { parts.Add("ELEMENT = " + element); }
		if((PostgreSqlCatalog._String(row[15]) ?? ",") != ",") { parts.Add("DELIMITER = " + PostgreSqlCatalog._Literal(PostgreSqlCatalog._String(row[15])!)); }
		if(PostgreSqlCatalog._Bool(row[16])) { parts.Add("COLLATABLE = true"); }
		return ("CREATE TYPE " + qualified + " (\n" + _INDENT + string.Join(",\n" + _INDENT, parts) + "\n);\n");
	}
}
