namespace Robbiblubber.Data.Databases;

using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class collects the pending changes of a result that is edited: changed values, new rows and deleted
///          rows.</summary>
/// <remarks><para>The rows (<see cref="Rows"/>) are the rows of the result followed by the new rows. Changes are only
///          possible where the <see cref="Target"/> allows them; otherwise an <see cref="InvalidOperationException"/> is
///          thrown.</para>
///          <para><see cref="GetStatements"/> creates the statements that write the changes, one per row and table: <c>DELETE</c>
///          first, then <c>UPDATE</c>, then <c>INSERT</c>. Each statement identifies its row by the key and must affect exactly
///          one row. <see cref="ISqlInterpreter.ApplyChangesAsync"/> executes them; afterwards the result contains the written
///          rows and the changes are cleared. Languages that implement <see cref="ISqlEditStatementSource"/> create the
///          statements themselves, for example <c>updateOne</c> in MongoDB.</para>
///          <para>Instances are not thread-safe; they are used on the thread of the user interface.</para></remarks>
public sealed class SqlTableChanges
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Rows.</summary>
	private List<SqlEditRow> _Rows;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="target">Target that describes what can be edited.</param>
	/// <exception cref="ArgumentNullException">Thrown when the target is NULL.</exception>
	public SqlTableChanges(SqlEditTarget target)
	{
		ArgumentNullException.ThrowIfNull(target);

		Target = target;
		_Rows = target.Table.Rows.Select(m => new SqlEditRow(m, target.Columns.Count)).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats a value as literal for the script of a statement.</summary>
	/// <param name="language">Language.</param>
	/// <param name="value">Value.</param>
	/// <returns>Returns the literal.</returns>
	private static string _Literal(ISqlLanguage language, object? value)
	{
		try
		{
			return language.FormatLiteral(value);
		}
		catch(NotSupportedException) { return language.FormatLiteral(Convert.ToString(value, CultureInfo.InvariantCulture)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks that a row belongs to these changes.</summary>
	/// <param name="row">Row.</param>
	/// <exception cref="ArgumentNullException">Thrown when the row is NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when the row does not belong to these changes.</exception>
	private void _Check(SqlEditRow row)
	{
		ArgumentNullException.ThrowIfNull(row);
		if(!_Rows.Contains(row)) { throw new ArgumentException("The row does not belong to these changes.", nameof(row)); }
	}


	/// <summary>Creates a statement.</summary>
	/// <param name="language">Language.</param>
	/// <param name="row">Row.</param>
	/// <param name="table">Table.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="ordinals">Positions of the columns that are written.</param>
	/// <returns>Returns the statement.</returns>
	private SqlEditStatement _CreateStatement(ISqlLanguage language, SqlEditRow row, SqlEditTable table, SqlEditRowState kind, IReadOnlyList<int> ordinals)
	{
		if(language is ISqlEditStatementSource source) { return source.CreateEditStatement(this, row, table, kind, ordinals); }

		string prefix = (string.IsNullOrEmpty(language.DefaultBindPrefixes) ? "@" : language.DefaultBindPrefixes[..1]);
		StringBuilder text = new();
		StringBuilder script = new();
		List<KeyValuePair<string, object?>> parameters = [];

		void append(string s)
		{
			text.Append(s);
			script.Append(s);
		}

		void value(object? v)
		{
			string name = (prefix + "p" + parameters.Count.ToString(CultureInfo.InvariantCulture));
			parameters.Add(new(name, v));
			text.Append(name);
			script.Append(_Literal(language, v));
		}

		string column(int ordinal)
		{
			return language.QuoteIdentifier(Target.Columns[ordinal].BaseColumn!);
		}

		bool checks = false;
		void where(Func<int, object?> key, IEnumerable<int> compared)
		{
			append(" WHERE ");
			List<int> ordinals = table.KeyOrdinals.ToList();
			if(CheckOriginalValues)
			{
				List<int> more = compared.Where(m => (!ordinals.Contains(m)) && _IsComparable(language, m, key(m))).Distinct().ToList();
				checks = (more.Count > 0);
				ordinals.AddRange(more);
			}
			for(int i = 0; i < ordinals.Count; i++)
			{
				int k = ordinals[i];
				if(i > 0) { append(" AND "); }
				append(column(k));

				object? v = key(k);
				if(v is null) { append(" IS NULL"); }
				else
				{
					append(" = ");
					value(v);
				}
			}
			if(table.LimitClause is not null) { append(" " + table.LimitClause); }
		}

		switch(kind)
		{
			case SqlEditRowState.DELETED:
				append("DELETE FROM " + table.Name);
				where(m => row.Original![m], table.Ordinals);
				break;
			case SqlEditRowState.MODIFIED:
				append("UPDATE " + table.Name + " SET ");
				for(int i = 0; i < ordinals.Count; i++)
				{
					if(i > 0) { append(", "); }
					append(column(ordinals[i]) + " = ");
					value(row[ordinals[i]]);
				}
				where(m => row.Original![m], ordinals);
				break;
			default:
				append("INSERT INTO " + table.Name);
				if(ordinals.Count == 0) { append(" DEFAULT VALUES"); }
				else
				{
					append(" (" + string.Join(", ", ordinals.Select(column)) + ") VALUES (");
					for(int i = 0; i < ordinals.Count; i++)
					{
						if(i > 0) { append(", "); }
						value(row[ordinals[i]]);
					}
					append(")");
				}
				break;
		}

		List<int> returns = ((kind == SqlEditRowState.DELETED) ? [] : table.Ordinals.ToList());
		bool returning = ((returns.Count > 0) && language.SupportsReturning);
		if(returning) { append(" RETURNING " + string.Join(", ", returns.Select(column))); }

		string? query = null;
		bool atOnce = false;
		List<KeyValuePair<string, object?>> queryParameters = [];
		if((returns.Count > 0) && (!returning) && ((kind == SqlEditRowState.MODIFIED) || table.KeyOrdinals.All(m => row.IsChanged(m) && (row[m] is not null))))
		{
			StringBuilder q = new("SELECT " + string.Join(", ", returns.Select(column)) + " FROM " + table.Name + " WHERE ");
			for(int i = 0; i < table.KeyOrdinals.Count; i++)
			{
				int k = table.KeyOrdinals[i];
				if(i > 0) { q.Append(" AND "); }
				q.Append(column(k));
				if(row[k] is null) { q.Append(" IS NULL"); }
				else
				{
					string name = (prefix + "p" + queryParameters.Count.ToString(CultureInfo.InvariantCulture));
					queryParameters.Add(new(name, row[k]));
					q.Append(" = ").Append(name);
				}
			}
			if(table.LimitClause is not null) { q.Append(' ').Append(table.LimitClause); }
			query = q.ToString();
		}
		else if((returns.Count > 0) && (!returning) && (kind == SqlEditRowState.INSERTED) && (table.InsertedKeyExpression is not null) &&
				(table.KeyOrdinals.Count == 1) && (row[table.KeyOrdinals[0]] is null))
		{
			query = ("SELECT " + string.Join(", ", returns.Select(column)) + " FROM " + table.Name + " WHERE " + column(table.KeyOrdinals[0]) + " = " +
					 table.InsertedKeyExpression);
			atOnce = true;
		}

		return new SqlEditStatement(row, table, kind, text.ToString(), parameters, script.ToString(), returning, returns, query, queryParameters, checks, atOnce,
									returns.Select(column).ToList());
	}


	/// <summary>Determines if a column is compared with its original value in the <c>WHERE</c> clause.</summary>
	/// <param name="language">Language.</param>
	/// <param name="ordinal">Ordinal of the column.</param>
	/// <param name="value">Original value.</param>
	/// <returns>Returns TRUE if the column is editable, the language can compare it (<see cref="ISqlLanguage.IsComparable"/>)
	///          and the value is no binary or floating point value, otherwise returns FALSE.</returns>
	private bool _IsComparable(ISqlLanguage language, int ordinal, object? value)
	{
		SqlEditColumn c = Target.Columns[ordinal];
		if((c.Restriction != SqlEditRestriction.NONE) || (c.BaseColumn is null)) { return false; }

		return (language.IsComparable(c.Column) && (value is not (byte[] or float or double)));
	}


	/// <summary>Raises the <see cref="Changed"/> event.</summary>
	private void _OnChanged()
	{
		Changed?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Takes over applied statements: the result receives the written rows, applied rows lose their changes.</summary>
	/// <param name="applied">Applied statements with the values they returned (in the order of
	///                       <see cref="SqlEditStatement.ReturnOrdinals"/>), NULL if nothing was returned.</param>
	/// <param name="all">Statements that have been created for the apply.</param>
	internal void _Complete(IReadOnlyList<(SqlEditStatement Statement, object?[]? Values)> applied, IReadOnlyList<SqlEditStatement> all)
	{
		HashSet<SqlEditStatement> done = applied.Select(m => m.Statement).ToHashSet();
		HashSet<SqlEditRow> rows = all.GroupBy(m => m.Row).Where(m => m.All(done.Contains)).Select(m => m.Key).ToHashSet();
		Dictionary<SqlEditRow, object?[]> values = [];

		foreach((SqlEditStatement s, object?[]? v) in applied)
		{
			if(!rows.Contains(s.Row)) { continue; }
			if(!values.TryGetValue(s.Row, out object?[]? current)) { values[s.Row] = current = s.Row.GetValues(); }
			if(v is null) { continue; }

			for(int i = 0; (i < s.ReturnOrdinals.Count) && (i < v.Length); i++) { current[s.ReturnOrdinals[i]] = v[i]; }
		}

		List<object?[]> table = [];
		List<SqlEditRow> list = [];
		foreach(SqlEditRow i in _Rows)
		{
			if(!rows.Contains(i))
			{
				if(i.Original is null) { continue; }
				table.Add((object?[]) i.Original);
				list.Add(i);
				continue;
			}
			if(i.State == SqlEditRowState.DELETED) { continue; }
			if(i.State == SqlEditRowState.INSERTED) { continue; }

			object?[] v = values[i];
			table.Add(v);
			list.Add(new SqlEditRow(v, Target.Columns.Count));
		}

		foreach(SqlEditRow i in _Rows.Where(m => (m.State == SqlEditRowState.INSERTED) && rows.Contains(m)))
		{
			object?[] v = values[i];
			table.Add(v);
			list.Add(new SqlEditRow(v, Target.Columns.Count));
		}
		list.AddRange(_Rows.Where(m => (m.State == SqlEditRowState.INSERTED) && (!rows.Contains(m))));

		Target.Table._SetRows(table);
		_Rows = list;
		_OnChanged();
	}


	/// <summary>Creates the query that reads a row of a table by its original key values.</summary>
	/// <param name="language">Language.</param>
	/// <param name="row">Row.</param>
	/// <param name="table">Table.</param>
	/// <returns>Returns the query and its parameters, NULL if the row is new or the table has no key.</returns>
	internal (string Query, IReadOnlyList<KeyValuePair<string, object?>> Parameters)? _GetRowQuery(ISqlLanguage language, SqlEditRow row, SqlEditTable table)
	{
		if((row.Original is null) || (table.KeyOrdinals.Count == 0)) { return null; }
		if(language is ISqlEditStatementSource source) { return source.CreateRowQuery(this, row, table); }

		string prefix = (string.IsNullOrEmpty(language.DefaultBindPrefixes) ? "@" : language.DefaultBindPrefixes[..1]);
		string column(int ordinal) => language.QuoteIdentifier(Target.Columns[ordinal].BaseColumn!);
		List<KeyValuePair<string, object?>> parameters = [];
		StringBuilder q = new("SELECT " + string.Join(", ", table.Ordinals.Select(column)) + " FROM " + table.Name + " WHERE ");
		for(int i = 0; i < table.KeyOrdinals.Count; i++)
		{
			int k = table.KeyOrdinals[i];
			if(i > 0) { q.Append(" AND "); }
			q.Append(column(k));
			if(row.Original[k] is null) { q.Append(" IS NULL"); }
			else
			{
				string name = (prefix + "p" + parameters.Count.ToString(CultureInfo.InvariantCulture));
				parameters.Add(new(name, row.Original[k]));
				q.Append(" = ").Append(name);
			}
		}
		if(table.LimitClause is not null) { q.Append(' ').Append(table.LimitClause); }
		return (q.ToString(), parameters);
	}


	/// <summary>Raises the <see cref="Changed"/> event after the errors of rows have changed.</summary>
	internal void _ErrorsChanged()
	{
		_OnChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the rows or their values have changed.</summary>
	public event EventHandler? Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the target that describes what can be edited.</summary>
	public SqlEditTarget Target
	{
		get;
	}


	/// <summary>Gets the rows: the rows of the result followed by the new rows.</summary>
	public IReadOnlyList<SqlEditRow> Rows
	{
		get { return _Rows; }
	}


	/// <summary>Gets or sets if <c>UPDATE</c> and <c>DELETE</c> statements also compare original values, so that a row that has
	///          been changed since it has been read is not overwritten (optimistic check); the default is TRUE.</summary>
	/// <remarks><c>UPDATE</c> compares the changed columns, <c>DELETE</c> all columns of the table in the result. Key columns are
	///          compared anyway; binary and floating-point columns are not compared, because their values may not compare equal
	///          after a round trip. NULL is compared with <c>IS NULL</c>.</remarks>
	public bool CheckOriginalValues
	{
		get; set;
	} = true;


	/// <summary>Gets if there are pending changes.</summary>
	public bool HasChanges
	{
		get { return _Rows.Any(m => m.HasChanges); }
	}


	/// <summary>Gets the number of rows with pending changes.</summary>
	public int ChangeCount
	{
		get { return _Rows.Count(m => m.HasChanges); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Compares two values of a cell; binary values are compared by their bytes.</summary>
	/// <param name="a">Value.</param>
	/// <param name="b">Value.</param>
	/// <returns>Returns TRUE if the values are equal, otherwise returns FALSE.</returns>
	public static bool AreEqual(object? a, object? b)
	{
		if((a is DBNull) || (a is null)) { return ((b is null) || (b is DBNull)); }
		if((b is null) || (b is DBNull)) { return false; }
		if((a is byte[] x) && (b is byte[] y)) { return x.AsSpan().SequenceEqual(y); }
		return a.Equals(b);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the value of a cell.</summary>
	/// <param name="row">Row.</param>
	/// <param name="ordinal">Position of the column.</param>
	/// <param name="value">Value, NULL for <c>NULL</c>.</param>
	/// <returns>Returns TRUE if the row has changed, otherwise returns FALSE.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the row is NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when the row does not belong to these changes.</exception>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the position is invalid.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the cell cannot be edited.</exception>
	public bool SetValue(SqlEditRow row, int ordinal, object? value)
	{
		_Check(row);
		ArgumentOutOfRangeException.ThrowIfNegative(ordinal);
		ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(ordinal, Target.Columns.Count);

		SqlEditColumn c = Target.Columns[ordinal];
		if(!c.IsEditable) { throw new InvalidOperationException(SqlEditTarget.GetText(c.Restriction)); }
		if(row.State == SqlEditRowState.DELETED) { throw new InvalidOperationException("The row is deleted."); }
		if((row.State == SqlEditRowState.INSERTED) && (!ReferenceEquals(c.Table, Target.InsertTable)))
		{
			throw new InvalidOperationException("The column does not belong to the table rows are inserted into.");
		}
		if(value is DBNull) { value = null; }

		if(!row._Set(ordinal, value)) { return false; }
		_OnChanged();
		return true;
	}


	/// <summary>Reverts the value of a cell.</summary>
	/// <param name="row">Row.</param>
	/// <param name="ordinal">Position of the column.</param>
	/// <returns>Returns TRUE if the row has changed, otherwise returns FALSE.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the row is NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when the row does not belong to these changes.</exception>
	public bool RevertValue(SqlEditRow row, int ordinal)
	{
		_Check(row);
		if((row.State == SqlEditRowState.DELETED) || (!row._RevertValue(ordinal))) { return false; }
		_OnChanged();
		return true;
	}


	/// <summary>Reverts all changes of a row; a new row is removed.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns TRUE if the row has changed, otherwise returns FALSE.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the row is NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when the row does not belong to these changes.</exception>
	public bool RevertRow(SqlEditRow row)
	{
		_Check(row);
		if(row.State == SqlEditRowState.INSERTED) { _Rows.Remove(row); }
		else if(row.HasChanges) { row._Revert(); }
		else { return false; }

		_OnChanged();
		return true;
	}


	/// <summary>Adds a new row at the end.</summary>
	/// <returns>Returns the row; no value is set.</returns>
	/// <exception cref="InvalidOperationException">Thrown when rows cannot be inserted.</exception>
	public SqlEditRow AddRow()
	{
		if(!Target.CanInsert) { throw new InvalidOperationException("databases:edit.error.insert".LookUp("Rows cannot be inserted into this result.")); }

		SqlEditRow rval = new(null, Target.Columns.Count);
		_Rows.Add(rval);
		_OnChanged();
		return rval;
	}


	/// <summary>Marks a row as deleted; a new row is removed.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns TRUE if the row has changed, otherwise returns FALSE.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the row is NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when the row does not belong to these changes.</exception>
	/// <exception cref="InvalidOperationException">Thrown when rows cannot be deleted.</exception>
	public bool DeleteRow(SqlEditRow row)
	{
		_Check(row);
		if(row.State == SqlEditRowState.INSERTED)
		{
			_Rows.Remove(row);
			_OnChanged();
			return true;
		}
		if(!Target.CanDelete) { throw new InvalidOperationException("databases:edit.error.delete".LookUp("Rows cannot be deleted from this result.")); }
		if(row.State == SqlEditRowState.DELETED) { return false; }

		row._SetDeleted(true);
		_OnChanged();
		return true;
	}


	/// <summary>Clears the deletion mark of a row; its changed values are kept.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns TRUE if the row has changed, otherwise returns FALSE.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the row is NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when the row does not belong to these changes.</exception>
	public bool RestoreRow(SqlEditRow row)
	{
		_Check(row);
		if(row.State != SqlEditRowState.DELETED) { return false; }

		row._SetDeleted(false);
		_OnChanged();
		return true;
	}


	/// <summary>Takes over the current values of a row from the database, for example after a conflict (see
	///          <see cref="SqlEditRow.IsConflict"/>): the values of the columns of a table become the original values, so that the
	///          optimistic check compares with them.</summary>
	/// <param name="row">Row.</param>
	/// <param name="table">Table whose columns are taken over.</param>
	/// <param name="current">Current values by the positions of the result (only the columns of the table are used), NULL if the
	///                       row does not exist anymore: it is removed from the result and its changes are discarded.</param>
	/// <param name="keepChanges">Determines if the changed values are kept, so that the next apply overwrites the row; otherwise
	///                           the changes of the columns of the table are discarded and a deletion mark is cleared.</param>
	/// <returns>Returns TRUE if the row has changed, FALSE if it is new.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the row or the table is NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when the row does not belong to these changes.</exception>
	public bool Rebase(SqlEditRow row, SqlEditTable table, object?[]? current, bool keepChanges)
	{
		_Check(row);
		ArgumentNullException.ThrowIfNull(table);
		if(row.Original is not object?[] original) { return false; }

		if(current is null)
		{
			_Rows.Remove(row);
			Target.Table._SetRows(Target.Table.Rows.Where(m => !ReferenceEquals(m, original)).ToList());
		}
		else { row._Rebase(current, table.Ordinals, keepChanges); }
		_OnChanged();
		return true;
	}


	/// <summary>Takes over all values of a row that has been written outside of these changes, for example by a command that
	///          replaced a document: the values become the original values and the changes of the row are discarded.</summary>
	/// <param name="row">Row; it must not be new.</param>
	/// <param name="current">Current values, by the positions of the result; NULL if the row does not exist anymore: it is
	///                       removed from the result.</param>
	/// <returns>Returns TRUE if the row has been taken over, FALSE if it is new.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the row is NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when the row does not belong to these changes or the number of values does not
	///                                      match the columns.</exception>
	public bool RefreshRow(SqlEditRow row, IReadOnlyList<object?>? current)
	{
		_Check(row);
		if(row.Original is not object?[] original) { return false; }

		if(current is null)
		{
			_Rows.Remove(row);
			Target.Table._SetRows(Target.Table.Rows.Where(m => !ReferenceEquals(m, original)).ToList());
		}
		else
		{
			if(current.Count != Target.Columns.Count) { throw new ArgumentException("The number of values does not match the columns.", nameof(current)); }
			row._Rebase(current.ToArray(), Enumerable.Range(0, current.Count).ToArray(), false);
		}
		_OnChanged();
		return true;
	}


	/// <summary>Adds a row that has been written outside of these changes, for example by a command that inserted a document: it
	///          is added to the result as an unchanged row.</summary>
	/// <param name="values">Values, by the positions of the result.</param>
	/// <returns>Returns the row.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the values are NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when the number of values does not match the columns.</exception>
	/// <remarks>The row comes after the rows of the result and before the new rows that have not been applied yet.</remarks>
	public SqlEditRow AddExistingRow(IReadOnlyList<object?> values)
	{
		ArgumentNullException.ThrowIfNull(values);
		if(values.Count != Target.Columns.Count) { throw new ArgumentException("The number of values does not match the columns.", nameof(values)); }

		object?[] v = values.ToArray();
		SqlEditRow rval = new(v, Target.Columns.Count);
		int n = _Rows.FindIndex(m => m.Original is null);
		if(n < 0) { _Rows.Add(rval); } else { _Rows.Insert(n, rval); }
		Target.Table._SetRows([.. Target.Table.Rows, v]);
		_OnChanged();
		return rval;
	}


	/// <summary>Discards all changes.</summary>
	public void Discard()
	{
		if(!_Rows.Any(m => m.HasChanges || (m.Error is not null))) { return; }

		_Rows.RemoveAll(m => m.State == SqlEditRowState.INSERTED);
		foreach(SqlEditRow i in _Rows) { i._Revert(); }
		_OnChanged();
	}


	/// <summary>Determines if a column is compared with its original value, so that a row that has been changed since it has been
	///          read is not overwritten (<see cref="CheckOriginalValues"/>).</summary>
	/// <remarks>For languages that create the statements themselves (<see cref="ISqlEditStatementSource"/>); the SQL statements use
	///          the same rule.</remarks>
	/// <param name="language">Language.</param>
	/// <param name="ordinal">Ordinal of the column.</param>
	/// <param name="value">Original value.</param>
	/// <returns>Returns TRUE if original values are compared, the column is editable, the language can compare it
	///          (<see cref="ISqlLanguage.IsComparable"/>) and the value is no binary or floating point value, otherwise returns
	///          FALSE.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the language is NULL.</exception>
	public bool IsCompared(ISqlLanguage language, int ordinal, object? value)
	{
		ArgumentNullException.ThrowIfNull(language);
		return (CheckOriginalValues && _IsComparable(language, ordinal, value));
	}


	/// <summary>Creates the statements that write the changes.</summary>
	/// <param name="language">Language.</param>
	/// <returns>Returns the statements: <c>DELETE</c> first, then <c>UPDATE</c>, then <c>INSERT</c>, each in the order of the
	///          rows; an <c>UPDATE</c> per table for rows with columns of several tables.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the language is NULL.</exception>
	public IReadOnlyList<SqlEditStatement> GetStatements(ISqlLanguage language)
	{
		ArgumentNullException.ThrowIfNull(language);

		List<SqlEditStatement> rval = [];
		foreach(SqlEditRow i in _Rows.Where(m => m.State == SqlEditRowState.DELETED))
		{
			rval.Add(_CreateStatement(language, i, Target.InsertTable!, SqlEditRowState.DELETED, []));
		}

		foreach(SqlEditRow i in _Rows.Where(m => m.State == SqlEditRowState.MODIFIED))
		{
			foreach(IGrouping<SqlEditTable, int> j in Enumerable.Range(0, i.Count).Where(i.IsChanged).GroupBy(m => Target.Columns[m].Table!))
			{
				rval.Add(_CreateStatement(language, i, j.Key, SqlEditRowState.MODIFIED, j.ToList()));
			}
		}

		foreach(SqlEditRow i in _Rows.Where(m => m.State == SqlEditRowState.INSERTED))
		{
			rval.Add(_CreateStatement(language, i, Target.InsertTable!, SqlEditRowState.INSERTED, Enumerable.Range(0, i.Count).Where(i.IsChanged).ToList()));
		}
		return rval;
	}


	/// <summary>Creates a script of the statements that write the changes, with literals instead of parameters.</summary>
	/// <param name="language">Language.</param>
	/// <returns>Returns the script, one statement per line, each terminated with <c>;</c>; an empty string if there are no
	///          changes.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the language is NULL.</exception>
	public string GetScript(ISqlLanguage language)
	{
		return string.Concat(GetStatements(language).Select(m => m.Script + ";" + Environment.NewLine));
	}
}
