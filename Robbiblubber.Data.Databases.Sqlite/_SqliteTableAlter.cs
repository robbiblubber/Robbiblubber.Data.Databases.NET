namespace Robbiblubber.Data.Databases.Sqlite;

using Robbiblubber.Localization;



/// <summary>This class computes the steps that change an existing table to a new definition.</summary>
/// <remarks><para>The steps are: renames (table, then columns), and then either ALTER TABLE DROP/ADD COLUMN or a rebuild. The
///          renames come first, so SQLite changes the names in indexes, triggers, views and foreign keys itself.</para>
///          <para>Columns of the new definition are matched with the existing ones by their original name.</para></remarks>
internal sealed class _SqliteTableAlter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Prefix of the name of the new table of a rebuild.</summary>
	private const string _TEMP_PREFIX = "_rqoon_new_";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Definition of the existing table.</summary>
	private readonly SqliteTableDefinition _Original;

	/// <summary>New definition.</summary>
	private readonly SqliteTableDefinition _Target;

	/// <summary>Definition of the existing table as it is after the renames.</summary>
	private readonly SqliteTableDefinition _Current;

	/// <summary>Columns that are kept: the column of <see cref="_Current"/> and the column of the new definition.</summary>
	private readonly List<(SqliteColumnDefinition Current, SqliteColumnDefinition Target)> _Kept = [];

	/// <summary>Renamed columns, in the order of the new definition: old and new name.</summary>
	private readonly List<(string Old, string New)> _Renames = [];

	/// <summary>Added columns of the new definition.</summary>
	private readonly List<SqliteColumnDefinition> _Added = [];

	/// <summary>Dropped columns of <see cref="_Current"/>.</summary>
	private readonly List<SqliteColumnDefinition> _Dropped = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="original">Definition of the existing table.</param>
	/// <param name="target">New definition.</param>
	internal _SqliteTableAlter(SqliteTableDefinition original, SqliteTableDefinition target)
	{
		ArgumentNullException.ThrowIfNull(original);
		ArgumentNullException.ThrowIfNull(target);

		_Original = original;
		_Target = target;
		_Current = original.Clone();
		_Current.Name = target.Name;

		foreach(SqliteColumnDefinition i in target.Columns)
		{
			SqliteColumnDefinition? c = ((i.OriginalName is null) ? null : _Current.Columns.FirstOrDefault(m => SqliteTableDefinition._Same(m.Name, i.OriginalName) && (!_Kept.Any(n => n.Current == m))));
			if(c is null)
			{
				_Added.Add(i);
				continue;
			}

			if(!string.Equals(c.Name, i.Name, StringComparison.Ordinal)) { _Renames.Add((c.Name, i.Name)); }
			_Kept.Add((c, i));
		}
		_Dropped.AddRange(_Current.Columns.Where(m => !_Kept.Any(n => n.Current == m)));

		foreach((SqliteColumnDefinition Current, SqliteColumnDefinition Target) i in _Kept) { i.Current.Name = i.Target.Name; }
		_RenameAll(_Current.PrimaryKey);
		foreach(SqliteUniqueConstraint i in _Current.Uniques) { _RenameAll(i.Columns); }
		foreach(SqliteCheckConstraint i in _Current.Checks) { i.Expression = _SqliteDdl._RenameIdentifiers(i.Expression, _MapColumn); }
		foreach(SqliteColumnDefinition i in _Current.Columns.Where(m => !string.IsNullOrWhiteSpace(m.Generated))) { i.Generated = _SqliteDdl._RenameIdentifiers(i.Generated!, _MapColumn); }
		foreach(SqliteForeignKey i in _Current.ForeignKeys)
		{
			_RenameAll(i.Columns);
			if(SqliteTableDefinition._Same(i.Table, original.Name))
			{
				i.Table = target.Name;
				_RenameAll(i.ReferencedColumns);
			}
		}

		_Rebuild = _NeedsRebuild();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if two lists of constraints are equal, ignoring their order.</summary>
	/// <param name="a">Constraints as SQL.</param>
	/// <param name="b">Constraints as SQL.</param>
	/// <returns>Returns TRUE if they are equal.</returns>
	private static bool _SameSet(IEnumerable<string> a, IEnumerable<string> b)
	{
		return a.Order(StringComparer.Ordinal).SequenceEqual(b.Order(StringComparer.Ordinal));
	}


	/// <summary>Gets the primary key of a definition as one text, for comparisons.</summary>
	/// <param name="definition">Definition.</param>
	/// <returns>Returns the text.</returns>
	private static string _PrimaryKey(SqliteTableDefinition definition)
	{
		return (string.Join(",", definition.PrimaryKey).ToUpperInvariant() + "|" + definition.PrimaryKeyName + "|" + definition.PrimaryKeyConflict + "|" +
				definition.IsPrimaryKeyDescending + "|" + definition.IsAutoIncrement);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the new name of a renamed column.</summary>
	/// <param name="name">Old name.</param>
	/// <returns>Returns the new name, NULL if the column is not renamed.</returns>
	private string? _MapColumn(string name)
	{
		return _Renames.Where(m => SqliteTableDefinition._Same(m.Old, name)).Select(m => m.New).FirstOrDefault();
	}


	/// <summary>Renames the columns of a list.</summary>
	/// <param name="names">Names.</param>
	private void _RenameAll(List<string> names)
	{
		for(int i = 0; i < names.Count; i++) { names[i] = (_MapColumn(names[i]) ?? names[i]); }
	}


	/// <summary>Gets the foreign key that is written at an added column, NULL if there is none.</summary>
	/// <param name="column">Added column.</param>
	/// <returns>Returns the foreign key of the new definition that has only this column.</returns>
	private SqliteForeignKey? _GetColumnForeignKey(SqliteColumnDefinition column)
	{
		return _Target.ForeignKeys.FirstOrDefault(m => (m.Columns.Count == 1) && SqliteTableDefinition._Same(m.Columns[0], column.Name));
	}


	/// <summary>Gets if a column can be added with ALTER TABLE ADD COLUMN.</summary>
	/// <param name="column">Added column.</param>
	/// <returns>Returns TRUE if SQLite allows it.</returns>
	private bool _CanAdd(SqliteColumnDefinition column)
	{
		if(_Target.PrimaryKey.Any(m => SqliteTableDefinition._Same(m, column.Name))) { return false; }
		if(_Target.Uniques.Any(m => m.Columns.Any(n => SqliteTableDefinition._Same(n, column.Name)))) { return false; }
		if(_Target.ForeignKeys.Any(m => (m.Columns.Count > 1) && m.Columns.Any(n => SqliteTableDefinition._Same(n, column.Name)))) { return false; }
		if(column.IsNotNull && (string.IsNullOrWhiteSpace(column.Default) || SqliteTableDefinition._Same(column.Default.Trim(), "NULL"))) { return false; }
		if(!column.HasConstantDefault) { return false; }
		if((!string.IsNullOrWhiteSpace(column.Generated)) && column.IsStored) { return false; }

		return true;
	}


	/// <summary>Gets if a column can be dropped with ALTER TABLE DROP COLUMN.</summary>
	/// <param name="column">Dropped column of <see cref="_Current"/>.</param>
	/// <returns>Returns TRUE if no constraint and no generated column uses it; indexes are checked by <see cref="_GetError"/>.</returns>
	private bool _CanDrop(SqliteColumnDefinition column)
	{
		string name = column.Name;

		if(_Current.PrimaryKey.Any(m => SqliteTableDefinition._Same(m, name))) { return false; }
		if(_Current.Uniques.Any(m => m.Columns.Any(n => SqliteTableDefinition._Same(n, name)))) { return false; }
		if(_Current.ForeignKeys.Any(m => m.Columns.Any(n => SqliteTableDefinition._Same(n, name)))) { return false; }
		if(_Current.Checks.Any(m => _SqliteDdl._Uses(m.Expression, name))) { return false; }
		if(_Current.Columns.Any(m => (m != column) && _SqliteDdl._Uses(m.Generated, name))) { return false; }

		return true;
	}


	/// <summary>Gets if the table has to be rebuilt.</summary>
	/// <returns>Returns TRUE if ALTER TABLE is not enough.</returns>
	private bool _NeedsRebuild()
	{
		if((_Current.IsStrict != _Target.IsStrict) || (_Current.IsWithoutRowId != _Target.IsWithoutRowId)) { return true; }

		List<SqliteColumnDefinition> current = _Current.Columns.Where(m => _Kept.Any(n => n.Current == m)).ToList();
		List<SqliteColumnDefinition> target = _Target.Columns.Where(m => _Kept.Any(n => n.Target == m)).ToList();
		for(int i = 0; i < target.Count; i++)
		{
			if(_Kept.First(m => m.Target == target[i]).Current != current[i]) { return true; }
		}
		if(_Kept.Any(m => !string.Equals(m.Current._GetAttributes(), m.Target._GetAttributes(), StringComparison.Ordinal))) { return true; }

		int last = _Target.Columns.FindLastIndex(m => _Kept.Any(n => n.Target == m));
		if(_Added.Any(m => _Target.Columns.IndexOf(m) < last)) { return true; }

		if(_PrimaryKey(_Current) != _PrimaryKey(_Target)) { return true; }
		if(!_SameSet(_Current.Uniques.Select(m => m.ToSql()), _Target.Uniques.Select(m => m.ToSql()))) { return true; }
		if(!_SameSet(_Current.Checks.Select(m => m.ToSql()), _Target.Checks.Select(m => m.ToSql()))) { return true; }

		IEnumerable<SqliteForeignKey> fks = _Target.ForeignKeys.Where(m => !_Added.Any(n => _GetColumnForeignKey(n) == m));
		if(!_SameSet(_Current.ForeignKeys.Select(m => m.ToSql()), fks.Select(m => m.ToSql()))) { return true; }

		return (_Added.Any(m => !_CanAdd(m)) || _Dropped.Any(m => !_CanDrop(m)));
	}


	/// <summary>Qualifies the name of an index or trigger with the schema of the table.</summary>
	/// <param name="sql">CREATE INDEX or CREATE TRIGGER statement.</param>
	/// <returns>Returns the statement; in the main database it is not changed.</returns>
	private string _Qualify(string sql)
	{
		string prefix = _Target._Prefix;
		if(prefix.Length == 0) { return sql; }

		SqlToken[] tokens = _SqliteDdl._Tokens(sql);
		if(tokens.Any(m => _SqliteDdl._Is(sql, m, "INDEX"))) { return SqliteIndexDefinition.Parse(sql, _Target.Schema).GetCreateStatement(); }
		return _SqliteDdl._QualifyName(sql, "TRIGGER", prefix);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the table is rebuilt.</summary>
	internal bool _Rebuild
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statements that rename the table and its columns.</summary>
	/// <returns>Returns the statements.</returns>
	internal List<string> _GetRenames()
	{
		SqliteLanguage lang = SqliteLanguage.Instance;
		List<string> rval = [];

		string table = _Original.QualifiedName;
		if(!string.Equals(_Original.Name, _Target.Name, StringComparison.Ordinal))
		{
			rval.Add("ALTER TABLE " + table + " RENAME TO " + lang.QuoteIdentifier(_Target.Name));
			table = _Target.QualifiedName;
		}
		foreach((string Old, string New) i in _Renames)
		{
			rval.Add("ALTER TABLE " + table + " RENAME COLUMN " + lang.QuoteIdentifier(i.Old) + " TO " + lang.QuoteIdentifier(i.New));
		}

		return rval;
	}


	/// <summary>Gets the CREATE statements of indexes and triggers with the names after the renames.</summary>
	/// <param name="dependents">Statements of the existing table.</param>
	/// <returns>Returns the statements.</returns>
	internal List<string> _AdaptDependents(IEnumerable<string> dependents)
	{
		bool table = (!string.Equals(_Original.Name, _Target.Name, StringComparison.Ordinal));
		if((!table) && (_Renames.Count == 0)) { return dependents.ToList(); }

		return dependents.Select(m => _SqliteDdl._RenameIdentifiers(m, n => ((table && SqliteTableDefinition._Same(n, _Original.Name)) ? _Target.Name : _MapColumn(n)))).ToList();
	}


	/// <summary>Gets the error of the change, NULL if it can be made.</summary>
	/// <param name="dependents">Statements of the indexes and triggers after the renames.</param>
	/// <returns>Returns the error.</returns>
	internal string? _GetError(IEnumerable<string> dependents)
	{
		foreach(string i in dependents)
		{
			SqlToken[] tokens = _SqliteDdl._Tokens(i);
			if(!tokens.Take(3).Any(m => _SqliteDdl._Is(i, m, "INDEX"))) { continue; }

			SqliteIndexDefinition index;
			try { index = SqliteIndexDefinition.Parse(i); } catch(FormatException) { continue; }

			SqliteColumnDefinition? used = _Dropped.FirstOrDefault(m => index.Columns.Any(n => _SqliteDdl._Uses(n.Expression, m.Name)) || _SqliteDdl._Uses(index.Where, m.Name));
			if(used is not null)
			{
				return "sqlite:table.error.indexed".LookUp("The column $COLUMN is used by the index $INDEX. Drop or change the index first.", ("COLUMN", used.Name), ("INDEX", index.Name));
			}
		}
		return null;
	}


	/// <summary>Gets the statements that change the columns after the renames.</summary>
	/// <param name="dependents">Statements of the indexes and triggers after the renames; a rebuild creates them again.</param>
	/// <returns>Returns ALTER TABLE DROP/ADD COLUMN statements, or the statements of a rebuild without the PRAGMAs for foreign keys.</returns>
	internal List<string> _GetChanges(IEnumerable<string> dependents)
	{
		SqliteLanguage lang = SqliteLanguage.Instance;
		string table = _Target.QualifiedName;
		List<string> rval = [];

		if(!_Rebuild)
		{
			foreach(SqliteColumnDefinition i in _Dropped) { rval.Add("ALTER TABLE " + table + " DROP COLUMN " + lang.QuoteIdentifier(i.Name)); }
			foreach(SqliteColumnDefinition i in _Added)
			{
				string attributes = i._GetAttributes();
				SqliteForeignKey? fk = _GetColumnForeignKey(i);
				rval.Add("ALTER TABLE " + table + " ADD COLUMN " + lang.QuoteIdentifier(i.Name) + ((attributes.Length == 0) ? string.Empty : (" " + attributes)) +
						 ((fk is null) ? string.Empty : (" " + SqliteTableDefinition._ConstraintName(fk.Name) + fk._GetReferences())));
			}
			return rval;
		}

		string temp = (_TEMP_PREFIX + _Target.Name);
		rval.Add(_Target._GetCreateStatement(temp));

		string[] copy = _Kept.Where(m => string.IsNullOrWhiteSpace(m.Current.Generated) && string.IsNullOrWhiteSpace(m.Target.Generated))
							 .OrderBy(m => _Target.Columns.IndexOf(m.Target)).Select(m => m.Target.Name).ToArray();
		if(copy.Length > 0)
		{
			string names = SqliteTableDefinition._Names(copy);
			rval.Add("INSERT INTO " + _Target._Prefix + lang.QuoteIdentifier(temp) + " (" + names + ") SELECT " + names + " FROM " + table);
		}
		rval.Add("DROP TABLE " + table);
		rval.Add("PRAGMA legacy_alter_table = ON");
		rval.Add("ALTER TABLE " + _Target._Prefix + lang.QuoteIdentifier(temp) + " RENAME TO " + lang.QuoteIdentifier(_Target.Name));
		rval.Add("PRAGMA legacy_alter_table = OFF");
		rval.AddRange(dependents.Select(_Qualify));

		return rval;
	}
}
