namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using Npgsql;

using Robbiblubber.Localization;



/// <summary>This class exports objects of a PostgreSQL database to an SQL script.</summary>
/// <remarks><para>Schemas are created first, then extensions, then the other objects in the order of their dependencies, otherwise
///          in the order of their creation. The rows follow, then the ownership of sequences, foreign keys, the data of
///          materialized views, indexes, triggers, policies, privileges and comments, so the rows are loaded without checks and
///          triggers.</para>
///          <para>Sequences owned by exported tables are exported with them; sequences of identity columns are created by their
///          tables. Generated columns are not exported as data. The rows of partitioned tables are exported with their
///          partitions, foreign tables are exported without rows.</para>
///          <para>The rows are read in one transaction (REPEATABLE READ), so they are consistent. Objects are created without
///          owner; the script runs as the user who runs it. The privileges are written as GRANT and REVOKE statements that change
///          the default privileges of PostgreSQL; the privileges of the owners are left out.</para>
///          <para>The export runs on the catalog connection, so the catalog cannot be used while the rows are read.</para></remarks>
public sealed class PostgreSqlExporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>First object identifier of objects that are not built in.</summary>
	private const long _FIRST_NORMAL_OID = 16384;

	/// <summary>Maps an object of <c>pg_depend</c> to the object of an export unit: rules to their views, defaults and
	///          constraints to their relations or domains, array types to their element types, row types of relations to the
	///          relations, and composite types to their types; <c>{0}</c> is the column of the class, <c>{1}</c> the column of the
	///          object. Foreign keys are left out, because they are added after the rows.</summary>
	private const string _MAP_OBJECT = "CASE {0} WHEN 'pg_rewrite'::regclass THEN (SELECT r.ev_class FROM pg_rewrite r WHERE r.oid = {1}) " +
									   "WHEN 'pg_attrdef'::regclass THEN (SELECT x.adrelid FROM pg_attrdef x WHERE x.oid = {1}) " +
									   "WHEN 'pg_constraint'::regclass THEN (SELECT COALESCE(NULLIF(k.conrelid, 0), k.contypid) FROM pg_constraint k WHERE k.oid = {1} AND k.contype <> 'f') " +
									   "WHEN 'pg_type'::regclass THEN (SELECT CASE WHEN c.relkind IS NOT NULL AND c.relkind <> 'c' THEN c.oid ELSE e.oid END FROM pg_type t " +
									   "JOIN pg_type e ON e.oid = CASE WHEN t.typelem <> 0 AND t.typlen = -1 THEN t.typelem ELSE t.oid END " +
									   "LEFT JOIN pg_class c ON c.oid = e.typrelid WHERE t.oid = {1}) " +
									   "WHEN 'pg_class'::regclass THEN (SELECT CASE WHEN c.relkind = 'c' THEN c.reltype ELSE c.oid END FROM pg_class c WHERE c.oid = {1}) " +
									   "ELSE {1} END";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of the statement that sets the owner of a sequence.</summary>
	private static readonly Regex _OwnedByPattern = new(@"^ALTER\s+SEQUENCE\s.+\sOWNED\s+BY\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

	/// <summary>Pattern of the statement that adds a foreign key.</summary>
	private static readonly Regex _ForeignKeyPattern = new(@"^ALTER\s+TABLE\s.+\sADD\s+CONSTRAINT\s.+\sFOREIGN\s+KEY\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

	/// <summary>Pattern of the statement that creates an index.</summary>
	private static readonly Regex _IndexPattern = new(@"^CREATE\s+(UNIQUE\s+)?INDEX\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>Pattern of the statements that create, enable or disable a rule; rules are created after the rows, like triggers,
	///          so INSERT rules do not change the rows of the export.</summary>
	private static readonly Regex _RulePattern = new(@"^(CREATE\s+(OR\s+REPLACE\s+)?RULE\b|ALTER\s+(TABLE|VIEW)\s.+\s(ENABLE|DISABLE)\s+(ALWAYS\s+|REPLICA\s+)?RULE\b)",
													 RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

	/// <summary>Pattern of the statements of row level security: ENABLE, DISABLE, FORCE and NO FORCE ROW LEVEL SECURITY, CREATE POLICY
	///          and COMMENT ON POLICY; they come after the data, so the rows are not checked by the policies.</summary>
	private static readonly Regex _PolicyPattern = new(@"^(CREATE\s+POLICY\b|COMMENT\s+ON\s+POLICY\b|ALTER\s+TABLE\s.+\s(ENABLE|DISABLE|FORCE|NO\s+FORCE)\s+ROW\s+LEVEL\s+SECURITY\s*$)",
													   RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

	/// <summary>Pattern of the statements that create, enable or disable a trigger.</summary>
	private static readonly Regex _TriggerPattern = new(@"^(CREATE\s+(OR\s+REPLACE\s+)?(CONSTRAINT\s+)?TRIGGER\b|ALTER\s+TABLE\s.+\s(ENABLE|DISABLE)\s+(ALWAYS\s+|REPLICA\s+)?TRIGGER\b)",
														RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

	/// <summary>Pattern of the table and the name of a statement that adds a foreign key.</summary>
	private static readonly Regex _ForeignKeyNamePattern = new(@"^ALTER\s+TABLE\s+(?:ONLY\s+)?(?<table>.+?)\s+ADD\s+CONSTRAINT\s+(?<name>""(?:[^""]|"""")+""|\S+)\s+FOREIGN\s+KEY\b",
															   RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

	/// <summary>Pattern of the statement that sets a comment.</summary>
	private static readonly Regex _CommentPattern = new(@"^COMMENT\s+ON\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>Pattern of the statement that creates a schema.</summary>
	private static readonly Regex _SchemaPattern = new(@"^CREATE\s+SCHEMA\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>Pattern of the end of a materialized view that is created with its data.</summary>
	private static readonly Regex _WithDataPattern = new(@"\bWITH\s+DATA\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	/// <summary>Pattern of the start of a DROP statement without IF EXISTS.</summary>
	private static readonly Regex _DropPattern = new(@"^(DROP\s+(?:MATERIALIZED\s+VIEW|FOREIGN\s+TABLE|TEXT\s+SEARCH\s+\w+|\w+))\s+(?!IF\s+EXISTS\b)",
													 RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly PostgreSqlCatalog _Catalog;

	/// <summary>Options.</summary>
	private readonly PostgreSqlExportOptions _Options;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the items.</param>
	/// <param name="options">Options.</param>
	/// <exception cref="ArgumentException">Thrown when the catalog is not a PostgreSQL catalog.</exception>
	public PostgreSqlExporter(ICatalog catalog, PostgreSqlExportOptions options)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentNullException.ThrowIfNull(options);

		_Catalog = ((catalog as PostgreSqlCatalog) ?? throw new ArgumentException("The catalog is not a PostgreSQL catalog.", nameof(catalog)));
		_Options = options;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the SQL literal of a value in its text form.</summary>
	/// <param name="text">Text, NULL for NULL.</param>
	/// <returns>Returns the literal: NULL, a string in single quotes, or an escape string (<c>E'…'</c>) for text with
	///          backslashes or control characters.</returns>
	/// <remarks>Line breaks are written as escapes, so a change of the line endings of the script does not change the data.</remarks>
	internal static string _Literal(string? text)
	{
		if(text is null) { return "NULL"; }

		bool escape = false;
		foreach(char i in text)
		{
			if((i == '\\') || (i < ' ')) { escape = true; break; }
		}
		if(!escape) { return ("'" + text.Replace("'", "''") + "'"); }

		StringBuilder rval = new("E'", text.Length + 8);
		foreach(char i in text)
		{
			switch(i)
			{
				case '\\': rval.Append(@"\\"); break;
				case '\'': rval.Append("''"); break;
				case '\n': rval.Append(@"\n"); break;
				case '\r': rval.Append(@"\r"); break;
				case '\t': rval.Append(@"\t"); break;
				default:
					if(i < ' ') { rval.Append(@"\x").Append(((int) i).ToString("x2", CultureInfo.InvariantCulture)); }
					else { rval.Append(i); }
					break;
			}
		}
		return rval.Append('\'').ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes text; its line breaks become the line breaks of the writer.</summary>
	/// <param name="writer">Writer.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns a task.</returns>
	private static Task _WriteAsync(TextWriter writer, string text)
	{
		return writer.WriteAsync(text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", writer.NewLine));
	}


	/// <summary>Writes statements, each with a semicolon, and an empty line after them.</summary>
	/// <param name="writer">Writer.</param>
	/// <param name="statements">Statements.</param>
	/// <returns>Returns a task.</returns>
	private static async Task _WriteAsync(TextWriter writer, IEnumerable<string> statements)
	{
		bool any = false;
		foreach(string i in statements)
		{
			await _WriteAsync(writer, _Statement(i) + "\n").ConfigureAwait(false);
			any = true;
		}
		if(any) { await _WriteAsync(writer, "\n").ConfigureAwait(false); }
	}


	/// <summary>Gets the text of a statement with a semicolon.</summary>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the statement, ending with a semicolon.</returns>
	private static string _Statement(string sql)
	{
		sql = sql.TrimEnd();
		return (sql.EndsWith(';') ? sql : (sql + ";"));
	}


	/// <summary>Gets the DROP statement of an item with IF EXISTS.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the statement, NULL if the item cannot be dropped.</returns>
	private static string? _GetDrop(ICatalogItem item)
	{
		string? rval = item.Actions.OfType<CatalogSqlAction>().FirstOrDefault(m => m.Key == "drop")?.GetSql(item);
		return ((rval is null) ? null : _DropPattern.Replace(rval.Trim(), "$1 IF EXISTS ", 1));
	}


	/// <summary>Gets the statement that drops a foreign key, if the table and the foreign key exist.</summary>
	/// <param name="statement">Statement that adds the foreign key.</param>
	/// <returns>Returns the statement, NULL if the statement has not been recognized.</returns>
	private static string? _GetDropForeignKey(string statement)
	{
		Match m = _ForeignKeyNamePattern.Match(statement);
		return (m.Success ? ("ALTER TABLE IF EXISTS " + m.Groups["table"].Value + " DROP CONSTRAINT IF EXISTS " + m.Groups["name"].Value) : null);
	}


	/// <summary>Gets the statements that change the default privileges of an object to its privileges; the privileges of its owner
	///          are left out.</summary>
	/// <param name="privileges">Privileges.</param>
	/// <param name="sqlName">Name as it is written after the object type.</param>
	/// <returns>Returns the statements.</returns>
	private static IReadOnlyList<string> _GetGrants(PostgreSqlPrivileges privileges, string sqlName)
	{
		PostgreSqlPrivileges current = privileges.Clone(), defaults = privileges.GetDefault();
		current.Grants.RemoveAll(m => m.Role == privileges.Owner);
		defaults.Grants.RemoveAll(m => m.Role == privileges.Owner);

		return current.GetStatements(defaults, sqlName);
	}


	/// <summary>Orders the units by their dependencies, otherwise by their object identifiers.</summary>
	/// <param name="units">Units.</param>
	/// <param name="dependencies">Dependencies: the unit and the unit it depends on.</param>
	/// <returns>Returns the units in the order of creation. A dependency cycle is broken at the unit with the fewest open
	///          dependencies, then the lowest object identifier.</returns>
	private static List<_Unit> _Order(IReadOnlyCollection<_Unit> units, IEnumerable<(long Unit, long DependsOn)> dependencies)
	{
		Dictionary<long, _Unit> byOid = units.ToDictionary(m => m.Oid);
		Dictionary<long, List<long>> dependents = new();
		Dictionary<long, int> open = units.ToDictionary(m => m.Oid, m => 0);

		foreach((long Unit, long DependsOn) i in dependencies.Distinct())
		{
			if((i.Unit == i.DependsOn) || (!byOid.ContainsKey(i.Unit)) || (!byOid.ContainsKey(i.DependsOn))) { continue; }
			if(!dependents.TryGetValue(i.DependsOn, out List<long>? list)) { dependents[i.DependsOn] = list = []; }
			list.Add(i.Unit);
			open[i.Unit]++;
		}

		List<_Unit> rval = new(units.Count);
		SortedSet<long> ready = new(open.Where(m => m.Value == 0).Select(m => m.Key));
		HashSet<long> done = new();
		while(rval.Count < units.Count)
		{
			if(ready.Count == 0) { ready.Add(open.Where(m => !done.Contains(m.Key)).OrderBy(m => m.Value).ThenBy(m => m.Key).First().Key); }

			long oid = ready.Min;
			ready.Remove(oid);
			if(!done.Add(oid)) { continue; }
			rval.Add(byOid[oid]);

			if(!dependents.TryGetValue(oid, out List<long>? list)) { continue; }
			foreach(long i in list)
			{
				if((--open[i] == 0) && (!done.Contains(i))) { ready.Add(i); }
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Collects the units of the items of the options.</summary>
	/// <param name="progress">Progress, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the units by their object identifiers.</returns>
	private async Task<Dictionary<long, _Unit>> _CollectAsync(IProgress<string>? progress, CancellationToken cancellationToken)
	{
		Dictionary<long, _Unit> rval = new();

		async Task _AddAsync(ICatalogItem item)
		{
			cancellationToken.ThrowIfCancellationRequested();
			switch(item)
			{
				case PostgreSqlSchemaItem schema:
					rval.TryAdd(schema.Oid, new(schema, schema.Oid));
					foreach(ICatalogItem i in await schema.GetChildrenAsync(cancellationToken).ConfigureAwait(false)) { await _AddAsync(i); }
					break;
				case CatalogFolder folder:
					if(folder.Parent is not PostgreSqlSchemaItem && folder.Parent is not CatalogFolder) { break; }
					foreach(ICatalogItem i in await folder.GetChildrenAsync(cancellationToken).ConfigureAwait(false)) { await _AddAsync(i); }
					break;
				case PostgreSqlTableItem table:
					rval.TryAdd(table.Oid, new(table, table.Oid) { RelationKind = table.RelationKind });
					if(table._PartitionFolder is CatalogFolder partitions)
					{
						foreach(ICatalogItem i in await partitions.GetChildrenAsync(cancellationToken).ConfigureAwait(false)) { await _AddAsync(i); }
					}
					break;
				case PostgreSqlObjectItem obj:
					if((obj.Kind != CatalogKind.Index) && (obj.Kind != CatalogKind.Trigger)) { rval.TryAdd(obj.Oid, new(obj, obj.Oid)); }
					break;
			}
		}

		foreach(ICatalogItem i in _Options.Items) { await _AddAsync(i).ConfigureAwait(false); }
		if(rval.Count == 0) { return rval; }

		List<object?[]> rows = await _Catalog._QueryAsync("SELECT d.objid::bigint, n.nspname::text, c.relname::text, d.refobjid::bigint, d.deptype::text " +
														  "FROM pg_depend d JOIN pg_class c ON c.oid = d.objid JOIN pg_namespace n ON n.oid = c.relnamespace " +
														  "WHERE d.classid = 'pg_class'::regclass AND d.refclassid = 'pg_class'::regclass AND d.deptype IN ('a', 'i') " +
														  "AND c.relkind = 'S' AND (d.objid = ANY(@o::oid[]) OR d.refobjid = ANY(@o::oid[]))",
														  cancellationToken, ("o", rval.Keys.ToArray())).ConfigureAwait(false);
		foreach(object?[] i in rows)
		{
			long oid = PostgreSqlCatalog._Long(i[0]), owner = PostgreSqlCatalog._Long(i[3]);
			if(PostgreSqlCatalog._String(i[4]) == "i")
			{
				rval.Remove(oid);
				continue;
			}
			if(!rval.ContainsKey(owner)) { continue; }

			if(!rval.ContainsKey(oid))
			{
				string name = PostgreSqlCatalog._Qualify(PostgreSqlCatalog._String(i[1])!, PostgreSqlCatalog._String(i[2])!);
				if(await _Catalog.FindAsync(name, CatalogKind.Sequence, cancellationToken).ConfigureAwait(false) is PostgreSqlObjectItem sequence)
				{
					rval.TryAdd(oid, new(sequence, oid));
				}
			}
			if(rval.TryGetValue(oid, out _Unit? unit)) { unit.OwnerTable = owner; }
		}

		foreach(_Unit i in rval.Values.OrderBy(m => m.Oid))
		{
			progress?.Report("postgresql:export.progress.read".LookUp("Reading $name…", ("name", i.Item.QualifiedName)));
			await _LoadAsync(i, rval, cancellationToken).ConfigureAwait(false);
		}
		return rval;
	}


	/// <summary>Loads the statements of a unit.</summary>
	/// <param name="unit">Unit.</param>
	/// <param name="units">All units.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	private async Task _LoadAsync(_Unit unit, IReadOnlyDictionary<long, _Unit> units, CancellationToken cancellationToken)
	{
		unit.Drop = (((unit.Item is PostgreSqlSchemaItem) || (unit.Item.Kind == PostgreSqlKinds.Extension)) ? null : _GetDrop(unit.Item));

		string definition = (await unit.Item.GetDefinitionAsync(cancellationToken).ConfigureAwait(false) ?? string.Empty);
		foreach(SqlStatement i in PostgreSqlLanguage.Instance.Split(definition))
		{
			if(i.Kind == SqlStatementKind.CLIENT_COMMAND) { continue; }

			string text = i.Text[Math.Min(i.SqlOffset, i.Text.Length)..].Trim();
			if(text.Length == 0) { continue; }

			if(_OwnedByPattern.IsMatch(text))
			{
				if((unit.OwnerTable is long owner) && units.ContainsKey(owner)) { unit.OwnedBy.Add(text); }
			}
			else if(_ForeignKeyPattern.IsMatch(text)) { unit.ForeignKeys.Add(text); }
			else if(_IndexPattern.IsMatch(text)) { unit.Indexes.Add(text); }
			else if(_PolicyPattern.IsMatch(text)) { unit.Policies.Add(text); }
			else if(_TriggerPattern.IsMatch(text) || _RulePattern.IsMatch(text)) { unit.Triggers.Add(text); }
			else if(_CommentPattern.IsMatch(text)) { unit.Comments.Add(text); }
			else if((unit.Item is PostgreSqlSchemaItem schema) && _SchemaPattern.IsMatch(text)) { unit.Create.Add("CREATE SCHEMA IF NOT EXISTS " + PostgreSqlCatalog._Quote(schema.Name)); }
			else if((unit.RelationKind == "m") && _WithDataPattern.IsMatch(text))
			{
				unit.Populated = true;
				unit.Create.Add(_WithDataPattern.Replace(text, "WITH NO DATA"));
			}
			else { unit.Create.Add(text); }
		}

		if(_Options.Structure && _Options.Privileges) { await _LoadPrivilegesAsync(unit, cancellationToken).ConfigureAwait(false); }
	}


	/// <summary>Loads the statements that set the privileges of a unit and of its columns.</summary>
	/// <param name="unit">Unit.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	private async Task _LoadPrivilegesAsync(_Unit unit, CancellationToken cancellationToken)
	{
		if(!PostgreSqlPrivileges.HasPrivileges(unit.Item)) { return; }

		if(await PostgreSqlPrivileges.LoadAsync(unit.Item, cancellationToken).ConfigureAwait(false) is PostgreSqlPrivileges privileges)
		{
			unit.Privileges.AddRange(_GetGrants(privileges, PostgreSqlPrivileges.GetSqlName(unit.Item)));
		}
		if(unit.RelationKind is null) { return; }

		foreach(object?[] i in await _Catalog._QueryAsync("SELECT a.attname::text FROM pg_attribute a WHERE a.attrelid = @o::oid AND a.attnum > 0 AND NOT a.attisdropped " +
														  "AND a.attacl IS NOT NULL ORDER BY a.attnum", cancellationToken, ("o", unit.Oid)).ConfigureAwait(false))
		{
			string column = PostgreSqlCatalog._String(i[0])!;
			if(await PostgreSqlPrivileges.LoadColumnAsync(_Catalog, unit.Oid, column, cancellationToken).ConfigureAwait(false) is PostgreSqlPrivileges c)
			{
				unit.Privileges.AddRange(_GetGrants(c, unit.Item.QualifiedName + " (" + PostgreSqlCatalog._Quote(column) + ")"));
			}
		}
	}


	/// <summary>Reads the dependencies between units.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="units">Units.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the dependencies: the unit and the unit it depends on.</returns>
	/// <remarks>Partitions and tables with inheritance depend on their parents.</remarks>
	private static async Task<List<(long Unit, long DependsOn)>> _ReadDependenciesAsync(DbConnection connection, IReadOnlyDictionary<long, _Unit> units, CancellationToken cancellationToken)
	{
		string sql = ("SELECT DISTINCT a.o::bigint, b.o::bigint FROM pg_depend d " +
					  "CROSS JOIN LATERAL (SELECT " + string.Format(CultureInfo.InvariantCulture, _MAP_OBJECT, "d.classid", "d.objid") + " AS o) a " +
					  "CROSS JOIN LATERAL (SELECT " + string.Format(CultureInfo.InvariantCulture, _MAP_OBJECT, "d.refclassid", "d.refobjid") + " AS o) b " +
					  "WHERE d.deptype = 'n' AND d.objid >= " + _FIRST_NORMAL_OID.ToString(CultureInfo.InvariantCulture) + " " +
					  "AND d.refobjid >= " + _FIRST_NORMAL_OID.ToString(CultureInfo.InvariantCulture) + " AND a.o = ANY(@o::oid[]) AND b.o = ANY(@o::oid[]) " +
					  "UNION SELECT i.inhrelid::bigint, i.inhparent::bigint FROM pg_inherits i WHERE i.inhrelid = ANY(@o::oid[]) AND i.inhparent = ANY(@o::oid[])");

		List<object?[]> rows = await PostgreSqlCatalog._ReadAsync(connection, sql, cancellationToken, ("o", units.Keys.ToArray())).ConfigureAwait(false);
		return rows.Select(m => (PostgreSqlCatalog._Long(m[0]), PostgreSqlCatalog._Long(m[1]))).ToList();
	}


	/// <summary>Writes the rows of a table.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="unit">Table.</param>
	/// <param name="writer">Writer.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of rows.</returns>
	/// <remarks>Without Npgsql, the lines of <c>COPY</c> are built from the text of the values (<c>::text</c>), which is what
	///          <c>COPY … TO STDOUT</c> writes.</remarks>
	private async Task<long> _WriteRowsAsync(DbConnection connection, _Unit unit, TextWriter writer, CancellationToken cancellationToken)
	{
		List<object?[]> columns = await PostgreSqlCatalog._ReadAsync(connection, "SELECT a.attname::text, a.attidentity::text FROM pg_attribute a " +
																				 "WHERE a.attrelid = @o::oid AND a.attnum > 0 AND NOT a.attisdropped AND a.attgenerated = '' ORDER BY a.attnum",
																	 cancellationToken, ("o", unit.Oid)).ConfigureAwait(false);
		if(columns.Count == 0) { return 0; }

		string table = unit.Item.QualifiedName;
		string names = string.Join(", ", columns.Select(m => PostgreSqlCatalog._Quote(PostgreSqlCatalog._String(m[0])!)));
		long rval = 0;

		if((_Options.DataFormat == PostgreSqlDataFormat.COPY) && (connection is NpgsqlConnection npgsql))
		{
			using TextReader re = await npgsql.BeginTextExportAsync("COPY (SELECT " + names + " FROM ONLY " + table + ") TO STDOUT", cancellationToken).ConfigureAwait(false);
			while(await re.ReadLineAsync(cancellationToken).ConfigureAwait(false) is string line)
			{
				if(rval == 0) { await _WriteAsync(writer, "COPY " + table + " (" + names + ") FROM stdin;\n").ConfigureAwait(false); }
				await _WriteAsync(writer, line + "\n").ConfigureAwait(false);
				rval++;
			}
			if(rval > 0) { await _WriteAsync(writer, "\\.\n\n").ConfigureAwait(false); }
			return rval;
		}

		bool copy = (_Options.DataFormat == PostgreSqlDataFormat.COPY);
		bool overriding = columns.Any(m => PostgreSqlCatalog._String(m[1]) == "a");
		string insert = ("INSERT INTO " + table + " (" + names + ")" + (overriding ? " OVERRIDING SYSTEM VALUE" : string.Empty) + " VALUES");
		int perInsert = Math.Max(1, _Options.RowsPerInsert);

		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = ("SELECT " + string.Join(", ", columns.Select(m => PostgreSqlCatalog._Quote(PostgreSqlCatalog._String(m[0])!) + "::text")) + " FROM ONLY " + table);

		await using DbDataReader rd = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		StringBuilder text = new();
		while(await rd.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			text.Clear();
			if(copy)
			{
				if(rval == 0) { text.Append("COPY " + table + " (" + names + ") FROM stdin;\n"); }
				for(int i = 0; i < rd.FieldCount; i++)
				{
					if(i > 0) { text.Append('\t'); }
					_PostgreSqlValues._AppendCopy(text, (rd.IsDBNull(i) ? null : rd.GetString(i)));
				}
				text.Append('\n');
				rval++;
				await _WriteAsync(writer, text.ToString()).ConfigureAwait(false);
				continue;
			}

			text.Append(((rval % perInsert) == 0) ? (insert + "\n    (") : ",\n    (");
			for(int i = 0; i < rd.FieldCount; i++)
			{
				if(i > 0) { text.Append(", "); }
				text.Append(_Literal(rd.IsDBNull(i) ? null : rd.GetString(i)));
			}
			text.Append(')');
			rval++;
			if((rval % perInsert) == 0) { text.Append(";\n"); }

			await _WriteAsync(writer, text.ToString()).ConfigureAwait(false);
		}
		if(copy)
		{
			if(rval > 0) { await _WriteAsync(writer, "\\.\n\n").ConfigureAwait(false); }
			return rval;
		}
		if((rval % perInsert) != 0) { await _WriteAsync(writer, ";\n").ConfigureAwait(false); }
		if(rval > 0) { await _WriteAsync(writer, "\n").ConfigureAwait(false); }

		return rval;
	}


	/// <summary>Reads the statements that set the values of the sequences of the units.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="units">Units.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements; sequences that have never been used are left out.</returns>
	private static async Task<List<string>> _ReadSequenceValuesAsync(DbConnection connection, IReadOnlyList<_Unit> units, CancellationToken cancellationToken)
	{
		List<string> rval = new();

		long[] sequences = units.Where(m => m.Item.Kind == CatalogKind.Sequence).Select(m => m.Oid).ToArray();
		if(sequences.Length > 0)
		{
			Dictionary<long, long> values = (await PostgreSqlCatalog._ReadAsync(connection, "SELECT c.oid::bigint, s.last_value FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace " +
																						"JOIN pg_sequences s ON s.schemaname = n.nspname AND s.sequencename = c.relname " +
																						"WHERE c.oid = ANY(@o::oid[]) AND s.last_value IS NOT NULL", cancellationToken, ("o", sequences)).ConfigureAwait(false))
											 .ToDictionary(m => PostgreSqlCatalog._Long(m[0]), m => PostgreSqlCatalog._Long(m[1]));
			foreach(_Unit i in units)
			{
				if(values.TryGetValue(i.Oid, out long value))
				{
					rval.Add("SELECT pg_catalog.setval(" + PostgreSqlCatalog._Literal(i.Item.QualifiedName) + ", " + value.ToString(CultureInfo.InvariantCulture) + ", true)");
				}
			}
		}

		long[] tables = units.Where(m => m.RelationKind is "r" or "p").Select(m => m.Oid).ToArray();
		if(tables.Length > 0)
		{
			List<object?[]> rows = await PostgreSqlCatalog._ReadAsync(connection, "SELECT d.refobjid::bigint, a.attname::text, s.last_value FROM pg_depend d " +
																				  "JOIN pg_class c ON c.oid = d.objid JOIN pg_namespace n ON n.oid = c.relnamespace " +
																				  "JOIN pg_sequences s ON s.schemaname = n.nspname AND s.sequencename = c.relname " +
																				  "JOIN pg_attribute a ON a.attrelid = d.refobjid AND a.attnum = d.refobjsubid " +
																				  "WHERE d.classid = 'pg_class'::regclass AND d.refclassid = 'pg_class'::regclass AND d.deptype = 'i' " +
																				  "AND d.refobjid = ANY(@o::oid[]) AND s.last_value IS NOT NULL ORDER BY a.attnum",
																	  cancellationToken, ("o", tables)).ConfigureAwait(false);
			foreach(_Unit i in units)
			{
				foreach(object?[] j in rows.Where(m => PostgreSqlCatalog._Long(m[0]) == i.Oid))
				{
					rval.Add("SELECT pg_catalog.setval(pg_catalog.pg_get_serial_sequence(" + PostgreSqlCatalog._Literal(i.Item.QualifiedName) + ", " +
							 PostgreSqlCatalog._Literal(PostgreSqlCatalog._String(j[1])!) + "), " + PostgreSqlCatalog._Long(j[2]).ToString(CultureInfo.InvariantCulture) + ", true)");
				}
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public ICatalog Catalog
	{
		get { return _Catalog; }
	}


	/// <summary>Gets the options.</summary>
	public PostgreSqlExportOptions Options
	{
		get { return _Options; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes the export as an SQL script.</summary>
	/// <param name="writer">Writer; lines end with its <see cref="TextWriter.NewLine"/>.</param>
	/// <param name="progress">Progress that gets a text for each object, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	public async Task WriteScriptAsync(TextWriter writer, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(writer);

		Dictionary<long, _Unit> units = await _CollectAsync(progress, cancellationToken).ConfigureAwait(false);
		bool structure = _Options.Structure;
		string database = (_Catalog.Items.FirstOrDefault()?.Name ?? string.Empty);

		await _Catalog.UseConnectionAsync(async (connection, n) =>
		{
			List<_Unit> order = _Order(units.Values, await _ReadDependenciesAsync(connection, units, n).ConfigureAwait(false));
			order = [.. order.Where(m => m.Item is PostgreSqlSchemaItem), .. order.Where(m => m.Item.Kind == PostgreSqlKinds.Extension),
					 .. order.Where(m => (m.Item is not PostgreSqlSchemaItem) && (m.Item.Kind != PostgreSqlKinds.Extension))];

			await _WriteAsync(writer, "-- " + "postgresql:export.header".LookUp("PostgreSQL export of database $name", ("name", database)) + "\n").ConfigureAwait(false);
			await _WriteAsync(writer, "-- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\n\n").ConfigureAwait(false);
			await _WriteAsync(writer, "SET client_encoding = 'UTF8';\nSET standard_conforming_strings = on;\n" + (structure ? "SET check_function_bodies = false;\n" : string.Empty) + "\n").ConfigureAwait(false);
			if(_Options.Transaction) { await _WriteAsync(writer, "BEGIN;\n\n").ConfigureAwait(false); }

			if(structure)
			{
				if(_Options.Drop)
				{
					await _WriteAsync(writer, order.SelectMany(m => m.ForeignKeys).Select(_GetDropForeignKey).OfType<string>()).ConfigureAwait(false);
					await _WriteAsync(writer, order.AsEnumerable().Reverse().Select(m => m.Drop).OfType<string>()).ConfigureAwait(false);
				}
				foreach(_Unit i in order)
				{
					n.ThrowIfCancellationRequested();
					await _WriteAsync(writer, i.Create).ConfigureAwait(false);
				}
			}

			if(_Options.Data)
			{
				await using DbTransaction transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, n).ConfigureAwait(false);
				await PostgreSqlCatalog._ReadAsync(connection, "SET TRANSACTION READ ONLY", n).ConfigureAwait(false);
				await PostgreSqlCatalog._ReadAsync(connection, "SELECT set_config('DateStyle', 'ISO, YMD', true), set_config('IntervalStyle', 'postgres', true), " +
															   "set_config('extra_float_digits', '3', true), set_config('bytea_output', 'hex', true)", n).ConfigureAwait(false);

				foreach(_Unit i in order.Where(m => m.RelationKind == "r"))
				{
					n.ThrowIfCancellationRequested();
					progress?.Report("postgresql:export.progress".LookUp("Exporting $name…", ("name", i.Item.QualifiedName)));
					await _WriteRowsAsync(connection, i, writer, n).ConfigureAwait(false);
				}
				await _WriteAsync(writer, await _ReadSequenceValuesAsync(connection, order, n).ConfigureAwait(false)).ConfigureAwait(false);

				await transaction.CommitAsync(n).ConfigureAwait(false);
			}

			if(structure)
			{
				await _WriteAsync(writer, order.SelectMany(m => m.OwnedBy)).ConfigureAwait(false);
				await _WriteAsync(writer, order.SelectMany(m => m.ForeignKeys)).ConfigureAwait(false);
			}
			if(_Options.Data) { await _WriteAsync(writer, order.Where(m => m.Populated).Select(m => "REFRESH MATERIALIZED VIEW " + m.Item.QualifiedName)).ConfigureAwait(false); }
			if(structure)
			{
				if(_Options.Indexes) { await _WriteAsync(writer, order.SelectMany(m => m.Indexes)).ConfigureAwait(false); }
				if(_Options.Triggers) { await _WriteAsync(writer, order.SelectMany(m => m.Triggers)).ConfigureAwait(false); }
				if(_Options.Policies) { await _WriteAsync(writer, order.SelectMany(m => m.Policies)).ConfigureAwait(false); }
				if(_Options.Privileges) { await _WriteAsync(writer, order.SelectMany(m => m.Privileges)).ConfigureAwait(false); }
				await _WriteAsync(writer, order.SelectMany(m => m.Comments)).ConfigureAwait(false);
			}

			if(_Options.Transaction) { await _WriteAsync(writer, "COMMIT;\n").ConfigureAwait(false); }
			await writer.FlushAsync(n).ConfigureAwait(false);
		}, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the export as an SQL script.</summary>
	/// <param name="progress">Progress that gets a text for each object, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the script; lines end with <c>\n</c>.</returns>
	public async Task<string> GetScriptAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		using StringWriter rval = new(CultureInfo.InvariantCulture) { NewLine = "\n" };
		await WriteScriptAsync(rval, progress, cancellationToken).ConfigureAwait(false);

		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Unit                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class describes an exported object with its statements.</summary>
	/// <param name="item">Item.</param>
	/// <param name="oid">Object identifier.</param>
	private sealed class _Unit(ICatalogItem item, long oid)
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the item.</summary>
		public ICatalogItem Item
		{
			get;
		} = item;


		/// <summary>Gets the object identifier.</summary>
		public long Oid
		{
			get;
		} = oid;


		/// <summary>Gets or sets the relation kind of <c>pg_class</c>, NULL for objects that are not relations.</summary>
		public string? RelationKind
		{
			get; init;
		}


		/// <summary>Gets or sets the object identifier of the table that owns the sequence, NULL for none.</summary>
		public long? OwnerTable
		{
			get; set;
		}


		/// <summary>Gets or sets if the materialized view has data.</summary>
		public bool Populated
		{
			get; set;
		}


		/// <summary>Gets or sets the DROP statement, NULL for none.</summary>
		public string? Drop
		{
			get; set;
		}


		/// <summary>Gets the statements that create the object.</summary>
		public List<string> Create
		{
			get;
		} = [];


		/// <summary>Gets the statements that set the owner of the sequence.</summary>
		public List<string> OwnedBy
		{
			get;
		} = [];


		/// <summary>Gets the statements that add foreign keys.</summary>
		public List<string> ForeignKeys
		{
			get;
		} = [];


		/// <summary>Gets the statements that create indexes.</summary>
		public List<string> Indexes
		{
			get;
		} = [];


		/// <summary>Gets the statements that create, enable and disable triggers.</summary>
		public List<string> Triggers
		{
			get;
		} = [];


		/// <summary>Gets the statements that enable row level security and create policies, with their comments.</summary>
		public List<string> Policies
		{
			get;
		} = [];


		/// <summary>Gets the statements that set the privileges of the object and of its columns.</summary>
		public List<string> Privileges
		{
			get;
		} = [];


		/// <summary>Gets the statements that set comments.</summary>
		public List<string> Comments
		{
			get;
		} = [];
	}
}
