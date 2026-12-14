namespace Robbiblubber.Data.Databases;

using System.Text;



/// <summary>This class creates SELECT statements for tables and views, for the explorer ("Query › SELECT").</summary>
/// <remarks><para>The statement lists all columns, one per line. With joins, the tables that the foreign keys of the table refer to
///          are joined (<see cref="SqlJoinKey"/>): with JOIN if the key columns are NOT NULL, otherwise with LEFT JOIN, so
///          every row of the table is kept once. The joined tables add their columns except the key columns; a name that is
///          already in the list gets an alias, for example <c>customer_name</c>.</para>
///          <para>The tables get short aliases from their names (<see cref="GetAlias"/>).</para></remarks>
public static class SqlSelectScript
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the initials of a name: the first letters of its words.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the initials in lower case, empty if the name has no letters.</returns>
	/// <remarks>Words are separated by characters that are no letters or digits, and by an upper case letter after a lower case
	///          letter (<c>OrderItem</c>).</remarks>
	private static string _Initials(string name)
	{
		StringBuilder rval = new();
		bool start = true;
		char prev = ' ';

		foreach(char i in name)
		{
			if(!char.IsLetterOrDigit(i)) { start = true; prev = i; continue; }

			if(start || (char.IsUpper(i) && char.IsLower(prev)))
			{
				if(char.IsLetter(i)) { rval.Append(char.ToLowerInvariant(i)); }
				start = false;
			}
			prev = i;
		}
		return rval.ToString();
	}


	/// <summary>Gets the name of a table for a FROM clause.</summary>
	/// <param name="table">Table.</param>
	/// <param name="language">Language.</param>
	/// <returns>Returns the qualified name, the quoted name if the table has no qualified name.</returns>
	private static string _Name(ICatalogItem table, ISqlLanguage language)
	{
		return ((table.QualifiedName.Length > 0) ? table.QualifiedName : language.QuoteIdentifier(table.Name));
	}


	/// <summary>Gets a name as one word: characters that are no letters or digits are replaced by underscores.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the word, for example <c>order_item</c> for <c>order item</c>.</returns>
	private static string _Word(string name)
	{
		return new string(name.Select(m => (char.IsLetterOrDigit(m) ? m : '_')).ToArray());
	}


	/// <summary>Gets a name that is not used yet.</summary>
	/// <param name="candidates">Candidates; the first that is not used is taken, otherwise the last with a number.</param>
	/// <param name="used">Used names; the result is added.</param>
	/// <returns>Returns the name.</returns>
	private static string _Unique(IReadOnlyList<string> candidates, HashSet<string> used)
	{
		foreach(string i in candidates)
		{
			if(used.Add(i)) { return i; }
		}

		for(int n = 2; ; n++)
		{
			string rval = (candidates[^1] + n.ToString(System.Globalization.CultureInfo.InvariantCulture));
			if(used.Add(rval)) { return rval; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a short alias for a table.</summary>
	/// <param name="tableName">Name of the table.</param>
	/// <param name="used">Aliases and names that are in use; the case is ignored.</param>
	/// <param name="language">Language, NULL to ignore keywords.</param>
	/// <returns>Returns the initials of the name (<c>c</c> for <c>customer</c>, <c>oi</c> for <c>order item</c> or
	///          <c>OrderItem</c>), with a number if they are in use or a keyword (<c>o2</c>).</returns>
	public static string GetAlias(string tableName, IEnumerable<string> used, ISqlLanguage? language = null)
	{
		ArgumentNullException.ThrowIfNull(tableName);
		ArgumentNullException.ThrowIfNull(used);

		string rval = _Initials(tableName);
		if(rval.Length == 0) { rval = "t"; }

		HashSet<string> taken = new(used, StringComparer.OrdinalIgnoreCase);
		if(language is not null)
		{
			foreach(string i in language.Keywords) { taken.Add(i); }
		}
		return _Unique([rval], taken);
	}


	/// <summary>Creates the SELECT statement for a table or view.</summary>
	/// <param name="table">Table or view.</param>
	/// <param name="language">Language.</param>
	/// <param name="joins">Determines if the tables that the foreign keys refer to are joined.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statement, ending with a semicolon and the lines separated by <see cref="Environment.NewLine"/>.</returns>
	/// <remarks>Referenced tables that are not found in the catalog are left out. Without joins, or if the table has no
	///          foreign keys, the columns are not qualified.</remarks>
	public static async Task<string> CreateAsync(ITableItem table, ISqlLanguage language, bool joins = false, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(language);

		IReadOnlyList<IColumnItem> columns = await table.GetColumnsAsync(cancellationToken).ConfigureAwait(false);

		// joined tables

		HashSet<string> aliases = new(StringComparer.OrdinalIgnoreCase);
		List<(ICatalogItem Table, IReadOnlyList<IColumnItem> Columns, SqlJoinKey Key, string Alias)> joined = [];
		string alias = string.Empty;

		if(joins)
		{
			alias = GetAlias(table.Name, aliases, language);
			aliases.Add(alias);

			HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
			foreach(IColumnItem i in columns)
			{
				if((i.ReferencedTable is not string name) || (!seen.Add(name))) { continue; }

				ICatalogItem? target = await table.Catalog.FindAsync(name, CatalogKind.Table, cancellationToken).ConfigureAwait(false);
				if(target is not ITableItem t) { continue; }

				IReadOnlyList<IColumnItem> targetColumns = (ReferenceEquals(t, table) ? columns : await t.GetColumnsAsync(cancellationToken).ConfigureAwait(false));
				foreach(SqlJoinKey j in SqlJoinKey.Find(columns, t, targetColumns))
				{
					string a = GetAlias(t.Name, aliases, language);
					aliases.Add(a);
					joined.Add((t, targetColumns, j, a));
				}
			}
		}

		// select list

		string qualifier = ((joined.Count > 0) ? (language.QuoteIdentifier(alias) + ".") : string.Empty);
		HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
		List<string> list = [];

		foreach(IColumnItem i in columns)
		{
			names.Add(i.Name);
			list.Add(qualifier + language.QuoteIdentifier(i.Name));
		}
		foreach((ICatalogItem t, IReadOnlyList<IColumnItem> cols, SqlJoinKey key, string a) in joined)
		{
			HashSet<string> keyColumns = new(key.ReferencedColumns, StringComparer.OrdinalIgnoreCase);
			foreach(IColumnItem i in cols)
			{
				if(keyColumns.Contains(i.Name)) { continue; }

				string column = (language.QuoteIdentifier(a) + "." + language.QuoteIdentifier(i.Name));
				string name = _Unique([i.Name, (_Word(t.Name) + "_" + i.Name), (a + "_" + i.Name)], names);
				list.Add(string.Equals(name, i.Name, StringComparison.OrdinalIgnoreCase) ? column : (column + " AS " + language.QuoteIdentifier(name)));
			}
		}

		// statement

		string nl = Environment.NewLine;
		StringBuilder rval = new();

		rval.Append("SELECT ");
		if(list.Count == 0) { rval.Append('*'); }
		rval.AppendJoin("," + nl + "       ", list).Append(nl);

		rval.Append("FROM ").Append(_Name(table, language));
		if(joined.Count > 0) { rval.Append(' ').Append(language.QuoteIdentifier(alias)); }

		foreach((ICatalogItem t, IReadOnlyList<IColumnItem> _, SqlJoinKey key, string a) in joined)
		{
			rval.Append(nl).Append(key.IsOptional ? "LEFT JOIN " : "JOIN ").Append(_Name(t, language)).Append(' ').Append(language.QuoteIdentifier(a))
				.Append(" ON ").Append(key.GetCondition(language, alias, a, true));
		}
		return rval.Append(';').ToString();
	}
}
