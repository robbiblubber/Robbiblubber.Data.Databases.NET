namespace Robbiblubber.Data.Databases.Oracle;

using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class describes an Oracle table, for the table editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new table. An existing
///          table is changed with <c>ALTER TABLE</c>, one statement per change, because DDL commits at once: changed and
///          removed constraints are dropped first, then columns are dropped, renamed and changed, new columns and constraints
///          are added, constraints are enabled or disabled, comments are set, and the table is renamed last.</para>
///          <para>Oracle cannot reorder columns: new columns are added at the end. Stored and virtual columns cannot be
///          converted into each other, and an existing column cannot become an identity column.</para>
///          <para>Partitioned, index-organized, clustered, nested, external and object tables are read-only
///          (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed class OracleTableDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of the conditions of NOT NULL constraints that Oracle names itself.</summary>
	private static readonly Regex _NotNull = new("^\"[^\"]+\" IS NOT NULL$", RegexOptions.CultureInvariant);

	/// <summary>Pattern of white space in data types.</summary>
	private static readonly Regex _Space = new("\\s+", RegexOptions.CultureInvariant);

	/// <summary>Prefix of defaults that also apply to NULL.</summary>
	private const string _ON_NULL = "ON NULL ";

	/// <summary>Pattern of defaults that also apply to NULL.</summary>
	private static readonly Regex _OnNull = new("^\\s*ON\\s+NULL\\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">Owner as the data dictionary stores it.</param>
	/// <param name="name">Name as the data dictionary stores it.</param>
	public OracleTableDefinition(string owner, string name)
	{
		Owner = owner;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the owner.</summary>
	public string Owner
	{
		get;
	}


	/// <summary>Gets or sets the name as the data dictionary stores it.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the tablespace, NULL for the default; it is only used for new tables.</summary>
	public string? Tablespace
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets the columns in their order.</summary>
	public List<OracleColumnDefinition> Columns
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the primary key, NULL for none.</summary>
	public OraclePrimaryKey? PrimaryKey
	{
		get; set;
	}


	/// <summary>Gets the UNIQUE constraints.</summary>
	public List<OracleUniqueConstraint> Uniques
	{
		get; private set;
	} = [];


	/// <summary>Gets the CHECK constraints; NOT NULL constraints that Oracle names itself are left out.</summary>
	public List<OracleCheckConstraint> Checks
	{
		get; private set;
	} = [];


	/// <summary>Gets the foreign keys.</summary>
	public List<OracleForeignKey> ForeignKeys
	{
		get; private set;
	} = [];


	/// <summary>Gets all constraints: the primary key, the UNIQUE and CHECK constraints and the foreign keys.</summary>
	public IEnumerable<OracleTableConstraint> Constraints
	{
		get
		{
			if(PrimaryKey is not null) { yield return PrimaryKey; }
			foreach(OracleUniqueConstraint i in Uniques) { yield return i; }
			foreach(OracleCheckConstraint i in Checks) { yield return i; }
			foreach(OracleForeignKey i in ForeignKeys) { yield return i; }
		}
	}


	/// <summary>Gets why the table can only be viewed, NULL if it can be changed.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return _OracleDefinitions._Qualify(Owner, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a table from the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such table.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<OracleTableDefinition?> LoadAsync(ICatalog catalog, string owner, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not OracleCatalog c) { throw new ArgumentException("The catalog is no Oracle catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(owner);
		ArgumentNullException.ThrowIfNull(name);

		List<object?[]> rows = await c._QueryAsync("SELECT t.tablespace_name, t.partitioned, t.iot_type, t.cluster_name, t.nested, " +
												   "(SELECT COUNT(*) FROM all_external_tables x WHERE x.owner = t.owner AND x.table_name = t.table_name), " +
												   "(SELECT m.comments FROM all_tab_comments m WHERE m.owner = t.owner AND m.table_name = t.table_name) " +
												   "FROM all_tables t WHERE t.owner = :o AND t.table_name = :n",
												   cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false);
		bool objectTable = false;
		if(rows.Count == 0)
		{
			rows = await c._QueryAsync("SELECT tablespace_name FROM all_object_tables WHERE owner = :o AND table_name = :n", cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false);
			if(rows.Count == 0) { return null; }
			objectTable = true;
		}

		object?[] row = rows[0];
		OracleTableDefinition rval = new(owner, name) { Tablespace = OracleCatalog._String(row[0]) };
		if(objectTable)
		{
			rval.ReadOnlyReason = "oracle:table.readonly.object".LookUp("The table is an object table; change it in the SQL window.");
			return rval;
		}
		rval.Comment = OracleCatalog._NullIfEmpty(OracleCatalog._String(row[6]));

		if(OracleCatalog._Bool(row[1])) { rval.ReadOnlyReason = "oracle:table.readonly.partitioned".LookUp("The table is partitioned; change it in the SQL window."); }
		else if(OracleCatalog._String(row[2]) is not null) { rval.ReadOnlyReason = "oracle:table.readonly.iot".LookUp("The table is index-organized; change it in the SQL window."); }
		else if(OracleCatalog._String(row[3]) is not null) { rval.ReadOnlyReason = "oracle:table.readonly.cluster".LookUp("The table is part of a cluster; change it in the SQL window."); }
		else if(OracleCatalog._Bool(row[4])) { rval.ReadOnlyReason = "oracle:table.readonly.nested".LookUp("The table is a nested table; change it in the SQL window."); }
		else if((OracleCatalog._Long(row[5]) ?? 0) > 0) { rval.ReadOnlyReason = "oracle:table.readonly.external".LookUp("The table is an external table; change it in the SQL window."); }

		await _LoadColumnsAsync(c, rval, cancellationToken).ConfigureAwait(false);
		await _LoadConstraintsAsync(c, rval, cancellationToken).ConfigureAwait(false);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition; columns and constraints are copied as well.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleTableDefinition Clone()
	{
		OracleTableDefinition rval = (OracleTableDefinition) MemberwiseClone();
		rval.Columns = Columns.Select(m => m.Clone()).ToList();
		rval.PrimaryKey = (OraclePrimaryKey?) PrimaryKey?.Clone();
		rval.Uniques = Uniques.Select(m => (OracleUniqueConstraint) m.Clone()).ToList();
		rval.Checks = Checks.Select(m => (OracleCheckConstraint) m.Clone()).ToList();
		rval.ForeignKeys = ForeignKeys.Select(m => (OracleForeignKey) m.Clone()).ToList();
		return rval;
	}


	/// <summary>Renames a column, also in the primary key, the UNIQUE constraints and the foreign keys.</summary>
	/// <param name="column">Column.</param>
	/// <param name="name">New name as the data dictionary stores it.</param>
	/// <remarks>Conditions of CHECK constraints are not changed.</remarks>
	public void RenameColumn(OracleColumnDefinition column, string name)
	{
		string old = column.Name;
		column.Name = name;

		static void _Rename(List<string> list, string from, string to)
		{
			for(int i = 0; i < list.Count; i++) { if(list[i] == from) { list[i] = to; } }
		}

		if(PrimaryKey is not null) { _Rename(PrimaryKey.Columns, old, name); }
		foreach(OracleUniqueConstraint i in Uniques) { _Rename(i.Columns, old, name); }
		foreach(OracleForeignKey i in ForeignKeys)
		{
			_Rename(i.Columns, old, name);
			if(i.Table.Trim() == QualifiedName) { _Rename(i.ReferencedColumns, old, name); }
		}
	}


	/// <summary>Makes the columns and constraints refer to a definition that has been read again after a change that has only
	///          partly been applied.</summary>
	/// <param name="original">Definition read again from the database.</param>
	/// <remarks>New columns that exist in the database by now get their position; constraints that have been renamed or added
	///          by now get their name in the database. So the next statements only make the changes that are still missing.</remarks>
	public void Rebase(OracleTableDefinition original)
	{
		ArgumentNullException.ThrowIfNull(original);

		foreach(OracleColumnDefinition i in Columns.Where(m => !m.IsExisting))
		{
			if(original.Columns.FirstOrDefault(m => (m.Name == i.Name) && (!Columns.Any(n => n._Number == m._Number))) is OracleColumnDefinition c) { i._Number = c._Number; }
		}

		List<OracleTableConstraint> constraints = Constraints.ToList();
		foreach(OracleTableConstraint i in constraints)
		{
			if(i.IsExisting && original.Constraints.Any(m => m.OriginalName == i.OriginalName)) { continue; }

			OracleTableConstraint? match = original.Constraints.FirstOrDefault(m => (m.GetType() == i.GetType()) && (!constraints.Any(n => n.OriginalName == m.OriginalName)) &&
																					 (((i.Name is not null) && (m.OriginalName == i.Name)) || ((i.Name is null) && (m._GetBody(n => n) == i._GetBody(n => n)))));
			i.OriginalName = match?.OriginalName;
		}
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new table.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(OracleTableDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!_OracleDefinitions._IsValidName(Name)) { return _OracleDefinitions._Error("table", "name", "The table needs a name of at most 128 bytes, without double quotes."); }
		if((original is null) && (Tablespace is not null) && (!_OracleDefinitions._IsValidName(Tablespace))) { return _OracleDefinitions._Error("table", "tablespace", "The tablespace is not valid."); }
		if(Columns.Count == 0) { return _OracleDefinitions._Error("table", "columns", "The table needs at least one column."); }

		HashSet<string> names = new(StringComparer.Ordinal);
		foreach(OracleColumnDefinition i in Columns)
		{
			if(!_OracleDefinitions._IsValidName(i.Name)) { return _OracleDefinitions._Error("table", "columnname", "Every column needs a name of at most 128 bytes, without double quotes."); }
			if(!names.Add(i.Name)) { return _OracleDefinitions._Error("table", "columnduplicate", "The column $name exists more than once.", ("name", i.Name)); }
			if((i.Expression is null) && (i.Type.Trim().Length == 0)) { return _OracleDefinitions._Error("table", "columntype", "The column $name needs a data type.", ("name", i.Name)); }
			if((i.Expression is not null) && (i.Expression.Trim().Length == 0)) { return _OracleDefinitions._Error("table", "expression", "The virtual column $name needs an expression.", ("name", i.Name)); }
			if((i.Identity is not null) && ((i.Default is not null) || (i.Expression is not null)))
			{
				return _OracleDefinitions._Error("table", "identity", "The identity column $name cannot have a default or an expression.", ("name", i.Name));
			}
			if((i.Expression is not null) && (i.Default is not null)) { return _OracleDefinitions._Error("table", "virtualdefault", "The virtual column $name cannot have a default.", ("name", i.Name)); }
		}

		if(original is not null)
		{
			int last = 0;
			foreach(OracleColumnDefinition i in Columns)
			{
				if(!i.IsExisting) { last = int.MaxValue; continue; }
				if(i._Number < last) { return _OracleDefinitions._Error("table", "order", "Oracle cannot change the order of columns; new columns are added at the end."); }
				last = i._Number;

				if(original.Columns.FirstOrDefault(m => m._Number == i._Number) is not OracleColumnDefinition o) { continue; }
				if((i.Expression is null) != (o.Expression is null))
				{
					return _OracleDefinitions._Error("table", "virtual", "The column $name cannot be converted between stored and virtual.", ("name", i.Name));
				}
				if((i.Identity is not null) && (o.Identity is null))
				{
					return _OracleDefinitions._Error("table", "identitynew", "The existing column $name cannot become an identity column.", ("name", i.Name));
				}
			}
		}

		HashSet<string> constraints = new(StringComparer.Ordinal);
		foreach(OracleTableConstraint i in Constraints)
		{
			if(i.Name is not null)
			{
				if(!_OracleDefinitions._IsValidName(i.Name)) { return _OracleDefinitions._Error("table", "constraintname", "The constraint name $name is not valid.", ("name", i.Name)); }
				if(!constraints.Add(i.Name)) { return _OracleDefinitions._Error("table", "constraintduplicate", "The constraint name $name exists more than once.", ("name", i.Name)); }
			}

			List<string> columns = i switch { OraclePrimaryKey p => p.Columns, OracleUniqueConstraint u => u.Columns, OracleForeignKey f => f.Columns, _ => [] };
			if((i is not OracleCheckConstraint) && (columns.Count == 0)) { return _OracleDefinitions._Error("table", "constraintcolumns", "Every key needs at least one column."); }
			if(columns.FirstOrDefault(m => !names.Contains(m)) is string missing)
			{
				return _OracleDefinitions._Error("table", "constraintcolumn", "A constraint refers to the column $name, which does not exist.", ("name", missing));
			}
			if(columns.Distinct(StringComparer.Ordinal).Count() != columns.Count) { return _OracleDefinitions._Error("table", "constraintrepeat", "A key contains a column more than once."); }

			if((i is OracleCheckConstraint k) && (k.Expression.Trim().Length == 0)) { return _OracleDefinitions._Error("table", "check", "Every CHECK constraint needs a condition."); }
			if(i is OracleForeignKey f2)
			{
				if(f2.Table.Trim().Length == 0) { return _OracleDefinitions._Error("table", "reference", "Every foreign key needs a referenced table."); }
				if((f2.ReferencedColumns.Count > 0) && (f2.ReferencedColumns.Count != f2.Columns.Count))
				{
					return _OracleDefinitions._Error("table", "referencecount", "A foreign key needs as many referenced columns as columns.");
				}
			}
		}
		return null;
	}


	/// <summary>Gets the statements that create the table or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new table.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks>All changes of an existing table use its original name; the table is renamed last.</remarks>
	public IReadOnlyList<string> GetStatements(OracleTableDefinition? original)
	{
		List<string> rval = [];
		if(original is null)
		{
			List<string> items = Columns.Select(m => m.ToSql()).ToList();
			items.AddRange(Constraints.Select(m => m.ToSql()));
			rval.Add("CREATE TABLE " + QualifiedName + "\n(\n    " + string.Join(",\n    ", items) + "\n)" +
					 ((Tablespace is null) ? string.Empty : ("\nTABLESPACE " + _OracleDefinitions._Quote(Tablespace))));

			if(Comment is not null) { rval.Add(_OracleDefinitions._Comment("TABLE " + QualifiedName, Comment)); }
			foreach(OracleColumnDefinition i in Columns.Where(m => m.Comment is not null))
			{
				rval.Add(_OracleDefinitions._Comment("COLUMN " + QualifiedName + "." + _OracleDefinitions._Quote(i.Name), i.Comment));
			}
			return rval;
		}

		string table = "ALTER TABLE " + original.QualifiedName + " ";
		string qualified = original.QualifiedName;

		// map original column names to the current names
		Dictionary<string, string> map = new(StringComparer.Ordinal);
		foreach(OracleColumnDefinition i in original.Columns)
		{
			if(Columns.FirstOrDefault(m => m._Number == i._Number) is OracleColumnDefinition current) { map[i.Name] = current.Name; }
		}
		IEnumerable<string> _Map(IEnumerable<string> columns) => columns.Select(m => map.TryGetValue(m, out string? n) ? n : m);

		// constraints: matched by their original name
		List<OracleTableConstraint> constraints = Constraints.ToList();
		List<OracleTableConstraint> drops = [], adds = [];
		List<(OracleTableConstraint Current, OracleTableConstraint Original)> kept = [];
		foreach(OracleTableConstraint i in original.Constraints)
		{
			OracleTableConstraint? current = constraints.FirstOrDefault(m => m.OriginalName == i.OriginalName);
			if((current is null) || (current.GetType() != i.GetType()) || (current._GetBody(m => m) != i._GetBody(_Map)) || (current._Deferrable != i._Deferrable)) { drops.Add(i); }
			else { kept.Add((current, i)); }
		}
		adds.AddRange(constraints.Where(m => !kept.Any(n => ReferenceEquals(n.Current, m))));

		// 1. drop constraints: foreign keys first, the primary key last
		foreach(OracleTableConstraint i in drops.OrderBy(_DropOrder)) { rval.Add(table + "DROP CONSTRAINT " + _OracleDefinitions._Quote(i.OriginalName!)); }

		// 2. drop columns
		List<OracleColumnDefinition> removed = original.Columns.Where(m => !Columns.Any(n => n._Number == m._Number)).ToList();
		if(removed.Count > 0) { rval.Add(table + "DROP (" + string.Join(", ", removed.Select(m => _OracleDefinitions._Quote(m.Name))) + ")"); }

		// 3. rename columns
		List<(OracleColumnDefinition Current, OracleColumnDefinition Original)> columns = [];
		foreach(OracleColumnDefinition i in Columns.Where(m => m.IsExisting))
		{
			if(original.Columns.FirstOrDefault(m => m._Number == i._Number) is OracleColumnDefinition o) { columns.Add((i, o)); }
		}
		foreach((OracleColumnDefinition current, OracleColumnDefinition o) in columns.Where(m => m.Current.Name != m.Original.Name))
		{
			rval.Add(table + "RENAME COLUMN " + _OracleDefinitions._Quote(o.Name) + " TO " + _OracleDefinitions._Quote(current.Name));
		}

		// 4. rename constraints
		foreach((OracleTableConstraint current, OracleTableConstraint o) in kept)
		{
			if((current.Name is not null) && (current.Name != o.OriginalName))
			{
				rval.Add(table + "RENAME CONSTRAINT " + _OracleDefinitions._Quote(o.OriginalName!) + " TO " + _OracleDefinitions._Quote(current.Name));
			}
		}

		// 5. change columns
		foreach((OracleColumnDefinition current, OracleColumnDefinition o) in columns) { rval.AddRange(_Modify(table, current, o)); }

		// 6. add columns
		List<OracleColumnDefinition> added = Columns.Where(m => !m.IsExisting).ToList();
		if(added.Count > 0) { rval.Add(table + "ADD (" + string.Join(", ", added.Select(m => m.ToSql())) + ")"); }

		// 7. add constraints: the primary key first, foreign keys last
		foreach(OracleTableConstraint i in adds.OrderBy(m => -_DropOrder(m))) { rval.Add(table + "ADD " + i.ToSql()); }

		// 8. enable or disable constraints
		foreach((OracleTableConstraint current, OracleTableConstraint o) in kept.Where(m => m.Current.Enabled != m.Original.Enabled))
		{
			rval.Add(table + (current.Enabled ? "ENABLE" : "DISABLE") + " CONSTRAINT " + _OracleDefinitions._Quote(current.Name ?? o.OriginalName!));
		}

		// 9. comments
		if(Comment != original.Comment) { rval.Add(_OracleDefinitions._Comment("TABLE " + qualified, Comment)); }
		foreach(OracleColumnDefinition i in Columns)
		{
			string? old = columns.FirstOrDefault(m => ReferenceEquals(m.Current, i)).Original?.Comment;
			if(i.Comment != old) { rval.Add(_OracleDefinitions._Comment("COLUMN " + qualified + "." + _OracleDefinitions._Quote(i.Name), i.Comment)); }
		}

		// 10. rename the table
		if(Name != original.Name) { rval.Add(table + "RENAME TO " + _OracleDefinitions._Quote(Name)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the columns.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="table">Table.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	private static async Task _LoadColumnsAsync(OracleCatalog catalog, OracleTableDefinition table, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT c.column_id, c.column_name, c.data_type, c.data_type_owner, c.data_length, c.data_precision, c.data_scale, c.char_length, " +
														 "c.char_used, c.nullable, c.data_default, c.virtual_column, c.identity_column, i.generation_type, c.default_on_null, m.comments " +
														 "FROM all_tab_cols c " +
														 "LEFT JOIN all_tab_identity_cols i ON i.owner = c.owner AND i.table_name = c.table_name AND i.column_name = c.column_name " +
														 "LEFT JOIN all_col_comments m ON m.owner = c.owner AND m.table_name = c.table_name AND m.column_name = c.column_name " +
														 "WHERE c.owner = :o AND c.table_name = :t AND c.hidden_column = 'NO' ORDER BY c.column_id",
														 cancellationToken, ("o", table.Owner), ("t", table.Name)).ConfigureAwait(false);
		foreach(object?[] i in rows)
		{
			string type = OracleTableItem._FormatType(OracleCatalog._String(i[2]) ?? string.Empty, OracleCatalog._String(i[3]), OracleCatalog._Long(i[4]), OracleCatalog._Long(i[5]),
													  OracleCatalog._Long(i[6]), OracleCatalog._Long(i[7]), OracleCatalog._String(i[8]));
			bool identity = OracleCatalog._Bool(i[12]), onNull = OracleCatalog._Bool(i[14]);
			string? @default = OracleCatalog._NullIfEmpty(OracleCatalog._String(i[10]));
			if((@default is not null) && @default.Equals("NULL", StringComparison.OrdinalIgnoreCase)) { @default = null; }

			OracleColumnDefinition column = new(OracleCatalog._String(i[1])!, type)
			{
				_Number = (int) (OracleCatalog._Long(i[0]) ?? 0),
				NotNull = (OracleCatalog._String(i[9]) == "N"),
				Comment = OracleCatalog._NullIfEmpty(OracleCatalog._String(i[15]))
			};
			if(identity)
			{
				column.Identity = ((OracleCatalog._String(i[13]) == OracleColumnDefinition.ALWAYS) ? OracleColumnDefinition.ALWAYS :
								   (onNull ? OracleColumnDefinition.BY_DEFAULT_ON_NULL : OracleColumnDefinition.BY_DEFAULT));
			}
			else if(OracleCatalog._Bool(i[11])) { column.Expression = (@default ?? string.Empty); }
			else if(@default is not null) { column.Default = (onNull ? (_ON_NULL + @default) : @default); }
			table.Columns.Add(column);
		}
	}


	/// <summary>Reads the constraints.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="table">Table.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	private static async Task _LoadConstraintsAsync(OracleCatalog catalog, OracleTableDefinition table, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT k.constraint_name, k.constraint_type, k.status, k.deferrable, k.deferred, k.generated, k.search_condition_vc, " +
														 "k.delete_rule, r.owner, r.table_name FROM all_constraints k " +
														 "LEFT JOIN all_constraints r ON r.owner = k.r_owner AND r.constraint_name = k.r_constraint_name " +
														 "WHERE k.owner = :o AND k.table_name = :t AND k.constraint_type IN ('P', 'U', 'R', 'C') ORDER BY k.constraint_name",
														 cancellationToken, ("o", table.Owner), ("t", table.Name)).ConfigureAwait(false);
		List<object?[]> columns = await catalog._QueryAsync("SELECT cc.constraint_name, cc.column_name, rc.column_name FROM all_cons_columns cc " +
															"JOIN all_constraints k ON k.owner = cc.owner AND k.constraint_name = cc.constraint_name " +
															"LEFT JOIN all_cons_columns rc ON rc.owner = k.r_owner AND rc.constraint_name = k.r_constraint_name AND rc.position = cc.position " +
															"WHERE cc.owner = :o AND cc.table_name = :t ORDER BY cc.constraint_name, cc.position",
															cancellationToken, ("o", table.Owner), ("t", table.Name)).ConfigureAwait(false);
		foreach(object?[] i in rows)
		{
			string name = OracleCatalog._String(i[0])!, condition = (OracleCatalog._String(i[6]) ?? string.Empty).Trim();
			bool generated = (OracleCatalog._String(i[5]) == "GENERATED NAME");
			List<object?[]> own = columns.Where(m => OracleCatalog._String(m[0]) == name).ToList();
			List<string> names = own.Select(m => OracleCatalog._String(m[1]) ?? string.Empty).ToList();

			OracleTableConstraint constraint;
			switch(OracleCatalog._String(i[1]))
			{
				case "P": constraint = table.PrimaryKey = new OraclePrimaryKey(names); break;
				case "U": table.Uniques.Add((OracleUniqueConstraint) (constraint = new OracleUniqueConstraint(names))); break;
				case "R":
					OracleForeignKey fk = new(names, catalog._Qualify(OracleCatalog._String(i[8]) ?? table.Owner, OracleCatalog._String(i[9]) ?? string.Empty),
											  own.Select(m => OracleCatalog._String(m[2]) ?? string.Empty))
					{
						OnDelete = ((OracleCatalog._String(i[7]) is string rule && (rule is OracleForeignKey.CASCADE or OracleForeignKey.SET_NULL)) ? rule : null)
					};
					table.ForeignKeys.Add(fk);
					constraint = fk;
					break;
				default:
					if(generated && _NotNull.IsMatch(condition)) { continue; }
					table.Checks.Add((OracleCheckConstraint) (constraint = new OracleCheckConstraint(condition)));
					break;
			}

			constraint.Name = (generated ? null : name);
			constraint.OriginalName = name;
			constraint.Enabled = (OracleCatalog._String(i[2]) == "ENABLED");
			if(OracleCatalog._String(i[3]) == "DEFERRABLE") { constraint._Deferrable = ((OracleCatalog._String(i[4]) == "DEFERRED") ? "DEFERRABLE INITIALLY DEFERRED" : "DEFERRABLE"); }
		}
	}


	/// <summary>Gets the order in which constraints are dropped.</summary>
	/// <param name="constraint">Constraint.</param>
	/// <returns>Returns 0 for foreign keys, 1 for CHECK, 2 for UNIQUE constraints and 3 for the primary key.</returns>
	private static int _DropOrder(OracleTableConstraint constraint)
	{
		return constraint switch { OracleForeignKey => 0, OracleCheckConstraint => 1, OracleUniqueConstraint => 2, _ => 3 };
	}


	/// <summary>Normalizes a data type for comparisons.</summary>
	/// <param name="type">Data type.</param>
	/// <returns>Returns the data type in upper case, with single spaces and without spaces around parentheses and commas.</returns>
	private static string _NormalizeType(string type)
	{
		string rval = _Space.Replace(type.Trim().ToUpperInvariant(), " ");
		foreach(string i in new[] { "(", ")", "," }) { rval = rval.Replace(" " + i, i).Replace(i + " ", i); }
		return rval;
	}


	/// <summary>Gets if a column is NOT NULL, including identity columns and defaults <c>ON NULL</c>.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns TRUE if the column does not take NULL, otherwise returns FALSE.</returns>
	private static bool _IsNotNull(OracleColumnDefinition column)
	{
		return (column.NotNull || (column.Identity is not null) || _IsOnNull(column.Default));
	}


	/// <summary>Gets if a default also applies to NULL.</summary>
	/// <param name="default">Default, NULL for none.</param>
	/// <returns>Returns TRUE if the default starts with <c>ON NULL</c>, otherwise returns FALSE.</returns>
	private static bool _IsOnNull(string? @default)
	{
		return ((@default is not null) && _OnNull.IsMatch(@default));
	}


	/// <summary>Gets the statements that change a column.</summary>
	/// <param name="table">Beginning of the statements: <c>ALTER TABLE name </c>.</param>
	/// <param name="column">Column.</param>
	/// <param name="original">Column in the database.</param>
	/// <returns>Returns the statements.</returns>
	private static IEnumerable<string> _Modify(string table, OracleColumnDefinition column, OracleColumnDefinition original)
	{
		string name = _OracleDefinitions._Quote(column.Name);

		if((original.Identity is not null) && (column.Identity is null)) { yield return (table + "MODIFY " + name + " DROP IDENTITY"); }
		else if((column.Identity is not null) && (column.Identity != original.Identity)) { yield return (table + "MODIFY (" + name + " GENERATED " + column.Identity + " AS IDENTITY)"); }

		string clause = string.Empty;
		bool typeChanged = ((column.Type.Trim().Length > 0) && (_NormalizeType(column.Type) != _NormalizeType(original.Type)));
		if(typeChanged) { clause += (" " + column.Type.Trim()); }

		if(column.Expression is not null)
		{
			if(typeChanged || (column.Expression.Trim() != (original.Expression ?? string.Empty).Trim())) { clause += (" AS (" + column.Expression.Trim() + ")"); }
		}
		bool oldNotNull = (((original.Identity is not null) && (column.Identity is null)) ? original.NotNull : _IsNotNull(original));
		if((column.Expression is null) && (column.Identity is null) && ((column.Default?.Trim()) != (original.Default?.Trim())))
		{
			clause += (" DEFAULT " + (column.Default?.Trim() ?? "NULL"));
			if(_IsOnNull(original.Default) && (!_IsOnNull(column.Default)))
			{
				// Oracle removes NOT NULL with the default ON NULL; it cannot be set again in the same clause (ORA-01442)
				yield return (table + "MODIFY (" + name + clause + ")");
				clause = string.Empty;
				oldNotNull = false;
			}
		}

		bool notNull = _IsNotNull(column);
		if((notNull != oldNotNull) && (column.Identity is null)) { clause += (notNull ? " NOT NULL" : " NULL"); }

		if(clause.Length > 0) { yield return (table + "MODIFY (" + name + clause + ")"); }
	}
}



/// <summary>This class describes the primary key of an <see cref="OracleTableDefinition"/>.</summary>
public sealed class OraclePrimaryKey: OracleTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns as the data dictionary stores them.</param>
	/// <param name="name">Name, NULL to let Oracle choose one.</param>
	public OraclePrimaryKey(IEnumerable<string> columns, string? name = null): base(name)
	{
		Columns = columns.ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the columns as the data dictionary stores them.</summary>
	public List<string> Columns
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] OracleTableConstraint                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns)
	{
		return ("PRIMARY KEY " + _Columns(columns(Columns)));
	}


	/// <inheritdoc/>
	public override OracleTableConstraint Clone()
	{
		OraclePrimaryKey rval = (OraclePrimaryKey) MemberwiseClone();
		rval.Columns = [.. Columns];
		return rval;
	}
}
