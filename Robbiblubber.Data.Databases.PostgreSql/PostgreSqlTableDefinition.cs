namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class describes the structure of a PostgreSQL table, for the table editor: columns, primary key, UNIQUE and
///          CHECK constraints, foreign keys and comments.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new table.
///          <see cref="GetStatements"/> compares it with the definition in the database and returns the statements that make the
///          changes: <c>CREATE TABLE</c> for a new table, otherwise <c>ALTER TABLE</c> statements that rename, add, drop and change
///          columns and constraints, so the rows stay. Columns are recognized by their number, constraints by their name in the
///          database.</para>
///          <para>Other constraints (exclusion constraints, inherited constraints and constraints with options the editor does not
///          show, such as <c>DEFERRABLE</c> or <c>NOT VALID</c>) are kept as they are (<see cref="OtherConstraints"/>).
///          Tables with inherited columns (without being partitions) and foreign tables are read-only
///          (<see cref="ReadOnlyReason"/>).</para>
///          <para>Partitioned tables have a strategy and a key (<see cref="PartitionStrategy"/>, <see cref="PartitionKey"/>), which
///          are set when the table is created. Partitions (<see cref="PartitionOf"/>) have the columns of their partitioned table
///          (<see cref="PostgreSqlColumnDefinition.IsInherited"/>); they can have defaults, NOT NULL, constraints and comments of
///          their own. A changed bound (<see cref="PartitionBound"/>) detaches and attaches the partition again.</para>
///          <para>PostgreSQL cannot change the order of columns or the expression of a generated column; new columns are added at
///          the end.</para></remarks>
public sealed class PostgreSqlTableDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Indentation of the CREATE statement.</summary>
	private const string _INDENT = "    ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Partitioning by ranges of the key.</summary>
	public const string RANGE = "RANGE";

	/// <summary>Partitioning by lists of key values.</summary>
	public const string LIST = "LIST";

	/// <summary>Partitioning by the hash of the key.</summary>
	public const string HASH = "HASH";

	/// <summary>Bound of the default partition.</summary>
	public const string DEFAULT = "DEFAULT";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public PostgreSqlTableDefinition(string schema, string name)
	{
		Schema = schema;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema, unquoted.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets or sets if row level security is enabled: the policies of the table decide which rows a role sees and
	///          changes (<c>ENABLE ROW LEVEL SECURITY</c>).</summary>
	/// <remarks>Without policies, a table with row level security shows no rows to other roles than its owner.</remarks>
	public bool RowSecurity
	{
		get; set;
	}


	/// <summary>Gets or sets if row level security also applies to the owner of the table (<c>FORCE ROW LEVEL SECURITY</c>).</summary>
	public bool ForceRowSecurity
	{
		get; set;
	}


	/// <summary>Gets or sets the partitioning strategy (<see cref="RANGE"/>, <see cref="LIST"/> or <see cref="HASH"/>), NULL if the
	///          table is not partitioned.</summary>
	/// <remarks>PostgreSQL cannot change the partitioning of an existing table.</remarks>
	public string? PartitionStrategy
	{
		get; set;
	}


	/// <summary>Gets or sets the partition key: columns and expressions separated by commas, for example <c>created</c> or
	///          <c>lower(name)</c>; empty if the table is not partitioned.</summary>
	public string PartitionKey
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the qualified name of the partitioned table, NULL if the table is no partition.</summary>
	public string? PartitionOf
	{
		get; set;
	}


	/// <summary>Gets or sets the bound of the partition, for example <c>FOR VALUES FROM ('2025-01-01') TO ('2026-01-01')</c> or
	///          <see cref="DEFAULT"/>; <c>FOR VALUES</c> may be left out. NULL if the table is no partition.</summary>
	public string? PartitionBound
	{
		get; set;
	}


	/// <summary>Gets the columns.</summary>
	public List<PostgreSqlColumnDefinition> Columns
	{
		get; private set;
	} = [];


	/// <summary>Gets the columns of the primary key, unquoted; empty for none.</summary>
	public List<string> PrimaryKey
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the name of the primary key, NULL to let PostgreSQL choose one.</summary>
	public string? PrimaryKeyName
	{
		get; set;
	}


	/// <summary>Gets the UNIQUE constraints.</summary>
	public List<PostgreSqlUniqueConstraint> Uniques
	{
		get; private set;
	} = [];


	/// <summary>Gets the CHECK constraints.</summary>
	public List<PostgreSqlCheckConstraint> Checks
	{
		get; private set;
	} = [];


	/// <summary>Gets the foreign keys.</summary>
	public List<PostgreSqlForeignKey> ForeignKeys
	{
		get; private set;
	} = [];


	/// <summary>Gets the constraints that the editor keeps as they are, as <c>CONSTRAINT name definition</c>.</summary>
	public IReadOnlyList<string> OtherConstraints
	{
		get; private set;
	} = [];


	/// <summary>Gets why the table cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return PostgreSqlCatalog._Qualify(Schema, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name of the primary key in the database, NULL if the table has none.</summary>
	internal string? _OriginalPrimaryKeyName
	{
		get; set;
	}


	/// <summary>Gets or sets the columns of the partitioned table of a new partition, NULL for none; the statements set the
	///          defaults and NOT NULL that differ from them.</summary>
	internal IReadOnlyList<PostgreSqlColumnDefinition>? _ParentColumns
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a table from the database.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such table.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no PostgreSQL catalog.</exception>
	public static async Task<PostgreSqlTableDefinition?> LoadAsync(ICatalog catalog, string schema, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not PostgreSqlCatalog c) { throw new ArgumentException("The catalog is no PostgreSQL catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(schema);
		ArgumentNullException.ThrowIfNull(name);

		return await c.UseConnectionAsync(async (m, n) =>
		{
			object?[]? head = (await PostgreSqlCatalog._ReadAsync(m, "SELECT c.oid::bigint, obj_description(c.oid, 'pg_class'), c.relkind::text, c.relispartition, " +
																	  "EXISTS (SELECT 1 FROM pg_attribute a WHERE a.attrelid = c.oid AND a.attnum > 0 AND a.attinhcount > 0), " +
																	  "c.relrowsecurity, c.relforcerowsecurity, CASE WHEN c.relkind = 'p' THEN pg_get_partkeydef(c.oid) END, " +
																	  "(SELECT quote_ident(pn.nspname) || '.' || quote_ident(pc.relname) FROM pg_inherits i JOIN pg_class pc ON pc.oid = i.inhparent " +
																	  "JOIN pg_namespace pn ON pn.oid = pc.relnamespace WHERE i.inhrelid = c.oid AND c.relispartition), " +
																	  "pg_get_expr(c.relpartbound, c.oid, true) " +
																	  "FROM pg_class c JOIN pg_namespace s ON s.oid = c.relnamespace " +
																	  "WHERE s.nspname = @s AND c.relname = @n AND c.relkind IN ('r', 'p', 'f')", n, ("s", schema), ("n", name))
													 .ConfigureAwait(false)).FirstOrDefault();
			if(head is null) { return null; }

			long oid = PostgreSqlCatalog._Long(head[0]);
			string kind = (PostgreSqlCatalog._String(head[2]) ?? "r");
			PostgreSqlTableDefinition rval = new(schema, name) { Comment = PostgreSqlCatalog._String(head[1]), RowSecurity = PostgreSqlCatalog._Bool(head[5]),
																 ForceRowSecurity = PostgreSqlCatalog._Bool(head[6]) };
			(rval.PartitionStrategy, rval.PartitionKey) = _ParsePartitionKey(PostgreSqlCatalog._String(head[7]));
			if(PostgreSqlCatalog._Bool(head[3]))
			{
				rval.PartitionOf = PostgreSqlCatalog._String(head[8]);
				rval.PartitionBound = PostgreSqlCatalog._String(head[9]);
			}

			if(kind == "f")
			{
				rval.ReadOnlyReason = "postgresql:table.readonly.foreign".LookUp("Foreign tables are changed with SQL.");
			}
			else if((!PostgreSqlCatalog._Bool(head[3])) && PostgreSqlCatalog._Bool(head[4]))
			{
				rval.ReadOnlyReason = "postgresql:table.readonly.inherited".LookUp("The table inherits columns from another table; change its structure with SQL.");
			}

			foreach(object?[] i in await PostgreSqlCatalog._ReadAsync(m, "SELECT a.attnum::int, a.attname::text, format_type(a.atttypid, a.atttypmod), a.attnotnull, " +
																		 "CASE WHEN a.attgenerated = '' THEN pg_get_expr(d.adbin, d.adrelid) END, a.attidentity::text, " +
																		 "CASE WHEN a.attgenerated <> '' THEN pg_get_expr(d.adbin, d.adrelid) END, " +
																		 "CASE WHEN a.attcollation <> 0 AND a.attcollation <> t.typcollation THEN quote_ident(cn.nspname) || '.' || quote_ident(co.collname) END, " +
																		 "col_description(a.attrelid, a.attnum), a.attinhcount > 0 " +
																		 "FROM pg_attribute a JOIN pg_type t ON t.oid = a.atttypid " +
																		 "LEFT JOIN pg_attrdef d ON d.adrelid = a.attrelid AND d.adnum = a.attnum " +
																		 "LEFT JOIN pg_collation co ON co.oid = a.attcollation LEFT JOIN pg_namespace cn ON cn.oid = co.collnamespace " +
																		 "WHERE a.attrelid = @o::oid AND a.attnum > 0 AND NOT a.attisdropped ORDER BY a.attnum", n, ("o", oid)).ConfigureAwait(false))
			{
				rval.Columns.Add(new PostgreSqlColumnDefinition(PostgreSqlCatalog._String(i[1])!, (PostgreSqlCatalog._String(i[2]) ?? string.Empty))
				{
					_Number = (int) PostgreSqlCatalog._Long(i[0]),
					IsNotNull = PostgreSqlCatalog._Bool(i[3]),
					Default = PostgreSqlCatalog._String(i[4]),
					Identity = (PostgreSqlCatalog._String(i[5]) switch { "a" => PostgreSqlIdentity.ALWAYS, "d" => PostgreSqlIdentity.BY_DEFAULT, _ => PostgreSqlIdentity.NONE }),
					Generated = PostgreSqlCatalog._String(i[6]),
					Collation = PostgreSqlCatalog._String(i[7]),
					Comment = PostgreSqlCatalog._String(i[8]),
					IsInherited = PostgreSqlCatalog._Bool(i[9])
				});
			}

			List<string> others = [];
			foreach(object?[] i in await PostgreSqlCatalog._ReadAsync(m, "SELECT k.conname::text, k.contype::text, " +
																		 "(SELECT array_agg(a.attname::text ORDER BY x.n) FROM unnest(k.conkey) WITH ORDINALITY x(a, n) " +
																		 "JOIN pg_attribute a ON a.attrelid = k.conrelid AND a.attnum = x.a), " +
																		 "pg_get_expr(k.conbin, k.conrelid), quote_ident(fn.nspname) || '.' || quote_ident(fc.relname), " +
																		 "(SELECT array_agg(a.attname::text ORDER BY x.n) FROM unnest(k.confkey) WITH ORDINALITY x(a, n) " +
																		 "JOIN pg_attribute a ON a.attrelid = k.confrelid AND a.attnum = x.a), " +
																		 "k.confdeltype::text, k.confupdtype::text, pg_get_constraintdef(k.oid, true), " +
																		 "(k.coninhcount > 0 OR k.condeferrable OR NOT k.convalidated OR (k.contype = 'c' AND k.connoinherit) OR k.confmatchtype NOT IN ('s', ' ') " +
																		 "OR (k.contype IN ('p', 'u') AND (EXISTS (SELECT 1 FROM pg_index x WHERE x.indexrelid = k.conindid AND x.indnatts > x.indnkeyatts) " +
																		 "OR pg_get_constraintdef(k.oid) LIKE '%NULLS NOT DISTINCT%'))) " +
																		 "FROM pg_constraint k LEFT JOIN pg_class fc ON fc.oid = k.confrelid LEFT JOIN pg_namespace fn ON fn.oid = fc.relnamespace " +
																		 "WHERE k.conrelid = @o::oid AND k.contype IN ('p', 'u', 'c', 'f', 'x') ORDER BY k.conname", n, ("o", oid)).ConfigureAwait(false))
			{
				string conname = PostgreSqlCatalog._String(i[0])!, type = (PostgreSqlCatalog._String(i[1]) ?? string.Empty);
				IReadOnlyList<string> columns = PostgreSqlCatalog._Strings(i[2]);
				if((type == "x") || PostgreSqlCatalog._Bool(i[9]))
				{
					others.Add("CONSTRAINT " + PostgreSqlCatalog._Quote(conname) + " " + PostgreSqlCatalog._String(i[8]));
					continue;
				}

				switch(type)
				{
					case "p":
						rval.PrimaryKey.AddRange(columns);
						rval.PrimaryKeyName = rval._OriginalPrimaryKeyName = conname;
						break;
					case "u":
						rval.Uniques.Add(new PostgreSqlUniqueConstraint(columns, conname) { _OriginalName = conname });
						break;
					case "c":
						rval.Checks.Add(new PostgreSqlCheckConstraint((PostgreSqlCatalog._String(i[3]) ?? string.Empty), conname) { _OriginalName = conname });
						break;
					case "f":
						rval.ForeignKeys.Add(new PostgreSqlForeignKey(columns, (PostgreSqlCatalog._String(i[4]) ?? string.Empty), PostgreSqlCatalog._Strings(i[5]), conname)
						{
							_OriginalName = conname,
							OnDelete = _GetAction(PostgreSqlCatalog._String(i[6])),
							OnUpdate = _GetAction(PostgreSqlCatalog._String(i[7]))
						});
						break;
				}
			}
			rval.OtherConstraints = others;

			return rval;
		}, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Splits the partition key as <c>pg_get_partkeydef</c> returns it.</summary>
	/// <param name="definition">Definition, for example <c>RANGE (created)</c>; NULL if the table is not partitioned.</param>
	/// <returns>Returns the strategy, NULL if the table is not partitioned, and the key without the parentheses.</returns>
	private static (string? Strategy, string Key) _ParsePartitionKey(string? definition)
	{
		if(string.IsNullOrWhiteSpace(definition)) { return (null, string.Empty); }

		definition = definition.Trim();
		int n = definition.IndexOf(' ');
		if(n < 0) { return (definition.ToUpperInvariant(), string.Empty); }

		string key = definition[(n + 1)..].Trim();
		if(key.StartsWith('(') && key.EndsWith(')')) { key = key[1..^1].Trim(); }
		return (definition[..n].ToUpperInvariant(), key);
	}


	/// <summary>Gets the referential action of a code of <c>pg_constraint</c>.</summary>
	/// <param name="code">Code.</param>
	/// <returns>Returns the action, NULL for <c>NO ACTION</c>.</returns>
	private static string? _GetAction(string? code)
	{
		return PostgreSqlForeignKey._Normalize(PostgreSqlTableItem._GetAction(code));
	}


	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key; the text is looked up with <c>postgresql:table.error.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="name">Value of <c>$name</c>.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text, string? name = null)
	{
		return ("postgresql:table.error." + key).LookUp(text, ("name", name ?? string.Empty));
	}


	/// <summary>Gets a text as SQL string literal, NULL as <c>NULL</c>.</summary>
	/// <param name="text">Text, NULL for none.</param>
	/// <returns>Returns the literal.</returns>
	private static string _Literal(string? text)
	{
		return ((text is null) ? "NULL" : PostgreSqlCatalog._Literal(text));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the UNIQUE and CHECK constraints and the foreign keys of the definition.</summary>
	/// <returns>Returns the constraints.</returns>
	private IEnumerable<PostgreSqlTableConstraint> _GetConstraints()
	{
		return Uniques.Cast<PostgreSqlTableConstraint>().Concat(Checks).Concat(ForeignKeys);
	}


	/// <summary>Gets the primary key as it is written in CREATE TABLE and ADD CONSTRAINT.</summary>
	/// <param name="columns">Columns, unquoted.</param>
	/// <returns>Returns the SQL, NULL if there is no primary key.</returns>
	private string? _GetPrimaryKey(IEnumerable<string> columns)
	{
		if(PrimaryKey.Count == 0) { return null; }

		string body = ("PRIMARY KEY (" + PostgreSqlTableConstraint._Join(columns) + ")");
		return (string.IsNullOrWhiteSpace(PrimaryKeyName) ? body : ("CONSTRAINT " + PostgreSqlCatalog._Quote(PrimaryKeyName.Trim()) + " " + body));
	}


	/// <summary>Gets the PARTITION BY clause.</summary>
	/// <returns>Returns the clause with a line break before it, empty if the table is not partitioned.</returns>
	private string _GetPartitionBy()
	{
		return ((PartitionStrategy is null) ? string.Empty : ("\nPARTITION BY " + PartitionStrategy + " (" + PartitionKey.Trim() + ")"));
	}


	/// <summary>Gets the statements that create the table.</summary>
	/// <returns>Returns CREATE TABLE, the statements of row level security and the COMMENT statements.</returns>
	private List<string> _GetCreateStatements()
	{
		if(PartitionOf is not null) { return _GetCreatePartitionStatements(); }

		List<string> parts = Columns.Select(m => m.ToSql()).ToList();
		if(_GetPrimaryKey(PrimaryKey) is string key) { parts.Add(key); }
		parts.AddRange(_GetConstraints().Select(m => m.ToSql()));
		parts.AddRange(OtherConstraints);

		List<string> rval = ["CREATE TABLE " + QualifiedName + " (\n" + _INDENT + string.Join(",\n" + _INDENT, parts) + "\n)" + _GetPartitionBy()];
		if(RowSecurity) { rval.Add("ALTER TABLE " + QualifiedName + " ENABLE ROW LEVEL SECURITY"); }
		if(ForceRowSecurity) { rval.Add("ALTER TABLE " + QualifiedName + " FORCE ROW LEVEL SECURITY"); }
		if(Comment is not null) { rval.Add("COMMENT ON TABLE " + QualifiedName + " IS " + _Literal(Comment)); }
		foreach(PostgreSqlColumnDefinition i in Columns.Where(m => m.Comment is not null))
		{
			rval.Add("COMMENT ON COLUMN " + QualifiedName + "." + PostgreSqlCatalog._Quote(i.Name) + " IS " + _Literal(i.Comment));
		}
		return rval;
	}


	/// <summary>Gets the statements that create a partition.</summary>
	/// <returns>Returns CREATE TABLE … PARTITION OF, the statements that set defaults and NOT NULL that differ from the partitioned
	///          table, add the constraints, set row level security and the comments.</returns>
	private List<string> _GetCreatePartitionStatements()
	{
		string table = QualifiedName, head = ("ALTER TABLE " + table + " ");
		List<string> rval = ["CREATE TABLE " + table + " PARTITION OF " + PartitionOf + "\n" + _INDENT + GetSqlBound(PartitionBound) + _GetPartitionBy()];

		IReadOnlyList<PostgreSqlColumnDefinition> parent = (_ParentColumns ?? []);
		for(int i = 0; i < Math.Min(parent.Count, Columns.Count); i++) { _AlterColumn(table, parent[i], Columns[i], rval, false); }
		if(_GetPrimaryKey(PrimaryKey) is string key) { rval.Add(head + "ADD " + key); }
		foreach(PostgreSqlTableConstraint i in _GetConstraints().OrderBy(m => (m is PostgreSqlForeignKey) ? 1 : 0)) { rval.Add(head + "ADD " + i.ToSql()); }

		if(RowSecurity) { rval.Add(head + "ENABLE ROW LEVEL SECURITY"); }
		if(ForceRowSecurity) { rval.Add(head + "FORCE ROW LEVEL SECURITY"); }
		if(Comment is not null) { rval.Add("COMMENT ON TABLE " + table + " IS " + _Literal(Comment)); }
		foreach(PostgreSqlColumnDefinition i in Columns.Where(m => m.Comment is not null))
		{
			rval.Add("COMMENT ON COLUMN " + table + "." + PostgreSqlCatalog._Quote(i.Name) + " IS " + _Literal(i.Comment));
		}
		return rval;
	}


	/// <summary>Gets the statements that change a column.</summary>
	/// <param name="table">Qualified name of the table.</param>
	/// <param name="old">Column in the database.</param>
	/// <param name="column">Changed column.</param>
	/// <param name="rval">List the statements are added to.</param>
	/// <param name="drop">Determines if only the identity and the expression are dropped, otherwise the other changes are made.</param>
	/// <remarks>Identities and expressions of all columns are dropped first, because PostgreSQL cannot change the type of a column
	///          that a generated column uses.</remarks>
	private static void _AlterColumn(string table, PostgreSqlColumnDefinition old, PostgreSqlColumnDefinition column, List<string> rval, bool drop)
	{
		string head = ("ALTER TABLE " + table + " ALTER COLUMN " + PostgreSqlCatalog._Quote(column.Name) + " ");
		bool type = ((old.Type.Trim() != column.Type.Trim()) || (old.Collation != column.Collation));
		bool @default = (old.Default != column.Default);

		if(drop)
		{
			if((old.Identity != PostgreSqlIdentity.NONE) && (column.Identity == PostgreSqlIdentity.NONE)) { rval.Add(head + "DROP IDENTITY"); }
			if((old.Generated is not null) && (column.Generated is null)) { rval.Add(head + "DROP EXPRESSION"); }
			return;
		}

		if((old.Default is not null) && (@default || type)) { rval.Add(head + "DROP DEFAULT"); }
		if(type)
		{
			rval.Add(head + "TYPE " + column.Type.Trim() + ((column.Collation is null) ? string.Empty : (" COLLATE " + column.Collation)) +
					 " USING " + PostgreSqlCatalog._Quote(column.Name) + "::" + column.Type.Trim());
		}
		if((column.Default is not null) && (@default || type)) { rval.Add(head + "SET DEFAULT " + column.Default); }

		bool notNull = (column.IsNotNull || (column.Identity != PostgreSqlIdentity.NONE));
		if(notNull && (!old.IsNotNull)) { rval.Add(head + "SET NOT NULL"); }
		if((!notNull) && old.IsNotNull) { rval.Add(head + "DROP NOT NULL"); }

		if((old.Identity == PostgreSqlIdentity.NONE) && (column.Identity != PostgreSqlIdentity.NONE))
		{
			rval.Add(head + "ADD " + PostgreSqlColumnDefinition._GetIdentityClause(column.Identity));
		}
		else if((old.Identity != PostgreSqlIdentity.NONE) && (column.Identity != PostgreSqlIdentity.NONE) && (old.Identity != column.Identity))
		{
			rval.Add(head + "SET GENERATED " + PostgreSqlColumnDefinition._GetIdentityKeyword(column.Identity));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a partition bound as it is written after the partition: <c>DEFAULT</c> or <c>FOR VALUES …</c>.</summary>
	/// <param name="bound">Bound, with or without <c>FOR VALUES</c>; NULL for none.</param>
	/// <returns>Returns the bound, empty for none.</returns>
	public static string GetSqlBound(string? bound)
	{
		string rval = (bound ?? string.Empty).Trim();
		if((rval.Length == 0) || rval.Equals(DEFAULT, StringComparison.OrdinalIgnoreCase)) { return ((rval.Length == 0) ? rval : DEFAULT); }

		return (rval.StartsWith("FOR VALUES", StringComparison.OrdinalIgnoreCase) ? rval : ("FOR VALUES " + rval));
	}


	/// <summary>Gets a template of a bound for a partitioning strategy.</summary>
	/// <param name="strategy">Strategy: <see cref="RANGE"/>, <see cref="LIST"/> or <see cref="HASH"/>.</param>
	/// <returns>Returns the template, for example <c>FOR VALUES FROM () TO ()</c>, empty for an unknown strategy.</returns>
	public static string GetBoundTemplate(string? strategy)
	{
		return strategy switch
		{
			RANGE => "FOR VALUES FROM () TO ()",
			LIST => "FOR VALUES IN ()",
			HASH => "FOR VALUES WITH (MODULUS 2, REMAINDER 0)",
			_ => string.Empty
		};
	}


	/// <summary>Creates the definition of a new partition of a partitioned table.</summary>
	/// <param name="parent">Definition of the partitioned table.</param>
	/// <param name="name">Name of the partition, unquoted; it is created in the schema of the partitioned table.</param>
	/// <returns>Returns the definition: the columns of the partitioned table and a template of the bound.</returns>
	/// <exception cref="ArgumentException">Thrown when the table is not partitioned.</exception>
	public static PostgreSqlTableDefinition CreatePartition(PostgreSqlTableDefinition parent, string name)
	{
		ArgumentNullException.ThrowIfNull(parent);
		if(parent.PartitionStrategy is null) { throw new ArgumentException("The table " + parent.QualifiedName + " is not partitioned.", nameof(parent)); }

		List<PostgreSqlColumnDefinition> columns = parent.Columns.Select(m => m.Clone()).ToList();
		foreach(PostgreSqlColumnDefinition i in columns)
		{
			i._Number = 0;
			i.IsInherited = true;
			i.Comment = null;
		}

		PostgreSqlTableDefinition rval = new(parent.Schema, name) { PartitionOf = parent.QualifiedName, PartitionBound = GetBoundTemplate(parent.PartitionStrategy),
																	_ParentColumns = columns.Select(m => m.Clone()).ToList() };
		rval.Columns.AddRange(columns);
		return rval;
	}


	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy; its columns and constraints refer to the same objects in the database.</returns>
	public PostgreSqlTableDefinition Clone()
	{
		PostgreSqlTableDefinition rval = (PostgreSqlTableDefinition) MemberwiseClone();
		rval.Columns = Columns.Select(m => m.Clone()).ToList();
		rval.PrimaryKey = PrimaryKey.ToList();
		rval.Uniques = Uniques.Select(m => (PostgreSqlUniqueConstraint) m.Clone()).ToList();
		rval.Checks = Checks.Select(m => (PostgreSqlCheckConstraint) m.Clone()).ToList();
		rval.ForeignKeys = ForeignKeys.Select(m => (PostgreSqlForeignKey) m.Clone()).ToList();
		return rval;
	}


	/// <summary>Renames a column, also in the primary key and the column lists of the constraints.</summary>
	/// <param name="column">Column.</param>
	/// <param name="name">New name, unquoted.</param>
	/// <remarks>CHECK conditions are not changed; PostgreSQL changes them itself when the column is renamed.</remarks>
	public void RenameColumn(PostgreSqlColumnDefinition column, string name)
	{
		ArgumentNullException.ThrowIfNull(column);
		ArgumentNullException.ThrowIfNull(name);

		string old = column.Name;
		column.Name = name;

		void rename(List<string> names)
		{
			for(int i = 0; i < names.Count; i++)
			{
				if(names[i] == old) { names[i] = name; }
			}
		}

		rename(PrimaryKey);
		foreach(PostgreSqlUniqueConstraint i in Uniques) { rename(i.Columns); }
		foreach(PostgreSqlForeignKey i in ForeignKeys) { rename(i.Columns); }
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new table.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(PostgreSqlTableDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The table needs a name."); }

		if((PartitionStrategy is not null) && (PartitionStrategy is not (RANGE or LIST or HASH))) { return _Error("strategy", "The partitioning strategy must be RANGE, LIST or HASH."); }
		if((PartitionStrategy is not null) && string.IsNullOrWhiteSpace(PartitionKey)) { return _Error("partitionkey", "A partitioned table needs a partition key."); }
		if((original is not null) && ((original.PartitionStrategy != PartitionStrategy) || (original.PartitionKey.Trim() != PartitionKey.Trim())))
		{
			return _Error("partitioning", "PostgreSQL cannot change the partitioning of a table; create a new table.");
		}
		if(PartitionOf is not null)
		{
			if(GetSqlBound(PartitionBound).Length == 0) { return _Error("bound", "The partition needs a bound: FOR VALUES … or DEFAULT."); }
			if(Columns.FirstOrDefault(m => !m.IsInherited) is PostgreSqlColumnDefinition own)
			{
				return _Error("partitioncolumn", "The partition cannot have the column $name of its own; add it to the partitioned table.", own.Name);
			}
			IReadOnlyList<PostgreSqlColumnDefinition> before = (original?.Columns ?? _ParentColumns ?? []);
			if((before.Count > Columns.Count) || ((original is not null) && (original.Columns.FirstOrDefault(m => !Columns.Any(n => n._Number == m._Number)) is not null)))
			{
				PostgreSqlColumnDefinition dropped = ((original is null) ? before[Columns.Count] : original.Columns.First(m => !Columns.Any(n => n._Number == m._Number)));
				return _Error("inheritedcolumn", "The column $name belongs to the partitioned table; change it there.", dropped.Name);
			}
			for(int n = 0; n < Columns.Count; n++)
			{
				PostgreSqlColumnDefinition i = Columns[n];
				PostgreSqlColumnDefinition? o = ((original is null) ? before.ElementAtOrDefault(n) : original.Columns.FirstOrDefault(m => m._Number == i._Number));
				if((o is not null) && ((o.Name != i.Name) || (o.Type.Trim() != i.Type.Trim()) || (o.Collation != i.Collation) || (o.Identity != i.Identity) || (o.Generated != i.Generated)))
				{
					return _Error("inheritedcolumn", "The column $name belongs to the partitioned table; change it there.", o.Name);
				}
			}
		}

		HashSet<string> names = [];
		foreach(PostgreSqlColumnDefinition i in Columns)
		{
			if(string.IsNullOrWhiteSpace(i.Name)) { return _Error("columnname", "Every column needs a name."); }
			if(!names.Add(i.Name)) { return _Error("duplicate", "There are two columns $name.", i.Name); }
			if(string.IsNullOrWhiteSpace(i.Type)) { return _Error("type", "The column $name needs a type.", i.Name); }
			if((i.Generated is not null) && ((i.Default is not null) || (i.Identity != PostgreSqlIdentity.NONE)))
			{
				return _Error("generated", "The generated column $name cannot have a default or be an identity column.", i.Name);
			}
			if((i.Identity != PostgreSqlIdentity.NONE) && (i.Default is not null)) { return _Error("identity", "The identity column $name cannot have a default.", i.Name); }
		}

		if(original is not null)
		{
			Dictionary<int, PostgreSqlColumnDefinition> old = original.Columns.ToDictionary(m => m._Number);
			int last = 0;
			bool added = false;
			foreach(PostgreSqlColumnDefinition i in Columns)
			{
				if(!i.IsExisting)
				{
					added = true;
					continue;
				}
				if(added || (i._Number < last)) { return _Error("order", "PostgreSQL cannot change the order of columns; new columns are added at the end."); }
				last = i._Number;

				if(old.TryGetValue(i._Number, out PostgreSqlColumnDefinition? o) && (i.Generated is not null) && (i.Generated != o.Generated))
				{
					return _Error("expression", "PostgreSQL cannot change the expression of the column $name or make it generated; drop the column and add a new one.", i.Name);
				}
			}
		}

		foreach(string i in PrimaryKey)
		{
			if(!names.Contains(i)) { return _Error("keycolumn", "The primary key refers to the column $name, which the table does not have.", i); }
		}
		foreach(PostgreSqlUniqueConstraint i in Uniques)
		{
			if(i.Columns.Count == 0) { return _Error("uniquecolumns", "A UNIQUE constraint needs columns."); }
			if(i.Columns.FirstOrDefault(m => !names.Contains(m)) is string missing) { return _Error("uniquecolumn", "A UNIQUE constraint refers to the column $name, which the table does not have.", missing); }
		}
		foreach(PostgreSqlCheckConstraint i in Checks)
		{
			if(string.IsNullOrWhiteSpace(i.Expression)) { return _Error("check", "A CHECK constraint needs a condition."); }
		}
		foreach(PostgreSqlForeignKey i in ForeignKeys)
		{
			if(i.Columns.Count == 0) { return _Error("keycolumns", "A foreign key needs columns."); }
			if(i.Columns.FirstOrDefault(m => !names.Contains(m)) is string missing) { return _Error("foreigncolumn", "A foreign key refers to the column $name, which the table does not have.", missing); }
			if(string.IsNullOrWhiteSpace(i.Table)) { return _Error("foreigntable", "A foreign key needs the table it refers to."); }
			if((i.ReferencedColumns.Count > 0) && (i.ReferencedColumns.Count != i.Columns.Count))
			{
				return _Error("foreigncount", "A foreign key needs as many referenced columns as columns.");
			}
		}

		HashSet<string> constraints = [];
		foreach(string? i in _GetConstraints().Select(m => m.Name).Append(PrimaryKeyName))
		{
			if((!string.IsNullOrWhiteSpace(i)) && (!constraints.Add(i.Trim()))) { return _Error("constraintname", "There are two constraints $name.", i.Trim()); }
		}
		return null;
	}


	/// <summary>Gets the statements that create the table or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new table.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks><para>For an existing table, in this order: the table is renamed; a partition with a changed bound is detached and
	///          attached again; changed and removed constraints are dropped, renamed
	///          ones renamed; removed columns are dropped, renamed ones renamed, changed ones altered (identity and expression,
	///          type with <c>USING</c>, default, NOT NULL), new ones added; then the new and changed constraints are added, row
	///          level security is changed and the comments set.</para>
	///          <para>The statements are executed in one transaction; an error of the server undoes all of them.</para></remarks>
	public IReadOnlyList<string> GetStatements(PostgreSqlTableDefinition? original)
	{
		if(original is null) { return _GetCreateStatements(); }

		List<string> rval = [];
		string table = QualifiedName;
		if(Name != original.Name) { rval.Add("ALTER TABLE " + original.QualifiedName + " RENAME TO " + PostgreSqlCatalog._Quote(Name)); }
		string head = ("ALTER TABLE " + table + " ");

		if((PartitionOf is not null) && (GetSqlBound(PartitionBound) != GetSqlBound(original.PartitionBound)))
		{
			rval.Add("ALTER TABLE " + PartitionOf + " DETACH PARTITION " + table);
			rval.Add("ALTER TABLE " + PartitionOf + " ATTACH PARTITION " + table + " " + GetSqlBound(PartitionBound));
		}

		Dictionary<int, PostgreSqlColumnDefinition> columns = Columns.Where(m => m.IsExisting).ToDictionary(m => m._Number);
		Dictionary<string, string> renamed = original.Columns.Where(m => columns.ContainsKey(m._Number)).ToDictionary(m => m.Name, m => columns[m._Number].Name);
		IEnumerable<string> map(IEnumerable<string> names) => names.Select(m => renamed.TryGetValue(m, out string? n) ? n : m);

		Dictionary<string, PostgreSqlTableConstraint> current = _GetConstraints().Where(m => m.IsExisting).ToDictionary(m => m._OriginalName!);
		List<PostgreSqlTableConstraint> add = _GetConstraints().Where(m => !m.IsExisting).ToList();
		List<string> renames = [];

		string? newKey = _GetPrimaryKey(PrimaryKey);
		bool keyChanged = ((original.PrimaryKey.Count > 0) != (PrimaryKey.Count > 0)) || (!map(original.PrimaryKey).SequenceEqual(PrimaryKey));
		if((original._OriginalPrimaryKeyName is string oldKeyName) && keyChanged) { rval.Add(head + "DROP CONSTRAINT " + PostgreSqlCatalog._Quote(oldKeyName)); }
		else if((original._OriginalPrimaryKeyName is string keyName) && (!string.IsNullOrWhiteSpace(PrimaryKeyName)) && (PrimaryKeyName.Trim() != keyName))
		{
			renames.Add(head + "RENAME CONSTRAINT " + PostgreSqlCatalog._Quote(keyName) + " TO " + PostgreSqlCatalog._Quote(PrimaryKeyName.Trim()));
		}

		foreach(PostgreSqlTableConstraint i in original.ForeignKeys.Cast<PostgreSqlTableConstraint>().Concat(original.Uniques).Concat(original.Checks))
		{
			string name = i._OriginalName!;
			if(current.TryGetValue(name, out PostgreSqlTableConstraint? c) && (c._GetBody(m => m) == i._GetBody(map)))
			{
				if((!string.IsNullOrWhiteSpace(c.Name)) && (c.Name.Trim() != name))
				{
					renames.Add(head + "RENAME CONSTRAINT " + PostgreSqlCatalog._Quote(name) + " TO " + PostgreSqlCatalog._Quote(c.Name.Trim()));
				}
				continue;
			}
			rval.Add(head + "DROP CONSTRAINT " + PostgreSqlCatalog._Quote(name));
			if(c is not null) { add.Add(c); }
		}

		foreach(PostgreSqlColumnDefinition i in original.Columns.Where(m => !columns.ContainsKey(m._Number)))
		{
			rval.Add(head + "DROP COLUMN " + PostgreSqlCatalog._Quote(i.Name));
		}
		foreach(PostgreSqlColumnDefinition i in original.Columns.Where(m => columns.ContainsKey(m._Number)))
		{
			if(columns[i._Number].Name != i.Name) { rval.Add(head + "RENAME COLUMN " + PostgreSqlCatalog._Quote(i.Name) + " TO " + PostgreSqlCatalog._Quote(columns[i._Number].Name)); }
		}
		rval.AddRange(renames);
		foreach(bool i in new[] { true, false })
		{
			foreach(PostgreSqlColumnDefinition j in original.Columns.Where(m => columns.ContainsKey(m._Number))) { _AlterColumn(table, j, columns[j._Number], rval, i); }
		}
		foreach(PostgreSqlColumnDefinition i in Columns.Where(m => !m.IsExisting)) { rval.Add(head + "ADD COLUMN " + i.ToSql()); }

		if((newKey is not null) && (keyChanged || (original._OriginalPrimaryKeyName is null))) { rval.Add(head + "ADD " + newKey); }
		foreach(PostgreSqlTableConstraint i in add.OrderBy(m => (m is PostgreSqlForeignKey) ? 1 : 0)) { rval.Add(head + "ADD " + i.ToSql()); }

		if(RowSecurity != original.RowSecurity) { rval.Add(head + (RowSecurity ? "ENABLE" : "DISABLE") + " ROW LEVEL SECURITY"); }
		if(ForceRowSecurity != original.ForceRowSecurity) { rval.Add(head + (ForceRowSecurity ? "FORCE" : "NO FORCE") + " ROW LEVEL SECURITY"); }

		if(Comment != original.Comment) { rval.Add("COMMENT ON TABLE " + table + " IS " + _Literal(Comment)); }
		Dictionary<int, PostgreSqlColumnDefinition> old = original.Columns.ToDictionary(m => m._Number);
		foreach(PostgreSqlColumnDefinition i in Columns)
		{
			string? before = ((i.IsExisting && old.TryGetValue(i._Number, out PostgreSqlColumnDefinition? o)) ? o.Comment : null);
			if(i.Comment != before) { rval.Add("COMMENT ON COLUMN " + table + "." + PostgreSqlCatalog._Quote(i.Name) + " IS " + _Literal(i.Comment)); }
		}

		return rval;
	}
}
