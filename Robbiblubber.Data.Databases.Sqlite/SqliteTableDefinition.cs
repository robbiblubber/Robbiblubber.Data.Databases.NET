namespace Robbiblubber.Data.Databases.Sqlite;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class describes an SQLite table, so it can be created or changed.</summary>
/// <remarks><para>A definition is read from the CREATE TABLE statement of a table with <see cref="Parse"/>. Columns keep their
///          <see cref="SqliteColumnDefinition.OriginalName"/>, so renamed, added and dropped columns are known.</para>
///          <para><see cref="GetStatements"/> uses ALTER TABLE where it is enough (rename, add and drop columns) and otherwise
///          rebuilds the table: it creates a new table, copies the rows, drops the old table, renames the new one and creates the
///          indexes and triggers again. <see cref="SqliteCatalog.ApplyTableAsync"/> executes the change in one transaction.</para></remarks>
public sealed class SqliteTableDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords that start a column constraint.</summary>
	private static readonly string[] _ColumnConstraints = ["CONSTRAINT", "PRIMARY", "NOT", "NULL", "UNIQUE", "CHECK", "DEFAULT", "COLLATE", "REFERENCES", "GENERATED", "AS"];

	/// <summary>Types of STRICT tables.</summary>
	private static readonly string[] _StrictTypes = ["INT", "INTEGER", "REAL", "TEXT", "BLOB", "ANY"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema (database) of the table, NULL or "main" for the main database.</param>
	/// <param name="name">Name, unquoted.</param>
	public SqliteTableDefinition(string? schema, string name)
	{
		ArgumentNullException.ThrowIfNull(name);

		Schema = (string.Equals(schema, "main", StringComparison.OrdinalIgnoreCase) ? null : schema);
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the CONSTRAINT clause of a name.</summary>
	/// <param name="name">Name, NULL for none.</param>
	/// <returns>Returns "CONSTRAINT name " or an empty string.</returns>
	internal static string _ConstraintName(string? name)
	{
		return (string.IsNullOrWhiteSpace(name) ? string.Empty : ("CONSTRAINT " + SqliteLanguage.Instance.QuoteIdentifier(name) + " "));
	}


	/// <summary>Gets a list of quoted names.</summary>
	/// <param name="names">Names, unquoted.</param>
	/// <returns>Returns the names, separated by commas.</returns>
	internal static string _Names(IEnumerable<string> names)
	{
		return string.Join(", ", names.Select(m => SqliteLanguage.Instance.QuoteIdentifier(m)));
	}


	/// <summary>Gets if two names are equal; SQLite compares names case-insensitively.</summary>
	/// <param name="a">Name.</param>
	/// <param name="b">Name.</param>
	/// <returns>Returns TRUE if the names are equal.</returns>
	internal static bool _Same(string? a, string? b)
	{
		return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a token starts a column constraint.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="token">Token.</param>
	/// <returns>Returns TRUE for CONSTRAINT, PRIMARY, NOT, NULL, UNIQUE, CHECK, DEFAULT, COLLATE, REFERENCES, GENERATED and AS.</returns>
	private static bool _IsConstraint(string sql, SqlToken token)
	{
		return _ColumnConstraints.Any(m => _SqliteDdl._Is(sql, token, m));
	}


	/// <summary>Reads a conflict clause.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="k">Index of the token; moved after the clause.</param>
	/// <param name="end">Index after the last token of the item.</param>
	/// <returns>Returns the clause, for example "ON CONFLICT REPLACE", NULL if there is none.</returns>
	private static string? _ReadConflict(string sql, SqlToken[] tokens, ref int k, int end)
	{
		if(((k + 2) >= end) || (!_SqliteDdl._Is(sql, tokens[k], "ON")) || (!_SqliteDdl._Is(sql, tokens[k + 1], "CONFLICT"))) { return null; }

		k += 3;
		return ("ON CONFLICT " + tokens[k - 1].GetText(sql).ToUpperInvariant());
	}


	/// <summary>Reads the names of a parenthesized list; of indexed columns only the name is taken.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="open">Index of the opening parenthesis.</param>
	/// <param name="close">Index of the closing parenthesis.</param>
	/// <returns>Returns the names, unquoted.</returns>
	private static List<string> _ReadNames(string sql, SqlToken[] tokens, int open, int close)
	{
		return _SqliteDdl._SplitList(sql, tokens, open, close).Where(m => m.End > m.Start).Select(m => _SqliteDdl._Unquote(tokens[m.Start].GetText(sql))).ToList();
	}


	/// <summary>Reads a REFERENCES clause.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="k">Index of REFERENCES; moved after the clause.</param>
	/// <param name="end">Index after the last token of the item.</param>
	/// <param name="columns">Columns of the table.</param>
	/// <returns>Returns the foreign key.</returns>
	private static SqliteForeignKey _ReadReferences(string sql, SqlToken[] tokens, ref int k, int end, List<string> columns)
	{
		k++;
		if(k >= end) { throw new FormatException("REFERENCES has no table."); }

		SqliteForeignKey rval = new(columns, _SqliteDdl._Unquote(tokens[k].GetText(sql)));
		k++;
		if((k < end) && (tokens[k].GetText(sql) == "("))
		{
			int close = _SqliteDdl._FindClose(sql, tokens, k);
			if((close < 0) || (close >= end)) { throw new FormatException("The referenced columns are not closed."); }

			rval.ReferencedColumns.AddRange(_ReadNames(sql, tokens, k, close));
			k = (close + 1);
		}

		List<string> options = [];
		while(k < end)
		{
			if(_SqliteDdl._Is(sql, tokens[k], "ON") && ((k + 2) < end))
			{
				int n = ((_SqliteDdl._Is(sql, tokens[k + 2], "SET") || _SqliteDdl._Is(sql, tokens[k + 2], "NO")) ? 2 : 1);
				string action = _SqliteDdl._Text(sql, tokens, k + 2, Math.Min(k + 2 + n, end)).ToUpperInvariant();
				if(_SqliteDdl._Is(sql, tokens[k + 1], "DELETE")) { rval.OnDelete = action; } else { rval.OnUpdate = action; }
				k += (2 + n);
			}
			else if(_SqliteDdl._Is(sql, tokens[k], "MATCH") && ((k + 1) < end))
			{
				options.Add(_SqliteDdl._Text(sql, tokens, k, k + 2));
				k += 2;
			}
			else if(_SqliteDdl._Is(sql, tokens[k], "DEFERRABLE") || (_SqliteDdl._Is(sql, tokens[k], "NOT") && ((k + 1) < end) && _SqliteDdl._Is(sql, tokens[k + 1], "DEFERRABLE")))
			{
				int start = k;
				k += (_SqliteDdl._Is(sql, tokens[k], "NOT") ? 2 : 1);
				if((k < end) && _SqliteDdl._Is(sql, tokens[k], "INITIALLY")) { k = Math.Min(k + 2, end); }
				options.Add(_SqliteDdl._Text(sql, tokens, start, k));
			}
			else { break; }
		}
		if(rval.OnDelete == "NO ACTION") { rval.OnDelete = null; }
		if(rval.OnUpdate == "NO ACTION") { rval.OnUpdate = null; }
		if(options.Count > 0) { rval.Options = string.Join(" ", options); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a column definition.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="start">Index of the first token of the item.</param>
	/// <param name="end">Index after the last token of the item.</param>
	private void _ReadColumn(string sql, SqlToken[] tokens, int start, int end)
	{
		SqliteColumnDefinition column = new(_SqliteDdl._Unquote(tokens[start].GetText(sql)));
		column.OriginalName = column.Name;
		Columns.Add(column);

		int k = (start + 1), depth = 0;
		while((k < end) && ((depth > 0) || (!_IsConstraint(sql, tokens[k]))))
		{
			string text = tokens[k].GetText(sql);
			if(text == "(") { depth++; } else if(text == ")") { depth--; }
			k++;
		}
		column.Type = _SqliteDdl._Text(sql, tokens, start + 1, k);

		string? name = null;
		while(k < end)
		{
			SqlToken t = tokens[k];
			if(_SqliteDdl._Is(sql, t, "CONSTRAINT") && ((k + 1) < end))
			{
				name = _SqliteDdl._Unquote(tokens[k + 1].GetText(sql));
				k += 2;
				continue;
			}

			if(_SqliteDdl._Is(sql, t, "PRIMARY"))
			{
				k += 2;
				if((k < end) && (_SqliteDdl._Is(sql, tokens[k], "ASC") || _SqliteDdl._Is(sql, tokens[k], "DESC")))
				{
					IsPrimaryKeyDescending = _SqliteDdl._Is(sql, tokens[k], "DESC");
					k++;
				}
				PrimaryKeyConflict = _ReadConflict(sql, tokens, ref k, end);
				if((k < end) && _SqliteDdl._Is(sql, tokens[k], "AUTOINCREMENT"))
				{
					IsAutoIncrement = true;
					k++;
				}
				PrimaryKey.Clear();
				PrimaryKey.Add(column.Name);
				PrimaryKeyName = name;
			}
			else if(_SqliteDdl._Is(sql, t, "NOT"))
			{
				k += 2;
				column.IsNotNull = true;
				column.NotNullConflict = _ReadConflict(sql, tokens, ref k, end);
			}
			else if(_SqliteDdl._Is(sql, t, "NULL"))
			{
				k++;
				_ReadConflict(sql, tokens, ref k, end);
			}
			else if(_SqliteDdl._Is(sql, t, "UNIQUE"))
			{
				k++;
				Uniques.Add(new([column.Name]) { Name = name, Conflict = _ReadConflict(sql, tokens, ref k, end) });
			}
			else if(_SqliteDdl._Is(sql, t, "CHECK"))
			{
				int close = _SqliteDdl._FindClose(sql, tokens, k + 1);
				if((close < 0) || (close >= end)) { throw new FormatException("CHECK is not closed."); }

				Checks.Add(new(_SqliteDdl._Text(sql, tokens, k + 2, close)) { Name = name });
				k = (close + 1);
			}
			else if(_SqliteDdl._Is(sql, t, "DEFAULT") && ((k + 1) < end))
			{
				k++;
				string text = tokens[k].GetText(sql);
				if(text == "(")
				{
					int close = _SqliteDdl._FindClose(sql, tokens, k);
					if((close < 0) || (close >= end)) { throw new FormatException("DEFAULT is not closed."); }

					column.Default = _SqliteDdl._Text(sql, tokens, k, close + 1);
					k = (close + 1);
				}
				else if(((text == "-") || (text == "+")) && ((k + 1) < end))
				{
					column.Default = (text + tokens[k + 1].GetText(sql));
					k += 2;
				}
				else
				{
					column.Default = text;
					k++;
				}
			}
			else if(_SqliteDdl._Is(sql, t, "COLLATE") && ((k + 1) < end))
			{
				column.Collation = tokens[k + 1].GetText(sql);
				k += 2;
			}
			else if(_SqliteDdl._Is(sql, t, "REFERENCES"))
			{
				SqliteForeignKey fk = _ReadReferences(sql, tokens, ref k, end, [column.Name]);
				fk.Name = name;
				ForeignKeys.Add(fk);
			}
			else if(_SqliteDdl._Is(sql, t, "GENERATED"))
			{
				k += 2;
			}
			else if(_SqliteDdl._Is(sql, t, "AS") && ((k + 1) < end))
			{
				int close = _SqliteDdl._FindClose(sql, tokens, k + 1);
				if((close < 0) || (close >= end)) { throw new FormatException("AS is not closed."); }

				column.Generated = _SqliteDdl._Text(sql, tokens, k + 2, close);
				k = (close + 1);
				if((k < end) && (_SqliteDdl._Is(sql, tokens[k], "STORED") || _SqliteDdl._Is(sql, tokens[k], "VIRTUAL")))
				{
					column.IsStored = _SqliteDdl._Is(sql, tokens[k], "STORED");
					k++;
				}
			}
			else { k++; }

			name = null;
		}
	}


	/// <summary>Reads a table constraint.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="start">Index of the first token of the item.</param>
	/// <param name="end">Index after the last token of the item.</param>
	private void _ReadConstraint(string sql, SqlToken[] tokens, int start, int end)
	{
		int k = start;
		string? name = null;
		if(_SqliteDdl._Is(sql, tokens[k], "CONSTRAINT") && ((k + 2) < end))
		{
			name = _SqliteDdl._Unquote(tokens[k + 1].GetText(sql));
			k += 2;
		}

		if(_SqliteDdl._Is(sql, tokens[k], "CHECK"))
		{
			int close = _SqliteDdl._FindClose(sql, tokens, k + 1);
			if((close < 0) || (close >= end)) { throw new FormatException("CHECK is not closed."); }

			Checks.Add(new(_SqliteDdl._Text(sql, tokens, k + 2, close)) { Name = name });
			return;
		}

		bool unique = _SqliteDdl._Is(sql, tokens[k], "UNIQUE");
		int open = (k + (unique ? 1 : 2));
		if((open >= end) || (tokens[open].GetText(sql) != "(")) { throw new FormatException("The constraint has no columns."); }

		int close2 = _SqliteDdl._FindClose(sql, tokens, open);
		if((close2 < 0) || (close2 >= end)) { throw new FormatException("The columns of the constraint are not closed."); }

		List<string> columns = _ReadNames(sql, tokens, open, close2);
		k = (close2 + 1);

		if(unique)
		{
			Uniques.Add(new(columns) { Name = name, Conflict = _ReadConflict(sql, tokens, ref k, end) });
		}
		else if(_SqliteDdl._Is(sql, tokens[start + ((name is null) ? 0 : 2)], "PRIMARY"))
		{
			PrimaryKey.Clear();
			PrimaryKey.AddRange(columns);
			PrimaryKeyName = name;
			PrimaryKeyConflict = _ReadConflict(sql, tokens, ref k, end);
		}
		else if((k < end) && _SqliteDdl._Is(sql, tokens[k], "REFERENCES"))
		{
			SqliteForeignKey fk = _ReadReferences(sql, tokens, ref k, end, columns);
			fk.Name = name;
			ForeignKeys.Add(fk);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the prefix of qualified names in the schema of the table.</summary>
	internal string _Prefix
	{
		get { return (string.IsNullOrEmpty(Schema) ? string.Empty : (SqliteLanguage.Instance.QuoteIdentifier(Schema) + ".")); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the CREATE TABLE statement for a name.</summary>
	/// <param name="name">Name, unquoted.</param>
	/// <returns>Returns the statement; the name is qualified with the schema of the table.</returns>
	internal string _GetCreateStatement(string name)
	{
		SqliteLanguage lang = SqliteLanguage.Instance;
		List<string> items = [];

		foreach(SqliteColumnDefinition i in Columns)
		{
			string? pk = null;
			if((PrimaryKey.Count == 1) && _Same(PrimaryKey[0], i.Name))
			{
				pk = (_ConstraintName(PrimaryKeyName) + "PRIMARY KEY" + (IsPrimaryKeyDescending ? " DESC" : string.Empty) +
					  (string.IsNullOrEmpty(PrimaryKeyConflict) ? string.Empty : (" " + PrimaryKeyConflict)) + (IsAutoIncrement ? " AUTOINCREMENT" : string.Empty));
			}
			string attributes = i._GetAttributes(pk);
			items.Add(lang.QuoteIdentifier(i.Name) + ((attributes.Length == 0) ? string.Empty : (" " + attributes)));
		}

		if(PrimaryKey.Count > 1)
		{
			items.Add(_ConstraintName(PrimaryKeyName) + "PRIMARY KEY (" + _Names(PrimaryKey) + ")" +
					  (string.IsNullOrEmpty(PrimaryKeyConflict) ? string.Empty : (" " + PrimaryKeyConflict)));
		}
		items.AddRange(Uniques.Select(m => m.ToSql()));
		items.AddRange(Checks.Select(m => m.ToSql()));
		items.AddRange(ForeignKeys.Select(m => m.ToSql()));

		StringBuilder rval = new("CREATE TABLE " + _Prefix + lang.QuoteIdentifier(name) + " (\n");
		rval.Append(string.Join(",\n", items.Select(m => ("    " + m))));
		rval.Append("\n)");

		List<string> options = [];
		if(IsWithoutRowId) { options.Add("WITHOUT ROWID"); }
		if(IsStrict) { options.Add("STRICT"); }
		if(options.Count > 0) { rval.Append(' ').Append(string.Join(", ", options)); }

		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema (database) of the table, NULL for the main database.</summary>
	public string? Schema
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets the qualified and quoted name.</summary>
	public string QualifiedName
	{
		get { return (_Prefix + SqliteLanguage.Instance.QuoteIdentifier(Name)); }
	}


	/// <summary>Gets or sets if the table is STRICT: the values must have the declared types.</summary>
	public bool IsStrict
	{
		get; set;
	}


	/// <summary>Gets or sets if the table is WITHOUT ROWID; it needs a primary key.</summary>
	public bool IsWithoutRowId
	{
		get; set;
	}


	/// <summary>Gets the columns.</summary>
	public List<SqliteColumnDefinition> Columns
	{
		get; private set;
	} = [];


	/// <summary>Gets the columns of the primary key, unquoted; empty for none.</summary>
	public List<string> PrimaryKey
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the name of the primary key constraint, NULL for none.</summary>
	public string? PrimaryKeyName
	{
		get; set;
	}


	/// <summary>Gets or sets the conflict clause of the primary key, for example <c>ON CONFLICT REPLACE</c>; NULL for none.</summary>
	public string? PrimaryKeyConflict
	{
		get; set;
	}


	/// <summary>Gets or sets if the primary key of one column is descending.</summary>
	/// <remarks>An INTEGER PRIMARY KEY DESC is no alias of the row ID.</remarks>
	public bool IsPrimaryKeyDescending
	{
		get; set;
	}


	/// <summary>Gets or sets if the primary key is AUTOINCREMENT; it needs a primary key of one INTEGER column.</summary>
	public bool IsAutoIncrement
	{
		get; set;
	}


	/// <summary>Gets the UNIQUE constraints.</summary>
	public List<SqliteUniqueConstraint> Uniques
	{
		get; private set;
	} = [];


	/// <summary>Gets the CHECK constraints.</summary>
	public List<SqliteCheckConstraint> Checks
	{
		get; private set;
	} = [];


	/// <summary>Gets the foreign keys.</summary>
	public List<SqliteForeignKey> ForeignKeys
	{
		get; private set;
	} = [];


	/// <summary>Gets the error of the definition, NULL if it is valid.</summary>
	public string? Error
	{
		get
		{
			if(string.IsNullOrWhiteSpace(Name)) { return "sqlite:table.error.name".LookUp("Enter a name."); }
			if(Columns.Count == 0) { return "sqlite:table.error.columns".LookUp("Add at least one column."); }
			if(Columns.Any(m => string.IsNullOrWhiteSpace(m.Name))) { return "sqlite:table.error.columnname".LookUp("A column has no name."); }

			string? twice = Columns.GroupBy(m => m.Name.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(m => m.Count() > 1)?.Key;
			if(twice is not null) { return "sqlite:table.error.twice".LookUp("The column $NAME occurs twice.", ("NAME", twice)); }

			HashSet<string> names = new(Columns.Select(m => m.Name.Trim()), StringComparer.OrdinalIgnoreCase);
			string? unknown = PrimaryKey.Concat(Uniques.SelectMany(m => m.Columns)).Concat(ForeignKeys.SelectMany(m => m.Columns)).FirstOrDefault(m => !names.Contains(m));
			if(unknown is not null) { return "sqlite:table.error.unknown".LookUp("A constraint refers to the unknown column $NAME.", ("NAME", unknown)); }

			if(Uniques.Any(m => m.Columns.Count == 0)) { return "sqlite:table.error.unique".LookUp("A UNIQUE constraint has no columns."); }
			if(Checks.Any(m => string.IsNullOrWhiteSpace(m.Expression))) { return "sqlite:table.error.check".LookUp("A CHECK constraint has no condition."); }
			if(ForeignKeys.Any(m => (m.Columns.Count == 0) || string.IsNullOrWhiteSpace(m.Table))) { return "sqlite:table.error.foreignkey".LookUp("A foreign key has no columns or no table."); }
			if(ForeignKeys.Any(m => (m.ReferencedColumns.Count > 0) && (m.ReferencedColumns.Count != m.Columns.Count)))
			{
				return "sqlite:table.error.foreignkeycolumns".LookUp("A foreign key references another number of columns than it has.");
			}

			if(IsWithoutRowId && (PrimaryKey.Count == 0)) { return "sqlite:table.error.withoutrowid".LookUp("A table WITHOUT ROWID needs a primary key."); }
			if(IsAutoIncrement)
			{
				SqliteColumnDefinition? pk = ((PrimaryKey.Count == 1) ? Columns.FirstOrDefault(m => _Same(m.Name, PrimaryKey[0])) : null);
				if((pk is null) || (!_Same(pk.Type.Trim(), "INTEGER")) || IsWithoutRowId || IsPrimaryKeyDescending)
				{
					return "sqlite:table.error.autoincrement".LookUp("AUTOINCREMENT needs a primary key of one INTEGER column and a row ID.");
				}
			}

			string? generated = Columns.FirstOrDefault(m => (!string.IsNullOrWhiteSpace(m.Generated)) && PrimaryKey.Any(n => _Same(n, m.Name)))?.Name;
			if(generated is not null) { return "sqlite:table.error.generatedkey".LookUp("The generated column $NAME cannot be part of the primary key.", ("NAME", generated)); }

			if(IsStrict)
			{
				string? loose = Columns.FirstOrDefault(m => !_StrictTypes.Any(n => _Same(n, m.Type.Trim())))?.Name;
				if(loose is not null)
				{
					return "sqlite:table.error.strict".LookUp("In a STRICT table the type of $NAME must be INT, INTEGER, REAL, TEXT, BLOB or ANY.", ("NAME", loose));
				}
			}

			return null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a definition from a CREATE TABLE statement.</summary>
	/// <param name="sql">Statement, as it is stored in <c>sqlite_master</c>.</param>
	/// <param name="schema">Schema (database) of the table, NULL or "main" for the main database.</param>
	/// <returns>Returns the definition; the original name of each column is its name.</returns>
	/// <exception cref="FormatException">Thrown when the statement is no CREATE TABLE statement with columns.</exception>
	/// <remarks>Column constraints are read into the constraints of the table; a single primary key column stays at the column
	///          when the statement is created again.</remarks>
	public static SqliteTableDefinition Parse(string sql, string? schema = null)
	{
		ArgumentNullException.ThrowIfNull(sql);

		SqlToken[] tokens = _SqliteDdl._Tokens(sql);
		int name = _SqliteDdl._FindName(sql, tokens, "TABLE");
		if((name < 0) || (!_SqliteDdl._Is(sql, tokens[0], "CREATE"))) { throw new FormatException("The statement is no CREATE TABLE statement."); }

		int open = (name + 1);
		if((open >= tokens.Length) || (tokens[open].GetText(sql) != "(")) { throw new FormatException("The statement has no columns."); }

		int close = _SqliteDdl._FindClose(sql, tokens, open);
		if(close < 0) { throw new FormatException("The column list is not closed."); }

		SqliteTableDefinition rval = new(schema, _SqliteDdl._Unquote(tokens[name].GetText(sql)));
		foreach((int Start, int End) i in _SqliteDdl._SplitList(sql, tokens, open, close))
		{
			if(i.End <= i.Start) { continue; }

			SqlToken first = tokens[i.Start];
			if(new[] { "CONSTRAINT", "PRIMARY", "UNIQUE", "CHECK", "FOREIGN" }.Any(m => _SqliteDdl._Is(sql, first, m)))
			{
				rval._ReadConstraint(sql, tokens, i.Start, i.End);
			}
			else { rval._ReadColumn(sql, tokens, i.Start, i.End); }
		}

		for(int k = (close + 1); k < tokens.Length; k++)
		{
			if(_SqliteDdl._Is(sql, tokens[k], "ROWID")) { rval.IsWithoutRowId = true; }
			if(_SqliteDdl._Is(sql, tokens[k], "STRICT")) { rval.IsStrict = true; }
		}

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the CREATE TABLE statement.</summary>
	/// <returns>Returns the statement.</returns>
	public string GetCreateStatement()
	{
		return _GetCreateStatement(Name);
	}


	/// <summary>Gets the error of a change, NULL if it can be made.</summary>
	/// <param name="original">Definition of the existing table, NULL for a new table.</param>
	/// <param name="dependents">CREATE statements of the indexes and triggers of the existing table.</param>
	/// <returns>Returns <see cref="Error"/>, or an error of the change, for example a dropped column that an index uses.</returns>
	public string? GetError(SqliteTableDefinition? original, IEnumerable<string> dependents)
	{
		ArgumentNullException.ThrowIfNull(dependents);

		string? rval = Error;
		if((rval is not null) || (original is null)) { return rval; }

		_SqliteTableAlter alter = new(original, this);
		return alter._GetError(alter._AdaptDependents(dependents));
	}


	/// <summary>Gets the statements that create the table or change the existing table to this definition.</summary>
	/// <param name="original">Definition of the existing table, NULL for a new table.</param>
	/// <param name="dependents">CREATE statements of the indexes and triggers of the existing table; a rebuild creates them
	///                          again. Renamed columns are renamed in them as far as the names are recognized.</param>
	/// <returns>Returns the statements, empty if nothing has changed.</returns>
	/// <remarks><para>Renames come first (ALTER TABLE … RENAME), then dropped and added columns (ALTER TABLE … DROP/ADD COLUMN);
	///          other changes rebuild the table. A rebuild is enclosed in <c>PRAGMA foreign_keys = OFF</c> and <c>ON</c>, which
	///          have to be executed outside the transaction, and ends with <c>PRAGMA foreign_key_check</c>.</para>
	///          <para><see cref="SqliteCatalog.ApplyTableAsync"/> executes the same steps; it reads the indexes and triggers
	///          after the renames from the database.</para></remarks>
	public IReadOnlyList<string> GetStatements(SqliteTableDefinition? original, IEnumerable<string>? dependents = null)
	{
		if(original is null) { return [GetCreateStatement()]; }

		_SqliteTableAlter alter = new(original, this);
		List<string> rval = alter._GetRenames();
		List<string> changes = alter._GetChanges(alter._AdaptDependents(dependents ?? []));

		if(alter._Rebuild)
		{
			rval.Insert(0, "PRAGMA foreign_keys = OFF");
			rval.AddRange(changes);
			rval.Add("PRAGMA " + _Prefix + "foreign_key_check");
			rval.Add("PRAGMA foreign_keys = ON");
		}
		else { rval.AddRange(changes); }

		return rval;
	}


	/// <summary>Gets if changing the existing table to this definition rebuilds the table.</summary>
	/// <param name="original">Definition of the existing table.</param>
	/// <returns>Returns TRUE if ALTER TABLE is not enough.</returns>
	public bool RequiresRebuild(SqliteTableDefinition original)
	{
		ArgumentNullException.ThrowIfNull(original);
		return new _SqliteTableAlter(original, this)._Rebuild;
	}


	/// <summary>Renames a column and its references in the constraints and generated expressions of this definition.</summary>
	/// <param name="column">Column.</param>
	/// <param name="name">New name.</param>
	public void RenameColumn(SqliteColumnDefinition column, string name)
	{
		ArgumentNullException.ThrowIfNull(column);
		ArgumentNullException.ThrowIfNull(name);

		string old = column.Name;
		if(string.Equals(old, name, StringComparison.Ordinal)) { return; }
		column.Name = name;
		if(string.IsNullOrWhiteSpace(old) || string.IsNullOrWhiteSpace(name) || (Columns.Count(m => _Same(m.Name, old)) > 0)) { return; }

		string? _Map(string n) => (_Same(n, old) ? name : null);
		void _Rename(List<string> names)
		{
			for(int i = 0; i < names.Count; i++) { if(_Same(names[i], old)) { names[i] = name; } }
		}

		_Rename(PrimaryKey);
		foreach(SqliteUniqueConstraint i in Uniques) { _Rename(i.Columns); }
		foreach(SqliteCheckConstraint i in Checks) { i.Expression = _SqliteDdl._RenameIdentifiers(i.Expression, _Map); }
		foreach(SqliteColumnDefinition i in Columns.Where(m => !string.IsNullOrWhiteSpace(m.Generated))) { i.Generated = _SqliteDdl._RenameIdentifiers(i.Generated!, _Map); }
		foreach(SqliteForeignKey i in ForeignKeys)
		{
			_Rename(i.Columns);
			if(_Same(i.Table, Name)) { _Rename(i.ReferencedColumns); }
		}
	}


	/// <summary>Gets the CREATE statements of indexes and triggers as they are after the renames of a change.</summary>
	/// <param name="original">Definition of the existing table.</param>
	/// <param name="dependents">CREATE statements of the indexes and triggers of the existing table.</param>
	/// <returns>Returns the statements with the new names of the table and the columns, as far as the names are recognized.</returns>
	public IReadOnlyList<string> RenameDependents(SqliteTableDefinition original, IEnumerable<string> dependents)
	{
		ArgumentNullException.ThrowIfNull(original);
		ArgumentNullException.ThrowIfNull(dependents);

		return new _SqliteTableAlter(original, this)._AdaptDependents(dependents);
	}


	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public SqliteTableDefinition Clone()
	{
		SqliteTableDefinition rval = (SqliteTableDefinition) MemberwiseClone();
		rval.Columns = Columns.Select(m => m.Clone()).ToList();
		rval.PrimaryKey = [.. PrimaryKey];
		rval.Uniques = Uniques.Select(m => m.Clone()).ToList();
		rval.Checks = Checks.Select(m => m.Clone()).ToList();
		rval.ForeignKeys = ForeignKeys.Select(m => m.Clone()).ToList();

		return rval;
	}
}
