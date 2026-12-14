namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Data.Common;
using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class represents a relation with columns in a PostgreSQL catalog: a table, partitioned table, view, materialized
///          view or foreign table.</summary>
/// <remarks><para>Tables have folders for columns, constraints, indexes, triggers and the tables and views that refer to them;
///          partitioned tables also for their partitions, views and materialized views for the relations they use; tables and views
///          also for their rules. Partitions are
///          shown in the folder of their partitioned table, not in the tables of the schema.</para>
///          <para>The definition is put together like <c>pg_dump</c> does: <c>CREATE TABLE</c> with columns, primary key, UNIQUE,
///          CHECK and exclusion constraints, then the foreign keys, indexes, triggers and comments.</para></remarks>
public sealed class PostgreSqlTableItem: CatalogItemBase, ITableItem, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Indentation of definitions.</summary>
	private const string _INDENT = "    ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folder of the columns.</summary>
	private readonly CatalogFolder _Columns;

	/// <summary>Folder of the constraints, NULL for relations without constraints.</summary>
	private readonly CatalogFolder? _Constraints;

	/// <summary>Folder of the indexes, NULL for relations without indexes.</summary>
	private readonly CatalogFolder? _Indexes;

	/// <summary>Folder of the triggers, NULL for relations without triggers.</summary>
	private readonly CatalogFolder? _Triggers;

	/// <summary>Folder of the rules, NULL for relations without rules.</summary>
	private readonly CatalogFolder? _Rules;

	/// <summary>Folder of the row level security policies, NULL for relations that are not tables.</summary>
	private readonly CatalogFolder? _Policies;

	/// <summary>Folder of the partitions, NULL for relations that are not partitioned.</summary>
	private readonly CatalogFolder? _Partitions;

	/// <summary>Folder of the used relations, NULL for relations that are not views.</summary>
	private readonly CatalogFolder? _Uses;

	/// <summary>Folder of the relations that refer to this relation.</summary>
	private readonly CatalogFolder _ReferencedBy;

	/// <summary>Determines if the table has foreign keys.</summary>
	private readonly bool _ForeignKeys;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="oid">Object identifier.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="relationKind">Relation kind of <c>pg_class</c>: <c>r</c>, <c>p</c>, <c>v</c>, <c>m</c> or <c>f</c>.</param>
	/// <param name="foreignKeys">Determines if the table has foreign keys.</param>
	/// <param name="flags">Flags.</param>
	internal PostgreSqlTableItem(PostgreSqlCatalog catalog, ICatalogItem parent, long oid, string schema, string name, string relationKind, bool foreignKeys,
								 CatalogItemFlag flags): base(catalog, parent, name, _GetKind(relationKind), true, flags)
	{
		Oid = oid;
		Schema = schema;
		RelationKind = relationKind;
		_ForeignKeys = foreignKeys;

		bool table = (relationKind is "r" or "p");
		_Columns = new(catalog, this, "databases:folder.columns", "Columns", _LoadColumnsAsync, contentKind: CatalogKind.Column);
		if(table || (relationKind == "f"))
		{
			_Constraints = new(catalog, this, "databases:folder.constraints", "Constraints", _LoadConstraintsAsync, contentKind: CatalogKind.Constraint);
		}
		if(table || (relationKind == "m"))
		{
			_Indexes = new(catalog, this, "databases:folder.indexes", "Indexes", _LoadIndexesAsync, contentKind: CatalogKind.Index);
		}
		if(relationKind is "r" or "p" or "v" or "f")
		{
			_Triggers = new(catalog, this, "databases:folder.triggers", "Triggers", _LoadTriggersAsync, contentKind: CatalogKind.Trigger);
		}
		if(relationKind is "r" or "p" or "v")
		{
			_Rules = new(catalog, this, "postgresql:folder.rules", "Rules", _LoadRulesAsync, contentKind: PostgreSqlKinds.Rule);
		}
		if(table)
		{
			_Policies = new(catalog, this, "postgresql:folder.policies", "Policies", _LoadPoliciesAsync, contentKind: PostgreSqlKinds.Policy);
		}
		if(relationKind == "p")
		{
			_Partitions = new(catalog, this, "postgresql:folder.partitions", "Partitions", _LoadPartitionsAsync, contentKind: CatalogKind.Table);
		}
		if(relationKind is "v" or "m")
		{
			_Uses = new(catalog, this, "databases:folder.uses", "Uses", _LoadUsesAsync, contentKind: CatalogKind.Reference);
		}
		_ReferencedBy = new(catalog, this, "databases:folder.referencedby", "Referenced by", _LoadReferencedByAsync, contentKind: CatalogKind.Reference);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of a relation.</summary>
	/// <param name="relationKind">Relation kind of <c>pg_class</c>.</param>
	/// <returns>Returns the kind.</returns>
	internal static CatalogKind _GetKind(string relationKind)
	{
		return relationKind switch
		{
			"v" => CatalogKind.View,
			"m" => CatalogKind.MaterializedView,
			"f" => PostgreSqlKinds.ForeignTable,
			_ => CatalogKind.Table
		};
	}


	/// <summary>Gets the SQL keyword of a relation kind, for example <c>MATERIALIZED VIEW</c>.</summary>
	/// <param name="relationKind">Relation kind of <c>pg_class</c>.</param>
	/// <returns>Returns the keyword.</returns>
	internal static string _GetKeyword(string relationKind)
	{
		return relationKind switch
		{
			"v" => "VIEW",
			"m" => "MATERIALIZED VIEW",
			"f" => "FOREIGN TABLE",
			_ => "TABLE"
		};
	}


	/// <summary>Gets the text of a referential action.</summary>
	/// <param name="code">Code of <c>pg_constraint</c>.</param>
	/// <returns>Returns the text.</returns>
	internal static string _GetAction(string? code)
	{
		return code switch
		{
			"r" => "RESTRICT",
			"c" => "CASCADE",
			"n" => "SET NULL",
			"d" => "SET DEFAULT",
			_ => "NO ACTION"
		};
	}


	/// <summary>Formats options of the form <c>name=value</c> as SQL options.</summary>
	/// <param name="options">Options.</param>
	/// <param name="quote">Determines if values are written as string literals (foreign data wrappers), otherwise they are
	///                     written as they are (storage parameters).</param>
	/// <returns>Returns the options separated by commas.</returns>
	internal static string _FormatOptions(IReadOnlyList<string> options, bool quote)
	{
		return string.Join(", ", options.Select(m =>
		{
			int n = m.IndexOf('=');
			if(n < 0) { return m; }
			return (quote ? (PostgreSqlCatalog._Quote(m[..n]) + " " + PostgreSqlCatalog._Literal(m[(n + 1)..])) : m);
		}));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the columns.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns.</returns>
	private Task<IReadOnlyList<ICatalogItem>> _LoadColumnsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) Catalog;

		return Catalog.UseConnectionAsync<IReadOnlyList<ICatalogItem>>(async (m, n) =>
		{
			List<object?[]> cols = await PostgreSqlCatalog._ReadAsync(m, "SELECT a.attname::text, format_type(a.atttypid, a.atttypmod), a.attnotnull, pg_get_expr(d.adbin, d.adrelid), " +
																		 "a.attidentity::text, a.attgenerated::text, " +
																		 "CASE WHEN a.attcollation <> 0 AND a.attcollation <> t.typcollation THEN quote_ident(cn.nspname) || '.' || quote_ident(co.collname) END, " +
																		 "col_description(a.attrelid, a.attnum), a.attnum::int " +
																		 "FROM pg_attribute a JOIN pg_type t ON t.oid = a.atttypid " +
																		 "LEFT JOIN pg_attrdef d ON d.adrelid = a.attrelid AND d.adnum = a.attnum " +
																		 "LEFT JOIN pg_collation co ON co.oid = a.attcollation LEFT JOIN pg_namespace cn ON cn.oid = co.collnamespace " +
																		 "WHERE a.attrelid = @o::oid AND a.attnum > 0 AND NOT a.attisdropped ORDER BY a.attnum", n, ("o", Oid)).ConfigureAwait(false);
			List<object?[]> keys = await PostgreSqlCatalog._ReadAsync(m, "SELECT k.contype::text, k.conkey::int[], quote_ident(fn.nspname) || '.' || quote_ident(fc.relname), " +
																		 "(SELECT array_agg(a.attname::text ORDER BY x.n) FROM unnest(k.confkey) WITH ORDINALITY x(a, n) " +
																		 "JOIN pg_attribute a ON a.attrelid = k.confrelid AND a.attnum = x.a) " +
																		 "FROM pg_constraint k LEFT JOIN pg_class fc ON fc.oid = k.confrelid LEFT JOIN pg_namespace fn ON fn.oid = fc.relnamespace " +
																		 "WHERE k.conrelid = @o::oid AND k.contype IN ('p', 'u', 'f') " +
																		 "UNION ALL SELECT 'i', ARRAY[x.indkey[0]::int], NULL, NULL FROM pg_index x " +
																		 "WHERE x.indrelid = @o::oid AND x.indisunique AND x.indnkeyatts = 1 AND x.indpred IS NULL AND x.indexprs IS NULL",
																	  n, ("o", Oid)).ConfigureAwait(false);

			List<ICatalogItem> rval = new();
			foreach(object?[] i in cols)
			{
				int number = (int) PostgreSqlCatalog._Long(i[8]);
				CatalogItemFlag flags = CatalogItemFlag.NONE;
				string? refTable = null, refColumn = null;

				foreach(object?[] k in keys)
				{
					int[] key = PostgreSqlCatalog._Strings(k[1]).Select(m => int.Parse(m, CultureInfo.InvariantCulture)).ToArray();
					int pos = Array.IndexOf(key, number);
					if(pos < 0) { continue; }

					switch(PostgreSqlCatalog._String(k[0]))
					{
						case "p": flags |= CatalogItemFlag.PRIMARY_KEY; break;
						case "u": case "i": if(key.Length == 1) { flags |= CatalogItemFlag.UNIQUE; } break;
						case "f":
							flags |= CatalogItemFlag.FOREIGN_KEY;
							if(refTable is null)
							{
								IReadOnlyList<string> refs = PostgreSqlCatalog._Strings(k[3]);
								refTable = PostgreSqlCatalog._String(k[2]);
								refColumn = ((pos < refs.Count) ? refs[pos] : null);
							}
							break;
					}
				}
				if(PostgreSqlCatalog._Bool(i[2])) { flags |= CatalogItemFlag.NOT_NULL; }

				string identity = (PostgreSqlCatalog._String(i[4]) ?? string.Empty), generated = (PostgreSqlCatalog._String(i[5]) ?? string.Empty);
				if((identity.Length > 0) || (generated.Length > 0)) { flags |= CatalogItemFlag.GENERATED; }

				rval.Add(new PostgreSqlColumnItem(catalog, folder, this, PostgreSqlCatalog._String(i[0])!, rval.Count + 1, (PostgreSqlCatalog._String(i[1]) ?? string.Empty),
												  PostgreSqlCatalog._String(i[3]), flags, identity, generated, PostgreSqlCatalog._String(i[6]), PostgreSqlCatalog._String(i[7]),
												  refTable, refColumn));
			}
			return rval;
		}, cancellationToken);
	}


	/// <summary>Loads the constraints.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the constraints.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadConstraintsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) Catalog;
		List<object?[]> rows = await catalog._QueryAsync("SELECT k.conname::text, k.contype::text, pg_get_constraintdef(k.oid, true), " +
														 "(SELECT array_agg(a.attname::text ORDER BY x.n) FROM unnest(k.conkey) WITH ORDINALITY x(a, n) " +
														 "JOIN pg_attribute a ON a.attrelid = k.conrelid AND a.attnum = x.a), " +
														 "quote_ident(fn.nspname) || '.' || quote_ident(fc.relname), " +
														 "(SELECT array_agg(a.attname::text ORDER BY x.n) FROM unnest(k.confkey) WITH ORDINALITY x(a, n) " +
														 "JOIN pg_attribute a ON a.attrelid = k.confrelid AND a.attnum = x.a), " +
														 "pg_get_expr(k.conbin, k.conrelid, true), k.condeferrable, k.condeferred, k.convalidated, k.confupdtype::text, " +
														 "k.confdeltype::text, k.confmatchtype::text, k.conislocal, obj_description(k.oid, 'pg_constraint') " +
														 "FROM pg_constraint k LEFT JOIN pg_class fc ON fc.oid = k.confrelid LEFT JOIN pg_namespace fn ON fn.oid = fc.relnamespace " +
														 "WHERE k.conrelid = @o::oid AND k.contype IN ('p', 'u', 'f', 'c') " +
														 "ORDER BY CASE k.contype WHEN 'p' THEN 0 WHEN 'u' THEN 1 WHEN 'f' THEN 2 ELSE 3 END, k.conname",
														 cancellationToken, ("o", Oid)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			CatalogConstraintType type = PostgreSqlCatalog._String(i[1]) switch
			{
				"p" => CatalogConstraintType.PRIMARY_KEY,
				"f" => CatalogConstraintType.FOREIGN_KEY,
				"u" => CatalogConstraintType.UNIQUE,
				_ => CatalogConstraintType.CHECK
			};

			List<CatalogProperty> props = [new CatalogProperty("deferrable", "postgresql:property.deferrable".LookUp("Deferrable"), PostgreSqlCatalog._Bool(i[7])),
										   new CatalogProperty("deferred", "postgresql:property.deferred".LookUp("Initially deferred"), PostgreSqlCatalog._Bool(i[8])),
										   new CatalogProperty("validated", "postgresql:property.validated".LookUp("Validated"), PostgreSqlCatalog._Bool(i[9]))];
			if(type == CatalogConstraintType.FOREIGN_KEY)
			{
				props.Add(new CatalogProperty("onupdate", "postgresql:property.onupdate".LookUp("On update"), _GetAction(PostgreSqlCatalog._String(i[10]))));
				props.Add(new CatalogProperty("ondelete", "postgresql:property.ondelete".LookUp("On delete"), _GetAction(PostgreSqlCatalog._String(i[11]))));
				props.Add(new CatalogProperty("match", "postgresql:property.match".LookUp("Match"),
											  PostgreSqlCatalog._String(i[12]) switch { "f" => "FULL", "p" => "PARTIAL", _ => "SIMPLE" }));
			}
			props.Add(new CatalogProperty("inherited", "postgresql:property.inherited".LookUp("Inherited"), (!PostgreSqlCatalog._Bool(i[13]))));
			props.Add(new CatalogProperty("comment", "postgresql:property.comment".LookUp("Comment"), PostgreSqlCatalog._String(i[14])));

			rval.Add(new PostgreSqlConstraintItem(catalog, folder, this, PostgreSqlCatalog._String(i[0])!, type, (PostgreSqlCatalog._String(i[2]) ?? string.Empty),
												  PostgreSqlCatalog._Strings(i[3]), ((type == CatalogConstraintType.FOREIGN_KEY) ? PostgreSqlCatalog._String(i[4]) : null),
												  PostgreSqlCatalog._Strings(i[5]), ((type == CatalogConstraintType.CHECK) ? PostgreSqlCatalog._String(i[6]) : null), props));
		}
		return rval;
	}


	/// <summary>Loads the indexes.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the indexes.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadIndexesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) Catalog;
		List<object?[]> rows = await catalog._QueryAsync("SELECT x.indexrelid::bigint, n.nspname::text, i.relname::text, x.indisunique, x.indisprimary, pg_get_indexdef(x.indexrelid), " +
														 "am.amname::text, x.indisvalid, pg_get_expr(x.indpred, x.indrelid, true), " +
														 "(SELECT array_agg(pg_get_indexdef(x.indexrelid, k.n::int, true) ORDER BY k.n) FROM generate_series(1, x.indnkeyatts) k(n)), " +
														 "pg_relation_size(x.indexrelid), obj_description(x.indexrelid, 'pg_class'), " +
														 "EXISTS (SELECT 1 FROM pg_constraint k WHERE k.conindid = x.indexrelid AND k.conrelid = x.indrelid) " +
														 "FROM pg_index x JOIN pg_class i ON i.oid = x.indexrelid JOIN pg_namespace n ON n.oid = i.relnamespace JOIN pg_am am ON am.oid = i.relam " +
														 "WHERE x.indrelid = @o::oid ORDER BY i.relname", cancellationToken, ("o", Oid)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string schema = PostgreSqlCatalog._String(i[1])!, name = PostgreSqlCatalog._String(i[2])!, def = (PostgreSqlCatalog._String(i[5]) ?? string.Empty);
			string? comment = PostgreSqlCatalog._String(i[11]);
			string qualified = PostgreSqlCatalog._Qualify(schema, name);
			bool unique = PostgreSqlCatalog._Bool(i[3]), primary = PostgreSqlCatalog._Bool(i[4]);
			CatalogItemFlag flags = ((unique ? CatalogItemFlag.UNIQUE : CatalogItemFlag.NONE) | (primary ? CatalogItemFlag.PRIMARY_KEY : CatalogItemFlag.NONE) |
									 (PostgreSqlCatalog._Bool(i[7]) ? CatalogItemFlag.NONE : CatalogItemFlag.INVALID));
			string sql = (def + ";\n" + ((comment is null) ? string.Empty : ("COMMENT ON INDEX " + qualified + " IS " + PostgreSqlCatalog._Literal(comment) + ";\n")));

			rval.Add(new PostgreSqlObjectItem(catalog, folder, CatalogKind.Index, PostgreSqlCatalog._Long(i[0]), schema, name, qualified, null, flags,
											  m => Task.FromResult<string?>(sql),
											  [new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
											   new CatalogProperty("columns", "databases:property.columns".LookUp("Columns"), string.Join(", ", PostgreSqlCatalog._Strings(i[9]))),
											   new CatalogProperty("method", "postgresql:property.method".LookUp("Method"), PostgreSqlCatalog._String(i[6])),
											   new CatalogProperty("unique", "databases:property.unique".LookUp("Unique"), unique),
											   new CatalogProperty("primarykey", "databases:property.primarykey".LookUp("Primary key"), primary),
											   new CatalogProperty("constraint", "postgresql:property.constraint".LookUp("Constraint"), PostgreSqlCatalog._Bool(i[12])),
											   new CatalogProperty("valid", "postgresql:property.valid".LookUp("Valid"), PostgreSqlCatalog._Bool(i[7])),
											   new CatalogProperty("predicate", "postgresql:property.predicate".LookUp("Predicate"), PostgreSqlCatalog._String(i[8])),
											   new CatalogProperty("size", "databases:property.size".LookUp("Size (bytes)"), PostgreSqlCatalog._Long(i[10])),
											   new CatalogProperty("comment", "postgresql:property.comment".LookUp("Comment"), comment)]));
		}
		return rval;
	}


	/// <summary>Loads the triggers.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the triggers.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadTriggersAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) Catalog;
		List<object?[]> rows = await catalog._QueryAsync("SELECT t.oid::bigint, t.tgname::text, pg_get_triggerdef(t.oid, true), t.tgenabled::text, " +
														 "quote_ident(pn.nspname) || '.' || quote_ident(p.proname), obj_description(t.oid, 'pg_trigger') " +
														 "FROM pg_trigger t JOIN pg_proc p ON p.oid = t.tgfoid JOIN pg_namespace pn ON pn.oid = p.pronamespace " +
														 "WHERE t.tgrelid = @o::oid AND NOT t.tgisinternal ORDER BY t.tgname", cancellationToken, ("o", Oid)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!, enabled = (PostgreSqlCatalog._String(i[3]) ?? "O");
			string? comment = PostgreSqlCatalog._String(i[5]);
			StringBuilder sql = new StringBuilder(PostgreSqlCatalog._String(i[2])).Append(";\n");
			if(enabled != "O")
			{
				sql.Append("ALTER TABLE ").Append(QualifiedName).Append(enabled switch { "D" => " DISABLE", "R" => " ENABLE REPLICA", _ => " ENABLE ALWAYS" })
				   .Append(" TRIGGER ").Append(PostgreSqlCatalog._Quote(name)).Append(";\n");
			}
			if(comment is not null)
			{
				sql.Append("COMMENT ON TRIGGER ").Append(PostgreSqlCatalog._Quote(name)).Append(" ON ").Append(QualifiedName).Append(" IS ").Append(PostgreSqlCatalog._Literal(comment)).Append(";\n");
			}
			string definition = sql.ToString();

			rval.Add(new PostgreSqlObjectItem(catalog, folder, CatalogKind.Trigger, PostgreSqlCatalog._Long(i[0]), Schema, name, (QualifiedName + "." + PostgreSqlCatalog._Quote(name)), null,
											  ((enabled == "D") ? CatalogItemFlag.INVALID : CatalogItemFlag.NONE), m => Task.FromResult<string?>(definition),
											  [new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
											   new CatalogProperty("function", "postgresql:property.function".LookUp("Function"), PostgreSqlCatalog._String(i[4])),
											   new CatalogProperty("enabled", "postgresql:property.enabled".LookUp("Enabled"),
																   enabled switch { "D" => "DISABLED", "R" => "REPLICA", "A" => "ALWAYS", _ => "ORIGIN" }),
											   new CatalogProperty("comment", "postgresql:property.comment".LookUp("Comment"), comment)]));
		}
		return rval;
	}


	/// <summary>Loads the rules; the rule <c>_RETURN</c> of a view is the view itself and is not shown.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rules.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadRulesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) Catalog;
		List<object?[]> rows = await catalog._QueryAsync("SELECT r.oid::bigint, r.rulename::text, pg_get_ruledef(r.oid, true), r.ev_enabled::text, r.ev_type::text, r.is_instead, " +
														 "obj_description(r.oid, 'pg_rewrite') FROM pg_rewrite r WHERE r.ev_class = @o::oid AND r.rulename <> '_RETURN' ORDER BY r.rulename",
														 cancellationToken, ("o", Oid)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!, enabled = (PostgreSqlCatalog._String(i[3]) ?? "O");
			string? comment = PostgreSqlCatalog._String(i[6]);
			StringBuilder sql = new StringBuilder((PostgreSqlCatalog._String(i[2]) ?? string.Empty).Trim().TrimEnd(';')).Append(";\n");
			if(enabled != "O")
			{
				sql.Append("ALTER ").Append(_GetKeyword(RelationKind)).Append(' ').Append(QualifiedName)
				   .Append(enabled switch { "D" => " DISABLE", "R" => " ENABLE REPLICA", _ => " ENABLE ALWAYS" }).Append(" RULE ").Append(PostgreSqlCatalog._Quote(name)).Append(";\n");
			}
			if(comment is not null)
			{
				sql.Append("COMMENT ON RULE ").Append(PostgreSqlCatalog._Quote(name)).Append(" ON ").Append(QualifiedName).Append(" IS ").Append(PostgreSqlCatalog._Literal(comment)).Append(";\n");
			}
			string definition = sql.ToString();

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.Rule, PostgreSqlCatalog._Long(i[0]), Schema, name, (QualifiedName + "." + PostgreSqlCatalog._Quote(name)), null,
											  ((enabled == "D") ? CatalogItemFlag.INVALID : CatalogItemFlag.NONE), m => Task.FromResult<string?>(definition),
											  [new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
											   new CatalogProperty("event", "postgresql:property.event".LookUp("Event"),
																   PostgreSqlCatalog._String(i[4]) switch { "1" => "SELECT", "2" => "UPDATE", "3" => "INSERT", _ => "DELETE" }),
											   new CatalogProperty("instead", "postgresql:property.instead".LookUp("Instead"), PostgreSqlCatalog._Bool(i[5])),
											   new CatalogProperty("enabled", "postgresql:property.enabled".LookUp("Enabled"),
																   enabled switch { "D" => "DISABLED", "R" => "REPLICA", "A" => "ALWAYS", _ => "ORIGIN" }),
											   new CatalogProperty("comment", "postgresql:property.comment".LookUp("Comment"), comment)]));
		}
		return rval;
	}


	/// <summary>Loads the row level security policies; they are shown disabled while row level security is off for the table.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the policies.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadPoliciesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) Catalog;
		bool enabled = PostgreSqlCatalog._Bool(await catalog._ScalarAsync("SELECT relrowsecurity FROM pg_class WHERE oid = @o::oid", cancellationToken, ("o", Oid)).ConfigureAwait(false));
		List<object?[]> rows = await catalog._QueryAsync("SELECT " + PostgreSqlPolicyDefinition._COLUMNS + " FROM pg_policy p WHERE p.polrelid = @o::oid ORDER BY p.polname",
														 cancellationToken, ("o", Oid)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			PostgreSqlPolicyDefinition policy = PostgreSqlPolicyDefinition._FromRow(QualifiedName, i);
			string definition = policy.GetScript();

			rval.Add(new PostgreSqlObjectItem(catalog, folder, PostgreSqlKinds.Policy, policy.Oid, Schema, policy.Name, (QualifiedName + "." + PostgreSqlCatalog._Quote(policy.Name)), null,
											  (enabled ? CatalogItemFlag.NONE : CatalogItemFlag.INVALID), m => Task.FromResult<string?>(definition),
											  [new CatalogProperty("table", "databases:property.table".LookUp("Table"), QualifiedName),
											   new CatalogProperty("command", "postgresql:property.command".LookUp("Command"), policy.Command),
											   new CatalogProperty("policytype", "postgresql:property.policytype".LookUp("Type"), (policy.Permissive ? "PERMISSIVE" : "RESTRICTIVE")),
											   new CatalogProperty("roles", "postgresql:property.roles".LookUp("Roles"),
																   ((policy.Roles.Count == 0) ? PostgreSqlPrivileges.PUBLIC : string.Join(", ", policy.Roles))),
											   new CatalogProperty("using", "postgresql:property.using".LookUp("Using"), policy.Using),
											   new CatalogProperty("withcheck", "postgresql:property.withcheck".LookUp("With check"), policy.WithCheck),
											   new CatalogProperty("rowsecurity", "postgresql:property.rowsecurity".LookUp("Row level security"), enabled),
											   new CatalogProperty("comment", "postgresql:property.comment".LookUp("Comment"), policy.Comment)]));
		}
		return rval;
	}


	/// <summary>Loads the partitions.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the partitions.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadPartitionsAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) Catalog;
		List<object?[]> rows = await catalog._QueryAsync("SELECT c.oid::bigint, n.nspname::text, c.relname::text, c.relkind::text, " +
														 "EXISTS (SELECT 1 FROM pg_constraint k WHERE k.conrelid = c.oid AND k.contype = 'f') " +
														 "FROM pg_inherits i JOIN pg_class c ON c.oid = i.inhrelid JOIN pg_namespace n ON n.oid = c.relnamespace " +
														 "WHERE i.inhparent = @o::oid ORDER BY c.relname", cancellationToken, ("o", Oid)).ConfigureAwait(false);
		return rows.Select(m => (ICatalogItem) new PostgreSqlTableItem(catalog, folder, PostgreSqlCatalog._Long(m[0]), PostgreSqlCatalog._String(m[1])!, PostgreSqlCatalog._String(m[2])!,
																	   PostgreSqlCatalog._String(m[3])!, PostgreSqlCatalog._Bool(m[4]), Flags)).ToList();
	}


	/// <summary>Loads the relations that a view uses.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the references.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadUsesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) Catalog;
		List<object?[]> rows = await catalog._QueryAsync("SELECT DISTINCT n.nspname::text, c.relname::text, c.relkind::text FROM pg_rewrite r " +
														 "JOIN pg_depend d ON d.classid = 'pg_rewrite'::regclass AND d.objid = r.oid AND d.refclassid = 'pg_class'::regclass " +
														 "JOIN pg_class c ON c.oid = d.refobjid JOIN pg_namespace n ON n.oid = c.relnamespace " +
														 "WHERE r.ev_class = @o::oid AND d.refobjid <> @o::oid AND c.relkind IN ('r', 'p', 'v', 'm', 'f') ORDER BY 1, 2",
														 cancellationToken, ("o", Oid)).ConfigureAwait(false);
		return rows.Select(m => (ICatalogItem) new PostgreSqlReferenceItem(catalog, folder, PostgreSqlCatalog._String(m[0])!, PostgreSqlCatalog._String(m[1])!,
																		   _GetKind(PostgreSqlCatalog._String(m[2])!))).ToList();
	}


	/// <summary>Loads the views that use the relation and the tables that refer to it with foreign keys.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the references.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadReferencedByAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		PostgreSqlCatalog catalog = (PostgreSqlCatalog) Catalog;
		List<object?[]> rows = await catalog._QueryAsync("SELECT n.nspname::text, c.relname::text, c.relkind::text, k.conname::text, " +
														 "(SELECT array_agg(a.attname::text ORDER BY x.n) FROM unnest(k.conkey) WITH ORDINALITY x(a, n) " +
														 "JOIN pg_attribute a ON a.attrelid = k.conrelid AND a.attnum = x.a) " +
														 "FROM pg_constraint k JOIN pg_class c ON c.oid = k.conrelid JOIN pg_namespace n ON n.oid = c.relnamespace " +
														 "WHERE k.contype = 'f' AND k.confrelid = @o::oid AND k.conparentid = 0 " +
														 "UNION ALL SELECT DISTINCT n.nspname::text, v.relname::text, v.relkind::text, NULL, NULL::text[] FROM pg_depend d " +
														 "JOIN pg_rewrite r ON d.classid = 'pg_rewrite'::regclass AND d.objid = r.oid JOIN pg_class v ON v.oid = r.ev_class " +
														 "JOIN pg_namespace n ON n.oid = v.relnamespace " +
														 "WHERE d.refclassid = 'pg_class'::regclass AND d.refobjid = @o::oid AND v.oid <> @o::oid ORDER BY 3 DESC, 1, 2, 4",
														 cancellationToken, ("o", Oid)).ConfigureAwait(false);
		return rows.Select(m => (ICatalogItem) new PostgreSqlReferenceItem(catalog, folder, PostgreSqlCatalog._String(m[0])!, PostgreSqlCatalog._String(m[1])!,
																		   _GetKind(PostgreSqlCatalog._String(m[2])!), PostgreSqlCatalog._String(m[3]),
																		   ((m[4] is null) ? null : PostgreSqlCatalog._Strings(m[4])))).ToList();
	}


	/// <summary>Writes the definition of a table or foreign table.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="head">Row of the relation.</param>
	/// <param name="sql">Target.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the definition has been written.</returns>
	private async Task _WriteTableAsync(DbConnection connection, object?[] head, StringBuilder sql, CancellationToken cancellationToken)
	{
		string persistence = (PostgreSqlCatalog._String(head[1]) ?? "p");
		bool partition = PostgreSqlCatalog._Bool(head[2]);

		sql.Append("CREATE ").Append((persistence == "u") ? "UNLOGGED " : ((persistence == "t") ? "TEMPORARY " : string.Empty)).Append(_GetKeyword(RelationKind))
		   .Append(' ').Append(QualifiedName);

		List<string> lines = new();
		if(!partition)
		{
			List<object?[]> cols = await PostgreSqlCatalog._ReadAsync(connection, "SELECT a.attname::text, format_type(a.atttypid, a.atttypmod), a.attnotnull, pg_get_expr(d.adbin, d.adrelid), " +
																				  "a.attidentity::text, a.attgenerated::text, " +
																				  "CASE WHEN a.attcollation <> 0 AND a.attcollation <> t.typcollation THEN quote_ident(cn.nspname) || '.' || quote_ident(co.collname) END, " +
																				  "a.attfdwoptions::text[] " +
																				  "FROM pg_attribute a JOIN pg_type t ON t.oid = a.atttypid " +
																				  "LEFT JOIN pg_attrdef d ON d.adrelid = a.attrelid AND d.adnum = a.attnum " +
																				  "LEFT JOIN pg_collation co ON co.oid = a.attcollation LEFT JOIN pg_namespace cn ON cn.oid = co.collnamespace " +
																				  "WHERE a.attrelid = @o::oid AND a.attnum > 0 AND NOT a.attisdropped AND a.attislocal ORDER BY a.attnum",
																	  cancellationToken, ("o", Oid)).ConfigureAwait(false);
			foreach(object?[] i in cols)
			{
				StringBuilder line = new StringBuilder(PostgreSqlCatalog._Quote(PostgreSqlCatalog._String(i[0])!)).Append(' ').Append(PostgreSqlCatalog._String(i[1]));
				string identity = (PostgreSqlCatalog._String(i[4]) ?? string.Empty), generated = (PostgreSqlCatalog._String(i[5]) ?? string.Empty);
				IReadOnlyList<string> options = PostgreSqlCatalog._Strings(i[7]);

				if(options.Count > 0) { line.Append(" OPTIONS (").Append(_FormatOptions(options, true)).Append(')'); }
				if(PostgreSqlCatalog._String(i[6]) is string collation) { line.Append(" COLLATE ").Append(collation); }
				if(identity.Length > 0) { line.Append((identity == "a") ? " GENERATED ALWAYS AS IDENTITY" : " GENERATED BY DEFAULT AS IDENTITY"); }
				else if(generated.Length > 0) { line.Append(" GENERATED ALWAYS AS (").Append(PostgreSqlCatalog._String(i[3])).Append((generated == "v") ? ") VIRTUAL" : ") STORED"); }
				else if(PostgreSqlCatalog._String(i[3]) is string def) { line.Append(" DEFAULT ").Append(def); }
				if(PostgreSqlCatalog._Bool(i[2])) { line.Append(" NOT NULL"); }
				lines.Add(line.ToString());
			}
		}

		List<object?[]> constraints = await PostgreSqlCatalog._ReadAsync(connection, "SELECT conname::text, pg_get_constraintdef(oid, true), contype::text FROM pg_constraint " +
																					 "WHERE conrelid = @o::oid AND contype IN ('p', 'u', 'c', 'x', 'f') AND conislocal " +
																					 "ORDER BY CASE contype WHEN 'p' THEN 0 WHEN 'u' THEN 1 WHEN 'c' THEN 2 WHEN 'x' THEN 3 ELSE 4 END, conname",
																		 cancellationToken, ("o", Oid)).ConfigureAwait(false);
		List<string> after = new();
		foreach(object?[] i in constraints)
		{
			string text = ("CONSTRAINT " + PostgreSqlCatalog._Quote(PostgreSqlCatalog._String(i[0])!) + " " + PostgreSqlCatalog._String(i[1]));
			if((PostgreSqlCatalog._String(i[2]) == "f") || partition) { after.Add("ALTER TABLE " + QualifiedName + "\n" + _INDENT + "ADD " + text + ";"); }
			else { lines.Add(text); }
		}

		if(partition)
		{
			sql.Append(" PARTITION OF ").Append(PostgreSqlCatalog._String(head[8])).Append('\n').Append(_INDENT).Append(PostgreSqlCatalog._String(head[3]));
		}
		else
		{
			sql.Append(" (");
			if(lines.Count > 0) { sql.Append('\n').Append(_INDENT).Append(string.Join(",\n" + _INDENT, lines)).Append('\n'); }
			sql.Append(')');
			if(PostgreSqlCatalog._String(head[8]) is string parents) { sql.Append("\nINHERITS (").Append(parents).Append(')'); }
		}
		if(PostgreSqlCatalog._String(head[4]) is string key) { sql.Append("\nPARTITION BY ").Append(key); }
		if(PostgreSqlCatalog._String(head[11]) is string server)
		{
			sql.Append("\nSERVER ").Append(PostgreSqlCatalog._Quote(server));
			IReadOnlyList<string> options = PostgreSqlCatalog._Strings(head[12]);
			if(options.Count > 0) { sql.Append("\nOPTIONS (").Append(_FormatOptions(options, true)).Append(')'); }
		}
		IReadOnlyList<string> storage = PostgreSqlCatalog._Strings(head[5]);
		if(storage.Count > 0) { sql.Append("\nWITH (").Append(_FormatOptions(storage, false)).Append(')'); }
		if(PostgreSqlCatalog._String(head[6]) is string tablespace) { sql.Append("\nTABLESPACE ").Append(PostgreSqlCatalog._Quote(tablespace)); }
		sql.Append(";\n");

		foreach(string i in after) { sql.Append('\n').Append(i).Append('\n'); }
	}


	/// <summary>Writes the indexes, triggers, rules and comments of the relation.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="comment">Comment of the relation, NULL for none.</param>
	/// <param name="sql">Target.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the definitions have been written.</returns>
	private async Task _WriteDependentsAsync(DbConnection connection, string? comment, StringBuilder sql, CancellationToken cancellationToken)
	{
		List<string> parts = new();

		if(_Indexes is not null)
		{
			parts.AddRange((await PostgreSqlCatalog._ReadAsync(connection, "SELECT pg_get_indexdef(x.indexrelid) FROM pg_index x JOIN pg_class i ON i.oid = x.indexrelid " +
																		   "WHERE x.indrelid = @o::oid AND NOT EXISTS (SELECT 1 FROM pg_constraint k WHERE k.conindid = x.indexrelid AND k.conrelid = x.indrelid) " +
																		   "ORDER BY i.relname", cancellationToken, ("o", Oid)).ConfigureAwait(false))
						   .Select(m => PostgreSqlCatalog._String(m[0]) + ";"));
		}
		if(_Triggers is not null)
		{
			parts.AddRange((await PostgreSqlCatalog._ReadAsync(connection, "SELECT pg_get_triggerdef(oid, true) FROM pg_trigger WHERE tgrelid = @o::oid AND NOT tgisinternal ORDER BY tgname",
															   cancellationToken, ("o", Oid)).ConfigureAwait(false))
						   .Select(m => PostgreSqlCatalog._String(m[0]) + ";"));
		}
		if(_Rules is not null)
		{
			parts.AddRange((await PostgreSqlCatalog._ReadAsync(connection, "SELECT pg_get_ruledef(oid, true) FROM pg_rewrite WHERE ev_class = @o::oid AND rulename <> '_RETURN' ORDER BY rulename",
															   cancellationToken, ("o", Oid)).ConfigureAwait(false))
						   .Select(m => (PostgreSqlCatalog._String(m[0]) ?? string.Empty).Trim().TrimEnd(';') + ";"));
		}
		if(_Policies is not null)
		{
			object?[]? rls = (await PostgreSqlCatalog._ReadAsync(connection, "SELECT relrowsecurity, relforcerowsecurity FROM pg_class WHERE oid = @o::oid", cancellationToken, ("o", Oid))
													 .ConfigureAwait(false)).FirstOrDefault();
			if((rls is not null) && PostgreSqlCatalog._Bool(rls[0])) { parts.Add("ALTER TABLE " + QualifiedName + " ENABLE ROW LEVEL SECURITY;"); }
			if((rls is not null) && PostgreSqlCatalog._Bool(rls[1])) { parts.Add("ALTER TABLE " + QualifiedName + " FORCE ROW LEVEL SECURITY;"); }
			parts.AddRange((await PostgreSqlCatalog._ReadAsync(connection, "SELECT " + PostgreSqlPolicyDefinition._COLUMNS + " FROM pg_policy p WHERE p.polrelid = @o::oid ORDER BY p.polname",
															   cancellationToken, ("o", Oid)).ConfigureAwait(false))
						   .Select(m => PostgreSqlPolicyDefinition._FromRow(QualifiedName, m).GetScript().TrimEnd('\n')));
		}
		if(parts.Count > 0) { sql.Append('\n').Append(string.Join("\n", parts)).Append('\n'); }

		List<string> comments = new();
		if(comment is not null) { comments.Add("COMMENT ON " + _GetKeyword(RelationKind) + " " + QualifiedName + " IS " + PostgreSqlCatalog._Literal(comment) + ";"); }
		foreach(object?[] i in await PostgreSqlCatalog._ReadAsync(connection, "SELECT a.attname::text, d.description FROM pg_description d " +
																			  "JOIN pg_attribute a ON a.attrelid = d.objoid AND a.attnum = d.objsubid " +
																			  "WHERE d.classoid = 'pg_class'::regclass AND d.objoid = @o::oid AND d.objsubid > 0 ORDER BY a.attnum",
																  cancellationToken, ("o", Oid)).ConfigureAwait(false))
		{
			comments.Add("COMMENT ON COLUMN " + QualifiedName + "." + PostgreSqlCatalog._Quote(PostgreSqlCatalog._String(i[0])!) + " IS " + PostgreSqlCatalog._Literal(PostgreSqlCatalog._String(i[1]) ?? string.Empty) + ";");
		}
		if(comments.Count > 0) { sql.Append('\n').Append(string.Join("\n", comments)).Append('\n'); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the folder of the partitions, NULL for relations that are not partitioned.</summary>
	internal CatalogFolder? _PartitionFolder
	{
		get { return _Partitions; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier.</summary>
	public long Oid
	{
		get;
	}


	/// <summary>Gets the schema.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the partitioned table of a partition, NULL if the relation is no partition.</summary>
	/// <remarks>Partitions are shown in the folder "Partitions" of their partitioned table.</remarks>
	public PostgreSqlTableItem? PartitionedTable
	{
		get { return ((Parent as CatalogFolder)?.Parent as PostgreSqlTableItem); }
	}


	/// <summary>Gets the relation kind of <c>pg_class</c>: <c>r</c> table, <c>p</c> partitioned table, <c>v</c> view, <c>m</c>
	///          materialized view or <c>f</c> foreign table.</summary>
	public string RelationKind
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the tables that can become partitions of this partitioned table: the tables and partitioned tables outside
	///          the system schemas that are no partitions, without this table.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the qualified names and the names, the tables of the schema of this table first.</returns>
	public async Task<IReadOnlyList<(string QualifiedName, string Name)>> GetAttachableTablesAsync(CancellationToken cancellationToken = default)
	{
		List<object?[]> rows = await ((PostgreSqlCatalog) Catalog)._QueryAsync("SELECT quote_ident(n.nspname) || '.' || quote_ident(c.relname), c.relname::text FROM pg_class c " +
																			  "JOIN pg_namespace n ON n.oid = c.relnamespace WHERE c.relkind IN ('r', 'p') AND NOT c.relispartition " +
																			  "AND c.oid <> @o::oid AND n.nspname NOT IN ('pg_catalog', 'information_schema') AND n.nspname NOT LIKE 'pg\\_%' " +
																			  "ORDER BY n.nspname = @s DESC, 1", cancellationToken, ("o", Oid), ("s", Schema)).ConfigureAwait(false);
		return rows.Select(m => (PostgreSqlCatalog._String(m[0])!, PostgreSqlCatalog._String(m[1])!)).ToList();
	}


	/// <summary>Reads the definition of the table for the table editor.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the table no longer exists or is no table.</returns>
	public Task<PostgreSqlTableDefinition?> GetTableDefinitionAsync(CancellationToken cancellationToken = default)
	{
		return PostgreSqlTableDefinition.LoadAsync(Catalog, Schema, Name, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return PostgreSqlCatalog._Qualify(Schema, Name); }
	}


	/// <inheritdoc/>
	public override string? Query
	{
		get { return ("SELECT * FROM " + QualifiedName); }
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		base.Invalidate();
		_Columns.Invalidate();
		_Constraints?.Invalidate();
		_Indexes?.Invalidate();
		_Triggers?.Invalidate();
		_Rules?.Invalidate();
		_Policies?.Invalidate();
		_Partitions?.Invalidate();
		_Uses?.Invalidate();
		_ReferencedBy.Invalidate();
	}


	/// <inheritdoc/>
	/// <remarks>Relations are dropped ("Drop", "Drop Cascade"). Tables are also truncated; tables, partitioned tables and materialized
	///          views are vacuumed and analyzed, foreign tables analyzed; tables and materialized views are reindexed, and materialized
	///          views are refreshed, also concurrently. Partitions are detached from their partitioned table. System relations have no
	///          actions.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		string keyword = _GetKeyword(RelationKind);
		List<ICatalogAction> rval = [.. _PostgreSqlActions._Drop("DROP " + keyword + " " + QualifiedName, _PostgreSqlActions._RelationObjects(Oid))];
		if(RelationKind is "r" or "p")
		{
			rval.Add(new CatalogSqlAction("truncate", "databases:action.truncate", "Truncate", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_ITEM),
										  m => "TRUNCATE TABLE " + m.QualifiedName));
		}
		if(RelationKind is "r" or "p" or "m")
		{
			rval.Add(new CatalogSqlAction("vacuum", "postgresql:action.vacuum", "Vacuum", CatalogActionOption.REFRESH_ITEM, m => "VACUUM " + m.QualifiedName));
		}
		if(RelationKind != "v")
		{
			rval.Add(new CatalogSqlAction("analyze", "postgresql:action.analyze", "Analyze", CatalogActionOption.REFRESH_ITEM, m => "ANALYZE " + m.QualifiedName));
		}
		if(RelationKind is "r" or "m")
		{
			rval.Add(new CatalogSqlAction("reindex", "postgresql:action.reindex", "Reindex", (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_ITEM),
										  m => "REINDEX TABLE " + m.QualifiedName));
		}
		if(RelationKind == "m")
		{
			rval.Add(new CatalogSqlAction("refresh", "postgresql:action.refresh", "Refresh", (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_ITEM),
										  m => "REFRESH MATERIALIZED VIEW " + m.QualifiedName));
			rval.Add(new CatalogSqlAction("refresh.concurrently", "postgresql:action.refreshconcurrently", "Refresh Concurrently",
										  (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_ITEM), m => "REFRESH MATERIALIZED VIEW CONCURRENTLY " + m.QualifiedName));
		}
		if(PartitionedTable is PostgreSqlTableItem parent)
		{
			rval.Add(new CatalogSqlAction("detach", "postgresql:action.detach", "Detach Partition", (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_OWNER),
										  m => "ALTER TABLE " + parent.QualifiedName + " DETACH PARTITION " + m.QualifiedName,
										  (m, n) => Task.FromResult<string?>("postgresql:action.detach.notice".LookUp("$name becomes a table of its own; its rows no longer belong to $parent.",
																													   ("name", m.QualifiedName), ("parent", parent.QualifiedName)))));
		}
		return rval;
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		List<ICatalogItem> rval = [_Columns];
		if(_Constraints is not null) { rval.Add(_Constraints); }
		if(_Indexes is not null) { rval.Add(_Indexes); }
		if(_Triggers is not null) { rval.Add(_Triggers); }
		if(_Rules is not null) { rval.Add(_Rules); }
		if(_Policies is not null) { rval.Add(_Policies); }
		if(_Partitions is not null) { rval.Add(_Partitions); }
		if(_Uses is not null) { rval.Add(_Uses); }
		rval.Add(_ReferencedBy);
		return Task.FromResult<IReadOnlyList<ICatalogItem>>(rval);
	}


	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return Catalog.UseConnectionAsync<string?>(async (m, n) =>
		{
			object?[]? head = (await PostgreSqlCatalog._ReadAsync(m, "SELECT c.relkind::text, c.relpersistence::text, c.relispartition, pg_get_expr(c.relpartbound, c.oid, true), " +
																	 "CASE WHEN c.relkind = 'p' THEN pg_get_partkeydef(c.oid) END, c.reloptions::text[], t.spcname::text, " +
																	 "obj_description(c.oid, 'pg_class'), " +
																	 "(SELECT string_agg(quote_ident(pn.nspname) || '.' || quote_ident(p.relname), ', ' ORDER BY i.inhseqno) " +
																	 "FROM pg_inherits i JOIN pg_class p ON p.oid = i.inhparent JOIN pg_namespace pn ON pn.oid = p.relnamespace WHERE i.inhrelid = c.oid), " +
																	 "CASE WHEN c.relkind IN ('v', 'm') THEN pg_get_viewdef(c.oid, true) END, c.relispopulated, fs.srvname::text, ft.ftoptions::text[] " +
																	 "FROM pg_class c LEFT JOIN pg_tablespace t ON t.oid = c.reltablespace " +
																	 "LEFT JOIN pg_foreign_table ft ON ft.ftrelid = c.oid LEFT JOIN pg_foreign_server fs ON fs.oid = ft.ftserver " +
																	 "WHERE c.oid = @o::oid", n, ("o", Oid)).ConfigureAwait(false)).FirstOrDefault();
			if(head is null) { return null; }

			StringBuilder rval = new();
			if(RelationKind is "v" or "m")
			{
				string query = (PostgreSqlCatalog._String(head[9]) ?? string.Empty).Trim().TrimEnd(';').TrimEnd();
				rval.Append((RelationKind == "v") ? "CREATE OR REPLACE VIEW " : "CREATE MATERIALIZED VIEW ").Append(QualifiedName);
				IReadOnlyList<string> options = PostgreSqlCatalog._Strings(head[5]);
				if(options.Count > 0) { rval.Append(" WITH (").Append(_FormatOptions(options, false)).Append(')'); }
				rval.Append(" AS\n").Append(query);
				if(RelationKind == "m") { rval.Append(PostgreSqlCatalog._Bool(head[10]) ? "\nWITH DATA" : "\nWITH NO DATA"); }
				rval.Append(";\n");
			}
			else { await _WriteTableAsync(m, head, rval, n).ConfigureAwait(false); }

			await _WriteDependentsAsync(m, PostgreSqlCatalog._String(head[7]), rval, n).ConfigureAwait(false);
			return rval.ToString();
		}, cancellationToken);
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		object?[]? row = (await ((PostgreSqlCatalog) Catalog)._QueryAsync("SELECT pg_get_userbyid(c.relowner)::text, c.reltuples::bigint, " +
																		  "CASE WHEN c.relkind IN ('r', 'm') THEN pg_total_relation_size(c.oid) END, t.spcname::text, c.relpersistence::text, " +
																		  "c.relrowsecurity, obj_description(c.oid, 'pg_class'), pg_get_expr(c.relpartbound, c.oid, true), " +
																		  "CASE WHEN c.relkind = 'p' THEN pg_get_partkeydef(c.oid) END, fs.srvname::text " +
																		  "FROM pg_class c LEFT JOIN pg_tablespace t ON t.oid = c.reltablespace " +
																		  "LEFT JOIN pg_foreign_table ft ON ft.ftrelid = c.oid LEFT JOIN pg_foreign_server fs ON fs.oid = ft.ftserver " +
																		  "WHERE c.oid = @o::oid", cancellationToken, ("o", Oid)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return []; }

		long rows = PostgreSqlCatalog._Long(row[1]);
		List<CatalogProperty> rval = [new CatalogProperty("type", "databases:property.type".LookUp("Type"), Kind.Text),
									  new CatalogProperty("owner", "postgresql:property.owner".LookUp("Owner"), PostgreSqlCatalog._String(row[0]))];
		if(RelationKind is "r" or "m" or "p")
		{
			rval.Add(new CatalogProperty("rows", "postgresql:property.rows".LookUp("Rows (estimated)"), ((rows < 0) ? null : rows)));
			rval.Add(new CatalogProperty("size", "databases:property.size".LookUp("Size (bytes)"), ((row[2] is null) ? null : PostgreSqlCatalog._Long(row[2]))));
			rval.Add(new CatalogProperty("tablespace", "postgresql:property.tablespace".LookUp("Tablespace"), PostgreSqlCatalog._String(row[3])));
		}
		if(RelationKind is "r" or "p")
		{
			rval.Add(new CatalogProperty("persistence", "postgresql:property.persistence".LookUp("Persistence"),
										 PostgreSqlCatalog._String(row[4]) switch { "u" => "UNLOGGED", "t" => "TEMPORARY", _ => "PERMANENT" }));
			rval.Add(new CatalogProperty("rowsecurity", "postgresql:property.rowsecurity".LookUp("Row level security"), PostgreSqlCatalog._Bool(row[5])));
		}
		if(row[8] is not null) { rval.Add(new CatalogProperty("partitionkey", "postgresql:property.partitionkey".LookUp("Partition key"), PostgreSqlCatalog._String(row[8]))); }
		if(row[7] is not null) { rval.Add(new CatalogProperty("partitionbound", "postgresql:property.partitionbound".LookUp("Partition bound"), PostgreSqlCatalog._String(row[7]))); }
		if(row[9] is not null) { rval.Add(new CatalogProperty("server", "postgresql:property.server".LookUp("Server"), PostgreSqlCatalog._String(row[9]))); }
		rval.Add(new CatalogProperty("comment", "postgresql:property.comment".LookUp("Comment"), PostgreSqlCatalog._String(row[6])));
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ITableItem                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Tables and foreign tables are updatable; views and materialized views are not.</remarks>
	public bool IsUpdatable
	{
		get { return (RelationKind is "r" or "p" or "f"); }
	}


	/// <inheritdoc/>
	public bool? HasForeignKeys
	{
		get { return _ForeignKeys; }
	}


	/// <inheritdoc/>
	public async ValueTask<IReadOnlyList<IColumnItem>> GetColumnsAsync(CancellationToken cancellationToken = default)
	{
		return (await _Columns.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).Cast<IColumnItem>().ToList();
	}


	/// <inheritdoc/>
	/// <remarks><para>Returns the columns of the primary key, otherwise those of the first UNIQUE constraint or unique index without
	///          expressions and predicate whose columns are NOT NULL.</para>
	///          <para>Tables without such a key are identified by the system column <c>ctid</c>, the physical position of the row;
	///          partitioned tables and tables with child tables by <c>tableoid</c> and <c>ctid</c>, because the positions of rows
	///          in different partitions can be the same. The <c>ctid</c> changes with every update, so the edited rows are read back
	///          with <c>RETURNING</c>. Views, materialized views and foreign tables without key return an empty list.</para></remarks>
	public async ValueTask<IReadOnlyList<string>> GetKeyColumnsAsync(CancellationToken cancellationToken = default)
	{
		List<object?[]> rows = await ((PostgreSqlCatalog) Catalog)._QueryAsync("SELECT x.indisprimary, " +
																			  "(SELECT array_agg(a.attname::text ORDER BY k.n) FROM unnest(x.indkey::int2[]) WITH ORDINALITY k(a, n) " +
																			  "JOIN pg_attribute a ON a.attrelid = x.indrelid AND a.attnum = k.a WHERE k.n <= x.indnkeyatts), " +
																			  "(SELECT bool_and(a.attnotnull) FROM unnest(x.indkey::int2[]) WITH ORDINALITY k(a, n) " +
																			  "JOIN pg_attribute a ON a.attrelid = x.indrelid AND a.attnum = k.a WHERE k.n <= x.indnkeyatts) " +
																			  "FROM pg_index x WHERE x.indrelid = @o::oid AND x.indisunique AND x.indisvalid AND x.indpred IS NULL AND x.indexprs IS NULL " +
																			  "ORDER BY x.indisprimary DESC, x.indnkeyatts, x.indexrelid", cancellationToken, ("o", Oid)).ConfigureAwait(false);
		foreach(object?[] i in rows)
		{
			if(PostgreSqlCatalog._Bool(i[0]) || PostgreSqlCatalog._Bool(i[2])) { return PostgreSqlCatalog._Strings(i[1]); }
		}

		if(RelationKind is not ("r" or "p")) { return []; }
		bool children = ((RelationKind == "p") ||
						 PostgreSqlCatalog._Bool(await ((PostgreSqlCatalog) Catalog)._ScalarAsync("SELECT relhassubclass FROM pg_class WHERE oid = @o::oid", cancellationToken, ("o", Oid))
																  .ConfigureAwait(false)));
		return (children ? ["tableoid", "ctid"] : ["ctid"]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>System relations cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return !Flags.HasFlag(CatalogItemFlag.SYSTEM); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_PostgreSqlActions._GetRenameStatements(this, name, m => "ALTER " + _GetKeyword(RelationKind) + " " + QualifiedName + " RENAME TO " + m));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _PostgreSqlActions._RenameAsync(this, name, cancellationToken);
	}
}
