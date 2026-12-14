namespace Robbiblubber.Data.Databases.H2;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class describes the structure of an H2 table, for the table editor: columns, primary key, UNIQUE and CHECK
///          constraints, foreign keys and comments.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new table.
///          <see cref="GetStatements"/> compares it with the definition in the database and returns the statements that make the
///          changes: <c>CREATE TABLE</c> for a new table, otherwise <c>ALTER TABLE</c> statements that rename, add, drop and change
///          columns and constraints, so the rows stay. Columns are recognized by their position when the table was read,
///          constraints by their name in the database.</para>
///          <para>New columns can be added at any position (<c>BEFORE</c>, <c>AFTER</c>, <c>FIRST</c>); existing columns keep their
///          order. The columns of the primary key and identity columns are always NOT NULL.</para>
///          <para>H2 commits each DDL statement: if a statement fails, the statements before it stay executed.</para>
///          <para>Tables that are no base tables (for example linked tables) are read-only (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed class H2TableDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Indentation of the CREATE statement.</summary>
	private const string _INDENT = "    ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Storage type of tables whose rows are kept in the database file and cached in memory (the default).</summary>
	public const string CACHED = "CACHED";

	/// <summary>Storage type of tables whose rows are all kept in memory.</summary>
	public const string MEMORY = "MEMORY";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public H2TableDefinition(string schema, string name)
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


	/// <summary>Gets or sets the storage type: <see cref="CACHED"/> or <see cref="MEMORY"/>; it is set when the table is
	///          created.</summary>
	public string StorageType
	{
		get; set;
	} = CACHED;


	/// <summary>Gets the columns in their order.</summary>
	public List<H2ColumnDefinition> Columns
	{
		get; private set;
	} = [];


	/// <summary>Gets the columns of the primary key, unquoted; empty for none.</summary>
	public List<string> PrimaryKey
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the name of the primary key, NULL or empty to let H2 choose one.</summary>
	public string? PrimaryKeyName
	{
		get; set;
	}


	/// <summary>Gets the UNIQUE constraints.</summary>
	public List<H2UniqueConstraint> Uniques
	{
		get; private set;
	} = [];


	/// <summary>Gets the CHECK constraints.</summary>
	public List<H2CheckConstraint> Checks
	{
		get; private set;
	} = [];


	/// <summary>Gets the foreign keys.</summary>
	public List<H2ForeignKey> ForeignKeys
	{
		get; private set;
	} = [];


	/// <summary>Gets why the table cannot be changed, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name, quoted where needed.</summary>
	public string QualifiedName
	{
		get { return (_Quote(Schema) + "." + _Quote(Name)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name of the primary key in the database, NULL for none.</summary>
	internal string? _OriginalPrimaryKeyName
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a table.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the table does not exist.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is not the catalog of an H2 connection.</exception>
	public static async Task<H2TableDefinition?> LoadAsync(ICatalog catalog, string schema, string name, CancellationToken cancellationToken = default)
	{
		H2Catalog c = ((catalog as H2Catalog) ?? throw new ArgumentException("The catalog is no H2 catalog.", nameof(catalog)));
		string where = $"TABLE_SCHEMA = {H2Catalog._Literal(schema)} AND TABLE_NAME = {H2Catalog._Literal(name)}";

		List<_H2Row> tables = await c._QueryAsync("SELECT TABLE_TYPE, STORAGE_TYPE, REMARKS FROM INFORMATION_SCHEMA.TABLES WHERE " + where, cancellationToken)
									 .ConfigureAwait(false);
		if(tables.Count == 0) { return null; }

		H2TableDefinition rval = new(schema, name) { Comment = tables[0]._Text("REMARKS"), StorageType = ((tables[0]._Text("STORAGE_TYPE") == MEMORY) ? MEMORY : CACHED) };
		string type = (tables[0]._Text("TABLE_TYPE") ?? string.Empty);
		if(type != "BASE TABLE") { rval.ReadOnlyReason = _Error("readonly", "The table $name is no base table ($type) and cannot be changed here.", name, type); }

		List<_H2Row> columns = await c._QueryAsync("SELECT COLUMN_NAME, DATA_TYPE_SQL(TABLE_SCHEMA, TABLE_NAME, 'TABLE', DTD_IDENTIFIER) AS TYPE_SQL, " +
												   "DOMAIN_SCHEMA, DOMAIN_NAME, IS_NULLABLE, COLUMN_DEFAULT, IS_IDENTITY, IDENTITY_GENERATION, GENERATION_EXPRESSION, " +
												   "COLUMN_ON_UPDATE, IS_VISIBLE, REMARKS FROM INFORMATION_SCHEMA.COLUMNS WHERE " + where + " ORDER BY ORDINAL_POSITION",
												   cancellationToken).ConfigureAwait(false);
		foreach(_H2Row i in columns)
		{
			string? domain = i._Text("DOMAIN_NAME");
			string? domainSchema = i._Text("DOMAIN_SCHEMA");
			string dataType = ((domain is null) ? (i._Text("TYPE_SQL") ?? string.Empty)
												: ((domainSchema is null) || (domainSchema == schema)) ? _Quote(domain) : (_Quote(domainSchema) + "." + _Quote(domain)));
			H2Identity identity = ((!i._Bool("IS_IDENTITY")) ? H2Identity.NONE : (i._Text("IDENTITY_GENERATION") == "ALWAYS") ? H2Identity.ALWAYS : H2Identity.BY_DEFAULT);
			rval.Columns.Add(new H2ColumnDefinition((i._Text("COLUMN_NAME") ?? string.Empty), dataType)
			{
				_Number = (rval.Columns.Count + 1),
				IsNotNull = (i._Text("IS_NULLABLE") == "NO"),
				Default = ((identity == H2Identity.NONE) ? i._Text("COLUMN_DEFAULT") : null),
				Identity = identity,
				Generated = i._Text("GENERATION_EXPRESSION"),
				OnUpdate = i._Text("COLUMN_ON_UPDATE"),
				IsInvisible = (!i._Bool("IS_VISIBLE")),
				Comment = i._Text("REMARKS")
			});
		}

		List<_H2Row> rows = await c._QueryAsync(H2TableItem._ConstraintQuery($"TC.TABLE_SCHEMA = {H2Catalog._Literal(schema)} AND TC.TABLE_NAME = {H2Catalog._Literal(name)}"),
												cancellationToken).ConfigureAwait(false);
		foreach(H2TableItem._Constraint i in H2TableItem._ReadConstraints(rows))
		{
			switch(i.Type)
			{
				case "PRIMARY KEY":
					rval.PrimaryKey.AddRange(i.Columns);
					rval.PrimaryKeyName = rval._OriginalPrimaryKeyName = i.Name;
					break;
				case "UNIQUE":
					rval.Uniques.Add(new H2UniqueConstraint(i.Columns, i.Name) { _OriginalName = i.Name });
					break;
				case "CHECK":
					rval.Checks.Add(new H2CheckConstraint((i.Check ?? string.Empty), i.Name) { _OriginalName = i.Name });
					break;
				case "FOREIGN KEY":
					string table = (((i.ReferencedSchema is null) || (i.ReferencedSchema == schema)) ? _Quote(i.ReferencedTable ?? string.Empty)
																									 : (_Quote(i.ReferencedSchema) + "." + _Quote(i.ReferencedTable ?? string.Empty)));
					rval.ForeignKeys.Add(new H2ForeignKey(i.Columns, table, i.ReferencedColumns, i.Name)
					{
						_OriginalName = i.Name,
						OnDelete = H2ForeignKey._Normalize(i.DeleteRule),
						OnUpdate = H2ForeignKey._Normalize(i.UpdateRule)
					});
					break;
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Quotes a name where needed.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name.</returns>
	private static string _Quote(string name)
	{
		return H2Language.Instance.QuoteIdentifier(name);
	}


	/// <summary>Gets a localized error text.</summary>
	/// <param name="key">Key below <c>h2:table.error.</c>.</param>
	/// <param name="text">Default text.</param>
	/// <param name="name">Value of <c>$name</c>, NULL for none.</param>
	/// <param name="type">Value of <c>$type</c>, NULL for none.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text, string? name = null, string? type = null)
	{
		return ("h2:table.error." + key).LookUp(text, ("name", name ?? string.Empty), ("type", type ?? string.Empty));
	}


	/// <summary>Gets a text as SQL string literal, NULL as <c>NULL</c>.</summary>
	/// <param name="text">Text, NULL for none.</param>
	/// <returns>Returns the literal.</returns>
	private static string _Literal(string? text)
	{
		return ((text is null) ? "NULL" : H2Catalog._Literal(text));
	}


	/// <summary>Compares two expressions or types, ignoring surrounding white space.</summary>
	/// <param name="a">First text, NULL for none.</param>
	/// <param name="b">Second text, NULL for none.</param>
	/// <returns>Returns TRUE if they are equal, otherwise FALSE.</returns>
	private static bool _Same(string? a, string? b)
	{
		return (a?.Trim() == b?.Trim());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the constraints that the editor edits: foreign keys, UNIQUE and CHECK constraints.</summary>
	/// <returns>Returns the constraints.</returns>
	private IEnumerable<H2TableConstraint> _GetConstraints()
	{
		return ForeignKeys.Cast<H2TableConstraint>().Concat(Uniques).Concat(Checks);
	}


	/// <summary>Determines if a column is NOT NULL, also as column of the primary key or as identity column.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns TRUE if the column does not allow NULL, otherwise FALSE.</returns>
	private bool _IsNotNull(H2ColumnDefinition column)
	{
		return (column.IsNotNull || (column.Identity != H2Identity.NONE) || PrimaryKey.Contains(column.Name));
	}


	/// <summary>Gets the primary key as SQL.</summary>
	/// <returns>Returns the SQL, for example <c>CONSTRAINT PK PRIMARY KEY (ID)</c>; NULL if the table has none.</returns>
	private string? _GetPrimaryKey()
	{
		if(PrimaryKey.Count == 0) { return null; }
		string body = ("PRIMARY KEY (" + H2TableConstraint._Join(PrimaryKey) + ")");
		return (string.IsNullOrWhiteSpace(PrimaryKeyName) ? body : ("CONSTRAINT " + _Quote(PrimaryKeyName.Trim()) + " " + body));
	}


	/// <summary>Gets the statements that create the table.</summary>
	/// <returns>Returns the statements.</returns>
	private List<string> _GetCreateStatements()
	{
		foreach(H2ForeignKey i in ForeignKeys) { i._DefaultSchema = Schema; }
		List<string> lines = Columns.Select(m => m.ToSql()).ToList();
		if(_GetPrimaryKey() is string key) { lines.Add(key); }
		lines.AddRange(_GetConstraints().OrderBy(m => (m is H2ForeignKey) ? 1 : 0).Select(m => m.ToSql()));

		StringBuilder create = new("CREATE " + ((StorageType == MEMORY) ? "MEMORY " : string.Empty) + "TABLE " + QualifiedName + Environment.NewLine + "(" + Environment.NewLine);
		create.Append(string.Join("," + Environment.NewLine, lines.Select(m => _INDENT + m)));
		create.Append(Environment.NewLine + ")");

		List<string> rval = [create.ToString()];
		if(Comment is not null) { rval.Add("COMMENT ON TABLE " + QualifiedName + " IS " + _Literal(Comment)); }
		return rval;
	}


	/// <summary>Adds the statements that change a column.</summary>
	/// <param name="head">Beginning of the statements, <c>ALTER TABLE … ALTER COLUMN</c> without the column.</param>
	/// <param name="original">Column in the database.</param>
	/// <param name="column">Changed column; it has its new name.</param>
	/// <param name="originalNotNull">Determines if the column is NOT NULL in the database.</param>
	/// <param name="statements">Statements.</param>
	private void _AlterColumn(string head, H2ColumnDefinition original, H2ColumnDefinition column, bool originalNotNull, List<string> statements)
	{
		string alter = (head + _Quote(column.Name) + " ");

		if((column.Generated is not null) && (!_Same(column.Generated, original.Generated)))
		{
			H2ColumnDefinition redefined = column.Clone();
			redefined.IsNotNull = _IsNotNull(column);
			statements.Add(head + redefined.ToSql());
			return;
		}
		if((column.Generated is null) && (original.Generated is not null)) { statements.Add(alter + "DROP EXPRESSION"); }

		if(!_Same(column.Type, original.Type)) { statements.Add(alter + "SET DATA TYPE " + column.Type.Trim()); }

		if(column.Identity != original.Identity)
		{
			statements.Add(alter + ((column.Identity == H2Identity.NONE) ? "DROP IDENTITY" : ("SET " + H2ColumnDefinition._GetIdentityKeyword(column.Identity))));
		}
		if((column.Identity == H2Identity.NONE) && (column.Generated is null) && (!_Same(column.Default, original.Default)))
		{
			statements.Add(alter + ((column.Default is null) ? "DROP DEFAULT" : ("SET DEFAULT " + column.Default.Trim())));
		}
		if(!_Same(column.OnUpdate, original.OnUpdate))
		{
			statements.Add(alter + ((column.OnUpdate is null) ? "DROP ON UPDATE" : ("SET ON UPDATE " + column.OnUpdate.Trim())));
		}

		bool notNull = _IsNotNull(column);
		if(notNull && (!originalNotNull)) { statements.Add(alter + "SET NOT NULL"); }
		else if((!notNull) && originalNotNull) { statements.Add(alter + "DROP NOT NULL"); }

		if(column.IsInvisible != original.IsInvisible) { statements.Add(alter + (column.IsInvisible ? "SET INVISIBLE" : "SET VISIBLE")); }
		if(column.Comment != original.Comment) { statements.Add("COMMENT ON COLUMN " + QualifiedName + "." + _Quote(column.Name) + " IS " + _Literal(column.Comment)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy; its columns and constraints refer to the same objects in the database.</returns>
	public H2TableDefinition Clone()
	{
		H2TableDefinition rval = (H2TableDefinition) MemberwiseClone();
		rval.Columns = Columns.Select(m => m.Clone()).ToList();
		rval.PrimaryKey = PrimaryKey.ToList();
		rval.Uniques = Uniques.Select(m => (H2UniqueConstraint) m.Clone()).ToList();
		rval.Checks = Checks.Select(m => (H2CheckConstraint) m.Clone()).ToList();
		rval.ForeignKeys = ForeignKeys.Select(m => (H2ForeignKey) m.Clone()).ToList();
		return rval;
	}


	/// <summary>Renames a column, also in the primary key and the column lists of the constraints.</summary>
	/// <param name="column">Column.</param>
	/// <param name="name">New name, unquoted.</param>
	/// <remarks>CHECK conditions are not changed; H2 changes them itself when the column is renamed.</remarks>
	public void RenameColumn(H2ColumnDefinition column, string name)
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
		foreach(H2UniqueConstraint i in Uniques) { rename(i.Columns); }
		foreach(H2ForeignKey i in ForeignKeys) { rename(i.Columns); }
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new table.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(H2TableDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The table needs a name."); }
		if(Columns.Count == 0) { return _Error("columns", "The table needs at least one column."); }

		HashSet<string> names = [];
		foreach(H2ColumnDefinition i in Columns)
		{
			if(string.IsNullOrWhiteSpace(i.Name)) { return _Error("columnname", "Every column needs a name."); }
			if(!names.Add(i.Name)) { return _Error("duplicate", "There are two columns $name.", i.Name); }
			if(string.IsNullOrWhiteSpace(i.Type)) { return _Error("type", "The column $name needs a type.", i.Name); }
			if((i.Generated is not null) && ((i.Default is not null) || (i.Identity != H2Identity.NONE) || (i.OnUpdate is not null)))
			{
				return _Error("generated", "The generated column $name cannot have a default, an ON UPDATE expression or be an identity column.", i.Name);
			}
			if((i.Identity != H2Identity.NONE) && (i.Default is not null)) { return _Error("identity", "The identity column $name cannot have a default.", i.Name); }
		}

		if(original is not null)
		{
			int last = 0;
			foreach(H2ColumnDefinition i in Columns.Where(m => m.IsExisting))
			{
				if(i._Number < last) { return _Error("order", "H2 cannot change the order of existing columns; only new columns can be placed anywhere."); }
				last = i._Number;
			}
		}

		foreach(string i in PrimaryKey)
		{
			if(!names.Contains(i)) { return _Error("keycolumn", "The primary key refers to the column $name, which the table does not have.", i); }
		}
		foreach(H2UniqueConstraint i in Uniques)
		{
			if(i.Columns.Count == 0) { return _Error("uniquecolumns", "A UNIQUE constraint needs columns."); }
			if(i.Columns.FirstOrDefault(m => !names.Contains(m)) is string missing) { return _Error("uniquecolumn", "A UNIQUE constraint refers to the column $name, which the table does not have.", missing); }
		}
		foreach(H2CheckConstraint i in Checks)
		{
			if(string.IsNullOrWhiteSpace(i.Expression)) { return _Error("check", "A CHECK constraint needs a condition."); }
		}
		foreach(H2ForeignKey i in ForeignKeys)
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
	/// <remarks><para>For an existing table, in this order: the table is renamed; changed and removed constraints are dropped;
	///          removed columns are dropped, renamed ones renamed; renamed constraints are renamed; changed columns are altered
	///          (expression, type, identity, default, ON UPDATE, NOT NULL, visibility, comment); new columns are added at their
	///          position; then the primary key and the new and changed constraints are added and the comment of the table is
	///          set.</para></remarks>
	public IReadOnlyList<string> GetStatements(H2TableDefinition? original)
	{
		if(original is null) { return _GetCreateStatements(); }
		foreach(H2ForeignKey i in ForeignKeys.Concat(original.ForeignKeys)) { i._DefaultSchema = Schema; }

		List<string> rval = [];
		string table = QualifiedName;
		if(Name != original.Name) { rval.Add("ALTER TABLE " + original.QualifiedName + " RENAME TO " + _Quote(Name)); }
		string head = ("ALTER TABLE " + table + " ");

		Dictionary<int, H2ColumnDefinition> columns = Columns.Where(m => m.IsExisting).ToDictionary(m => m._Number);
		Dictionary<string, string> renamed = original.Columns.Where(m => columns.ContainsKey(m._Number)).ToDictionary(m => m.Name, m => columns[m._Number].Name);
		IEnumerable<string> map(IEnumerable<string> names) => names.Select(m => renamed.TryGetValue(m, out string? n) ? n : m);

		Dictionary<string, H2TableConstraint> current = _GetConstraints().Where(m => m.IsExisting).ToDictionary(m => m._OriginalName!);
		List<H2TableConstraint> add = _GetConstraints().Where(m => !m.IsExisting).ToList();
		List<string> renames = [];

		bool keyChanged = (!map(original.PrimaryKey).SequenceEqual(PrimaryKey));
		if((original._OriginalPrimaryKeyName is string oldKey) && keyChanged) { rval.Add(head + "DROP CONSTRAINT " + _Quote(oldKey)); }
		else if((original._OriginalPrimaryKeyName is string keyName) && (!string.IsNullOrWhiteSpace(PrimaryKeyName)) && (PrimaryKeyName.Trim() != keyName))
		{
			renames.Add(head + "RENAME CONSTRAINT " + _Quote(keyName) + " TO " + _Quote(PrimaryKeyName.Trim()));
		}

		foreach(H2TableConstraint i in original._GetConstraints())
		{
			string name = i._OriginalName!;
			if(current.TryGetValue(name, out H2TableConstraint? c) && (c._GetBody(m => m) == i._GetBody(map)))
			{
				if((!string.IsNullOrWhiteSpace(c.Name)) && (c.Name.Trim() != name)) { renames.Add(head + "RENAME CONSTRAINT " + _Quote(name) + " TO " + _Quote(c.Name.Trim())); }
				continue;
			}
			rval.Add(head + "DROP CONSTRAINT " + _Quote(name));
			if(c is not null) { add.Add(c); }
		}

		foreach(H2ColumnDefinition i in original.Columns.Where(m => !columns.ContainsKey(m._Number))) { rval.Add(head + "DROP COLUMN " + _Quote(i.Name)); }
		foreach(H2ColumnDefinition i in original.Columns.Where(m => columns.ContainsKey(m._Number)))
		{
			if(columns[i._Number].Name != i.Name) { rval.Add(head + "ALTER COLUMN " + _Quote(i.Name) + " RENAME TO " + _Quote(columns[i._Number].Name)); }
		}
		rval.AddRange(renames);

		foreach(H2ColumnDefinition i in original.Columns.Where(m => columns.ContainsKey(m._Number)))
		{
			_AlterColumn(head + "ALTER COLUMN ", i, columns[i._Number], original._IsNotNull(i), rval);
		}

		for(int i = 0; i < Columns.Count; i++)
		{
			H2ColumnDefinition column = Columns[i];
			if(column.IsExisting) { continue; }

			H2ColumnDefinition added = column.Clone();
			added.IsNotNull = _IsNotNull(column);
			string position = ((!Columns.Skip(i + 1).Any(m => m.IsExisting)) ? string.Empty : (i == 0) ? " FIRST" : (" AFTER " + _Quote(Columns[i - 1].Name)));
			rval.Add(head + "ADD COLUMN " + added.ToSql() + position);
		}

		if((_GetPrimaryKey() is string key) && (keyChanged || (original._OriginalPrimaryKeyName is null))) { rval.Add(head + "ADD " + key); }
		foreach(H2TableConstraint i in add.OrderBy(m => (m is H2ForeignKey) ? 1 : 0)) { rval.Add(head + "ADD " + i.ToSql()); }

		if(Comment != original.Comment) { rval.Add("COMMENT ON TABLE " + table + " IS " + _Literal(Comment)); }
		return rval;
	}
}
