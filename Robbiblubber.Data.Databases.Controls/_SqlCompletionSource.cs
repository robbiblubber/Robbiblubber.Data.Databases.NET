namespace Robbiblubber.Data.Databases.Controls;

using System.Globalization;
using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Spellbook.Controls;



/// <summary>This class provides the auto completion items of a <see cref="SqlEditor"/>.</summary>
/// <remarks><para>The source analyzes the position with <see cref="SqlCompletionAnalyzer"/> on the UI thread, looks up tables,
///          columns and other objects in the <see cref="SqlEditor.CatalogCache"/> of the editor and creates the items on the UI
///          thread again, because the images are added to the image list of the editor.</para>
///          <para>Items are ranked by kind: join conditions first, then the columns of the tables in scope, aliases, tables,
///          functions and keywords. Within a rank the items are sorted by name.</para>
///          <para>A space only opens the list where a name is expected without typing a letter first: after <c>FROM</c>,
///          <c>JOIN</c>, <c>ON</c>, <c>SET</c>, <c>USE</c>, <c>WHERE</c>, <c>AND</c>, <c>OR</c>, <c>HAVING</c> or
///          before a data type. A space also accepts the selected item without typed text if the list has been opened with the
///          shortcut keys (<see cref="SqlEditor._CompletionInvoked"/>).</para>
///          <para>After a <c>USE</c> statement unqualified names of tables, views and routines belong to its database
///          (<see cref="SqlCompletionContext.Database"/>). Without one in the script, they belong to the database that the
///          connection of the editor currently uses (<see cref="SqlEditor.CurrentDatabase"/>), for example after a <c>USE</c>
///          that has been executed before, if it is not the default database of the connection. Schemas of this database are
///          preferred for qualified names (<c>dbo.</c> on SQL Server).</para>
///          <para>A language that provides its own auto completion (<see cref="ISqlCompletionSource"/>) is asked instead of the
///          analyzer; its items are shown as they are.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SqlCompletionSource: IAutoCompletionSource
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Rank of join conditions.</summary>
	private const int _RANK_JOIN = 0;

	/// <summary>Rank of columns, tables related by foreign keys and common table expressions.</summary>
	private const int _RANK_FIRST = 1;

	/// <summary>Rank of aliases.</summary>
	private const int _RANK_ALIAS = 2;

	/// <summary>Rank of tables, views, columns of enclosing queries and data types.</summary>
	private const int _RANK_OBJECT = 3;

	/// <summary>Rank of functions.</summary>
	private const int _RANK_FUNCTION = 4;

	/// <summary>Rank of schemas.</summary>
	private const int _RANK_SCHEMA = 5;

	/// <summary>Rank of system objects.</summary>
	private const int _RANK_SYSTEM = 6;

	/// <summary>Rank of keywords in lists with other items.</summary>
	private const int _RANK_KEYWORD = 7;

	/// <summary>Maximum number of tables whose columns are loaded to find tables that refer to the tables in scope.</summary>
	private const int _MAX_RELATED_TABLES = 500;

	/// <summary>Maximum nesting of common table expressions and subqueries that is followed for <c>*</c>.</summary>
	private const int _MAX_DEPTH = 8;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Editor.</summary>
	private readonly SqlEditor _Editor;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="editor">Editor.</param>
	internal _SqlCompletionSource(SqlEditor editor)
	{
		_Editor = editor;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Applies the keyword case to a word.</summary>
	/// <param name="word">Word.</param>
	/// <param name="keywordCase">Keyword case.</param>
	/// <param name="typed">Typed text.</param>
	/// <returns>Returns the word in the case.</returns>
	private static string _Case(string word, SqlKeywordCase keywordCase, string typed)
	{
		if(keywordCase == SqlKeywordCase.AS_TYPED)
		{
			keywordCase = ((typed.Any(char.IsLower) && (!typed.Any(char.IsUpper))) ? SqlKeywordCase.LOWER : SqlKeywordCase.UPPER);
		}
		return ((keywordCase == SqlKeywordCase.LOWER) ? word.ToLowerInvariant() : word.ToUpperInvariant());
	}


	/// <summary>Gets the description of a column.</summary>
	/// <param name="table">Name of the table.</param>
	/// <param name="column">Column.</param>
	/// <returns>Returns the description.</returns>
	internal static string _DescribeColumn(string table, IColumnItem column)
	{
		StringBuilder rval = new();

		rval.Append(table).Append('.').Append(column.Name);
		if(column.DataType.Length > 0) { rval.Append('\n').Append(column.DataType); }
		if(column.Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY)) { rval.Append(" PRIMARY KEY"); }
		if(column.Flags.HasFlag(CatalogItemFlag.NOT_NULL)) { rval.Append(" NOT NULL"); }
		if(column.Default is not null) { rval.Append("\nDEFAULT ").Append(column.Default); }
		if(column.ReferencedTable is not null)
		{
			rval.Append("\n→ ").Append(column.ReferencedTable);
			if(column.ReferencedColumn is not null) { rval.Append('.').Append(column.ReferencedColumn); }
		}
		return rval.ToString();
	}


	/// <summary>Gets the description of a built-in function.</summary>
	/// <param name="language">Language.</param>
	/// <param name="name">Function name.</param>
	/// <returns>Returns the signatures and the description of the first one, NULL if the function has no signatures.</returns>
	private static string? _DescribeFunction(ISqlLanguage language, string name)
	{
		IReadOnlyList<SqlFunctionSignature> signatures = language.GetSignatures(name);
		if(signatures.Count == 0) { return null; }

		StringBuilder rval = new();
		rval.AppendJoin('\n', signatures);
		if(signatures[0].Description is not null) { rval.Append("\n\n").Append(signatures[0].Description); }

		return rval.ToString();
	}


	/// <summary>Returns if a built-in function is called with parentheses.</summary>
	/// <param name="language">Language.</param>
	/// <param name="name">Function name.</param>
	/// <returns>Returns FALSE if a signature of the function has no parentheses, for example <c>SYSDATE</c> in Oracle, otherwise
	///          returns TRUE.</returns>
	private static bool _HasParentheses(ISqlLanguage language, string name)
	{
		return language.GetSignatures(name).All(m => m.HasParentheses);
	}


	/// <summary>Returns if two names are equal, ignoring the case.</summary>
	/// <param name="a">First name.</param>
	/// <param name="b">Second name.</param>
	/// <returns>Returns TRUE if the names are equal, otherwise returns FALSE.</returns>
	private static bool _Same(string? a, string? b)
	{
		return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
	}


	/// <summary>Gets the kind of an entry.</summary>
	/// <param name="entry">Entry.</param>
	/// <returns>Returns the kind.</returns>
	private static _SqlCompletionItemKind _GetKind(_SqlCompletionEntry entry)
	{
		if(entry.IsFunction) { return _SqlCompletionItemKind.FUNCTION; }

		return entry.Image switch
		{
			"keyword" => _SqlCompletionItemKind.KEYWORD,
			"column" or IColumnItem => _SqlCompletionItemKind.COLUMN,
			"table" or ICatalogItem => _SqlCompletionItemKind.NAME,
			_ => _SqlCompletionItemKind.OTHER
		};
	}


	/// <summary>Gets the table whose alias the word at the cursor may be, for example after a table in a FROM clause.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns the name of the table, NULL if the word cannot be the alias of a table. The analyzer offers <c>AS</c>
	///          exactly where an alias may follow; in a FROM clause, the table is the last one before the word.</returns>
	internal static string? _GetAliasTable(SqlCompletionContext context)
	{
		if((context.Kinds != SqlCompletionKinds.KEYWORDS) || (context.Qualifier.Count > 0) || (!context.Keywords.Contains("AS"))) { return null; }

		return context.Tables.Where(m => (!m.IsOuter) && (m.Alias is null) && (m.Position < context.ReplaceStart))
							 .MaxBy(m => m.Position)?.Name;
	}


	/// <summary>Finds a table or view.</summary>
	/// <param name="cache">Catalog cache.</param>
	/// <param name="database">Database that unqualified names belong to (<see cref="_GetDatabaseAsync"/>), NULL for none.</param>
	/// <param name="parts">Parts of the name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the table or view, NULL if there is none. A name is looked up in the database first: an unqualified name in
	///          all its schemas, a qualified one (<c>schema.table</c>) below the database.</returns>
	private static async ValueTask<ICatalogItem?> _FindRelationAsync(SqlCatalogCache cache, ICatalogItem? database, IReadOnlyList<string> parts,
																	 CancellationToken cancellationToken)
	{
		if((database is not null) && (parts.Count == 1) &&
		   (await cache.FindObjectWithinAsync(database, parts[0], SqlCatalogCache.IsRelation, cancellationToken).ConfigureAwait(false) is ICatalogItem rval))
		{
			return rval;
		}
		if((database is not null) && (parts.Count > 1) &&
		   (await cache.FindObjectAsync([database.Name, .. parts], SqlCatalogCache.IsRelation, cancellationToken).ConfigureAwait(false) is ICatalogItem qualified))
		{
			return qualified;
		}
		return await cache.FindObjectAsync(parts, SqlCatalogCache.IsRelation, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Finds a container named by a qualifier.</summary>
	/// <param name="cache">Catalog cache.</param>
	/// <param name="database">Database that unqualified names belong to, NULL for none.</param>
	/// <param name="qualifier">Qualifier.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the container, NULL if there is none. A schema of the database is preferred to schemas of the same name
	///          in other databases.</returns>
	private static async ValueTask<ICatalogItem?> _FindContainerAsync(SqlCatalogCache cache, ICatalogItem? database, IReadOnlyList<string> qualifier,
																	  CancellationToken cancellationToken)
	{
		if((database is not null) && (qualifier.Count > 0) &&
		   (await cache.FindContainerAsync([database.Name, .. qualifier], cancellationToken).ConfigureAwait(false) is ICatalogItem rval))
		{
			return rval;
		}
		return await cache.FindContainerAsync(qualifier, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the database that unqualified names belong to.</summary>
	/// <param name="cache">Catalog cache.</param>
	/// <param name="context">Context.</param>
	/// <param name="current">Database that the connection of the editor currently uses (<see cref="SqlEditor.CurrentDatabase"/>),
	///                       NULL if it is unknown.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the database that a <c>USE</c> statement in the script selects (<see cref="SqlCompletionContext.Database"/>);
	///          without one, the current database of the editor if it is a database of the catalog that is not the default
	///          database of the connection (<see cref="CatalogItemFlag.ON_DEMAND"/>). Returns NULL if unqualified names belong to
	///          the default database of the connection.</returns>
	private static async ValueTask<ICatalogItem?> _GetDatabaseAsync(SqlCatalogCache cache, SqlCompletionContext context, string? current,
																	 CancellationToken cancellationToken)
	{
		if(context.Database is not null) { return await cache.FindContainerAsync([context.Database], cancellationToken).ConfigureAwait(false); }
		if(string.IsNullOrWhiteSpace(current)) { return null; }

		current = current.Trim();
		foreach(ICatalogItem i in await cache.GetContainersAsync(cancellationToken).ConfigureAwait(false))
		{
			if(SqlCatalogCache.IsKind(i, CatalogKind.Database) && i.Flags.HasFlag(CatalogItemFlag.ON_DEMAND) &&
			   string.Equals(i.Name, current, StringComparison.OrdinalIgnoreCase))
			{
				return i;
			}
		}
		return null;
	}


	/// <summary>Gets the word before a position, skipping white space.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the word in upper case, empty if the position is not preceded by a word.</returns>
	private static string _GetPreviousWord(string text, int position)
	{
		int end = Math.Clamp(position, 0, text.Length);
		while((end > 0) && char.IsWhiteSpace(text[end - 1])) { end--; }

		int start = end;
		while((start > 0) && (char.IsLetterOrDigit(text[start - 1]) || (text[start - 1] == '_'))) { start--; }

		return text[start..end].ToUpperInvariant();
	}


	/// <summary>Returns if a context opens the list after a space.</summary>
	/// <param name="context">Context.</param>
	/// <param name="text">Text that has been analyzed.</param>
	/// <returns>Returns TRUE if objects, join conditions, only columns, only data types or only schemas and databases are expected,
	///          or if columns fit right after <c>WHERE</c>, <c>AND</c>, <c>OR</c> or <c>HAVING</c>; otherwise returns FALSE.</returns>
	private static bool _OpensOnSpace(SqlCompletionContext context, string text)
	{
		if(context.IsQuoted || (context.Prefix.Length > 0) || (context.Qualifier.Count > 0)) { return false; }

		SqlCompletionKinds kinds = context.Kinds;
		if(((kinds & (SqlCompletionKinds.TABLES | SqlCompletionKinds.VIEWS | SqlCompletionKinds.JOINS | SqlCompletionKinds.PROCEDURES)) != 0) ||
		   (kinds == SqlCompletionKinds.COLUMNS) || (kinds == SqlCompletionKinds.DATA_TYPES) || (kinds == SqlCompletionKinds.SCHEMAS))
		{
			return true;
		}
		return (((kinds & SqlCompletionKinds.COLUMNS) != 0) && (_GetPreviousWord(text, context.ReplaceStart) is "WHERE" or "AND" or "OR" or "HAVING"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns of a table reference.</summary>
	/// <param name="cache">Catalog cache, NULL if there is none.</param>
	/// <param name="table">Table reference.</param>
	/// <param name="database">Database that unqualified names belong to, NULL for none.</param>
	/// <param name="depth">Nesting depth.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns with their catalog items; the item is NULL for columns of common table expressions and
	///          subqueries.</returns>
	private async Task<List<(string Name, IColumnItem? Item)>> _GetColumnsAsync(SqlCatalogCache? cache, SqlTableReference table, ICatalogItem? database, int depth,
																				CancellationToken cancellationToken)
	{
		List<(string Name, IColumnItem? Item)> rval = [];

		if(table.Source == SqlTableSource.TABLE)
		{
			if(cache is null) { return rval; }

			ICatalogItem? item = await _FindRelationAsync(cache, database, table.Parts, cancellationToken).ConfigureAwait(false);
			if(item is null) { return rval; }

			foreach(IColumnItem i in await cache.GetColumnsAsync(item, cancellationToken).ConfigureAwait(false)) { rval.Add((i.Name, i)); }
			return rval;
		}

		if(table.Columns is not null)
		{
			foreach(string i in table.Columns) { rval.Add((i, null)); }
		}
		if(depth < _MAX_DEPTH)
		{
			foreach(SqlTableReference i in table.StarTables)
			{
				foreach((string Name, IColumnItem? Item) j in await _GetColumnsAsync(cache, i, database, depth + 1, cancellationToken).ConfigureAwait(false))
				{
					if(!rval.Any(m => _Same(m.Name, j.Name))) { rval.Add(j); }
				}
			}
		}
		return rval;
	}


	/// <summary>Gets the catalog items of columns.</summary>
	/// <param name="columns">Columns of a table reference.</param>
	/// <returns>Returns the columns that are catalog items.</returns>
	private static List<IColumnItem> _Items(List<(string Name, IColumnItem? Item)> columns)
	{
		return columns.Select(m => m.Item).OfType<IColumnItem>().ToList();
	}


	/// <summary>Gets the join conditions for the joined table from foreign keys.</summary>
	/// <param name="context">Context.</param>
	/// <param name="columns">Columns of the tables in scope.</param>
	/// <param name="items">Catalog items of the tables in scope.</param>
	/// <param name="language">Language.</param>
	/// <param name="entries">Entries.</param>
	/// <remarks>Each foreign key is a condition of its own (<see cref="SqlJoinKey.Find"/>), in both directions.</remarks>
	private static void _AddJoins(SqlCompletionContext context, Dictionary<SqlTableReference, List<(string Name, IColumnItem? Item)>> columns,
								  Dictionary<SqlTableReference, ICatalogItem> items, ISqlLanguage language, List<_SqlCompletionEntry> entries)
	{
		SqlTableReference? join = context.JoinTable;
		if((join is null) || (!columns.TryGetValue(join, out List<(string Name, IColumnItem? Item)>? joinColumns))) { return; }

		List<IColumnItem> jc = _Items(joinColumns);
		items.TryGetValue(join, out ICatalogItem? joinItem);

		foreach(SqlTableReference other in context.Tables)
		{
			if(other.IsOuter || ReferenceEquals(other, join) || (!columns.TryGetValue(other, out List<(string Name, IColumnItem? Item)>? otherColumns))) { continue; }

			List<IColumnItem> oc = _Items(otherColumns);
			List<string> conditions = [];

			if(items.TryGetValue(other, out ICatalogItem? otherItem))
			{
				foreach(SqlJoinKey i in SqlJoinKey.Find(jc, otherItem, oc)) { conditions.Add(i.GetCondition(language, join.ReferenceName, other.ReferenceName, false, true)); }
			}
			if(joinItem is not null)
			{
				foreach(SqlJoinKey i in SqlJoinKey.Find(oc, joinItem, jc)) { conditions.Add(i.GetCondition(language, other.ReferenceName, join.ReferenceName, true, true)); }
			}

			foreach(string i in conditions.Distinct())
			{
				entries.Add(new(_RANK_JOIN, i, i, null, other.ReferenceName, "Foreign key: " + i, "join"));
			}
		}
	}


	/// <summary>Gets the tables that are related to the tables in scope by foreign keys.</summary>
	/// <param name="cache">Catalog cache.</param>
	/// <param name="context">Context.</param>
	/// <param name="columns">Columns of the tables in scope.</param>
	/// <param name="items">Catalog items of the tables in scope.</param>
	/// <param name="objects">Objects of the catalog.</param>
	/// <returns>Returns the related tables.</returns>
	/// <remarks>Tables that refer to the tables in scope are only found among the tables whose columns are loaded, and only if
	///          the catalog has at most <see cref="_MAX_RELATED_TABLES"/> tables.</remarks>
	private static HashSet<ICatalogItem> _GetRelatedTables(SqlCatalogCache cache, SqlCompletionContext context,
														Dictionary<SqlTableReference, List<(string Name, IColumnItem? Item)>> columns,
														Dictionary<SqlTableReference, ICatalogItem> items, IReadOnlyList<ICatalogItem> objects)
	{
		HashSet<ICatalogItem> rval = new(ReferenceEqualityComparer.Instance);
		List<SqlTableReference> scope = context.Tables.Where(m => (!m.IsOuter) && items.ContainsKey(m) && columns.ContainsKey(m)).ToList();

		if(scope.Count == 0) { return rval; }

		List<IColumnItem> scopeColumns = scope.SelectMany(m => _Items(columns[m])).ToList();
		List<ICatalogItem> scopeItems = scope.Select(m => items[m]).ToList();
		List<ICatalogItem> tables = objects.Where(SqlCatalogCache.IsTable).ToList();
		bool incoming = (tables.Count <= _MAX_RELATED_TABLES);

		foreach(ICatalogItem i in tables)
		{
			if(scopeColumns.Any(m => SqlJoinKey.References(m, i))) { rval.Add(i); continue; }

			if(incoming && (cache.TryGetColumns(i) is IReadOnlyList<IColumnItem> cols) && cols.Any(m => scopeItems.Any(n => SqlJoinKey.References(m, n)))) { rval.Add(i); }
		}
		return rval;
	}


	/// <summary>Gets the joins with their conditions right after JOIN, for the tables related to the tables in scope.</summary>
	/// <param name="cache">Catalog cache.</param>
	/// <param name="context">Context.</param>
	/// <param name="columns">Columns of the tables in scope.</param>
	/// <param name="items">Catalog items of the tables in scope.</param>
	/// <param name="related">Related tables (<see cref="_GetRelatedTables"/>).</param>
	/// <param name="language">Language.</param>
	/// <param name="entries">Entries.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <remarks>An entry is the table, an alias and the condition, for example <c>orders o ON o.customer_id = c.id</c>, one for
	///          each foreign key. The entries are ranked like the related tables and sorted after them, so typing a table name
	///          and a space still accepts only the name.</remarks>
	private static async Task _AddJoinTargetsAsync(SqlCatalogCache cache, SqlCompletionContext context,
												   Dictionary<SqlTableReference, List<(string Name, IColumnItem? Item)>> columns,
												   Dictionary<SqlTableReference, ICatalogItem> items, HashSet<ICatalogItem> related, ISqlLanguage language,
												   List<_SqlCompletionEntry> entries, CancellationToken cancellationToken)
	{
		List<SqlTableReference> scope = context.Tables.Where(m => (!m.IsOuter) && items.ContainsKey(m) && columns.ContainsKey(m)).ToList();
		List<string> used = context.Tables.Select(m => m.ReferenceName).ToList();

		foreach(ICatalogItem t in related)
		{
			IReadOnlyList<IColumnItem>? tc = cache.TryGetColumns(t);
			List<(SqlJoinKey Key, SqlTableReference Table, bool Outgoing)> keys = [];

			foreach(SqlTableReference s in scope)
			{
				List<IColumnItem> sc = _Items(columns[s]);
				ICatalogItem si = items[s];

				if(sc.Any(m => SqlJoinKey.References(m, t)))
				{
					tc ??= await cache.GetColumnsAsync(t, cancellationToken).ConfigureAwait(false);
					foreach(SqlJoinKey i in SqlJoinKey.Find(sc, t, tc)) { keys.Add((i, s, true)); }
				}
				if((tc is not null) && (!ReferenceEquals(t, si)))
				{
					foreach(SqlJoinKey i in SqlJoinKey.Find(tc, si, sc)) { keys.Add((i, s, false)); }
				}
			}
			if(keys.Count == 0) { continue; }

			string alias = SqlSelectScript.GetAlias(t.Name, used, language);
			string head = (language.QuoteIdentifier(t.Name) + " " + language.QuoteScriptName(alias) + " ON ");

			foreach((SqlJoinKey key, SqlTableReference s, bool outgoing) in keys)
			{
				string condition = (outgoing ? key.GetCondition(language, s.ReferenceName, alias, true, true) : key.GetCondition(language, alias, s.ReferenceName, false, true));
				entries.Add(new(_RANK_FIRST, t.Name + " " + alias + " ON " + condition, head + condition, null, s.ReferenceName, "Foreign key: " + condition, "join")
				{
					FilterText = t.Name
				});
			}
		}
	}


	/// <summary>Collects the entries for a context.</summary>
	/// <param name="context">Context.</param>
	/// <param name="language">Language.</param>
	/// <param name="cache">Catalog cache, NULL if there is none.</param>
	/// <param name="commands">Client commands.</param>
	/// <param name="keywordCase">Keyword case.</param>
	/// <param name="current">Database that the connection of the editor currently uses (<see cref="SqlEditor.CurrentDatabase"/>),
	///                       NULL if it is unknown.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the entries.</returns>
	private async Task<List<_SqlCompletionEntry>> _CollectAsync(SqlCompletionContext context, ISqlLanguage language, SqlCatalogCache? cache,
												   IReadOnlyList<ISqlClientCommand> commands, SqlKeywordCase keywordCase, string? current,
												   CancellationToken cancellationToken)
	{
		List<_SqlCompletionEntry> rval = [];
		SqlCompletionKinds kinds = context.Kinds;
		string typed = context.Prefix;

		if(context.IsQuoted) { kinds &= ~(SqlCompletionKinds.KEYWORDS | SqlCompletionKinds.DATA_TYPES | SqlCompletionKinds.CLIENT_COMMANDS); }

		IReadOnlyList<ICatalogItem> objects = ((cache is null) ? [] : await cache.GetObjectsAsync(cancellationToken).ConfigureAwait(false));
		IReadOnlyList<ICatalogItem> scope = objects;
		ICatalogItem? database = ((cache is null) ? null : await _GetDatabaseAsync(cache, context, current, cancellationToken).ConfigureAwait(false));
		if((database is not null) && (cache is not null))
		{
			scope = await cache.GetObjectsWithinAsync(database, cancellationToken).ConfigureAwait(false);
			objects = await cache.GetObjectsAsync(cancellationToken).ConfigureAwait(false);
		}
		bool mixed = ((kinds & ~SqlCompletionKinds.KEYWORDS) != SqlCompletionKinds.NONE);
		bool typeContext = (((kinds & SqlCompletionKinds.DATA_TYPES) != 0) && ((kinds & SqlCompletionKinds.TABLES) != 0));
		SqlCompletionDialect dialect = language.CompletionDialect;

		// columns of the tables in scope

		Dictionary<SqlTableReference, List<(string Name, IColumnItem? Item)>> columns = [];
		bool needColumns = (((kinds & (SqlCompletionKinds.COLUMNS | SqlCompletionKinds.JOINS)) != 0) ||
							(((kinds & SqlCompletionKinds.TABLES) != 0) && (context.Qualifier.Count == 0)));

		if(needColumns)
		{
			IEnumerable<SqlTableReference> tables = ((context.QualifierTable is null) ? context.Tables : [context.QualifierTable]);
			foreach(SqlTableReference i in tables)
			{
				if(!columns.ContainsKey(i)) { columns.Add(i, await _GetColumnsAsync(cache, i, database, 0, cancellationToken).ConfigureAwait(false)); }
			}
		}

		Dictionary<SqlTableReference, ICatalogItem> items = [];
		if(cache is not null)
		{
			foreach(SqlTableReference i in columns.Keys)
			{
				if((i.Source == SqlTableSource.TABLE) && (await _FindRelationAsync(cache, database, i.Parts, cancellationToken).ConfigureAwait(false) is ICatalogItem item))
				{
					items[i] = item;
				}
			}
		}

		if((kinds & SqlCompletionKinds.JOINS) != 0) { _AddJoins(context, columns, items, language, rval); }

		if((kinds & SqlCompletionKinds.COLUMNS) != 0)
		{
			bool qualified = (context.Qualifier.Count > 0);

			if(qualified && (context.QualifierTable is null) && (cache is not null))
			{
				ICatalogItem? table = await _FindRelationAsync(cache, database, context.Qualifier, cancellationToken).ConfigureAwait(false);
				if(table is not null)
				{
					foreach(IColumnItem i in await cache.GetColumnsAsync(table, cancellationToken).ConfigureAwait(false))
					{
						rval.Add(new(_RANK_FIRST, i.Name, language.QuoteIdentifier(i.Name), null, i.DataType, _DescribeColumn(table.Name, i), i));
					}
				}
			}
			else
			{
				List<SqlTableReference> inner = columns.Keys.Where(m => !m.IsOuter).ToList();
				Dictionary<string, int> counts = new(StringComparer.OrdinalIgnoreCase);

				foreach(SqlTableReference i in inner)
				{
					foreach((string name, IColumnItem? _) in columns[i]) { counts[name] = (counts.GetValueOrDefault(name) + 1); }
				}

				foreach(KeyValuePair<SqlTableReference, List<(string Name, IColumnItem? Item)>> i in columns)
				{
					SqlTableReference table = i.Key;
					foreach((string name, IColumnItem? item) in i.Value)
					{
						if(context.ExcludedColumns.Contains(name)) { continue; }

						bool ambiguous = ((!qualified) && (!table.IsOuter) && (counts.GetValueOrDefault(name) > 1)) || ((!qualified) && table.IsOuter);
						string insert = ((item is null) ? language.QuoteScriptName(name) : language.QuoteIdentifier(name));
						if(ambiguous && (table.ReferenceName.Length > 0)) { insert = language.QuoteScriptName(table.ReferenceName) + "." + insert; }

						string? detail = item?.DataType;
						if((!qualified) && (columns.Count > 1) && (table.ReferenceName.Length > 0))
						{
							detail = (string.IsNullOrEmpty(detail) ? table.ReferenceName : (table.ReferenceName + " · " + detail));
						}

						string description = ((item is null) ? (table.ReferenceName + "." + name) : _DescribeColumn(table.Name, item));
						rval.Add(new(table.IsOuter ? _RANK_OBJECT : _RANK_FIRST, name, insert, null, detail, description, (object?) item ?? "column")
						{
							FilterText = (ambiguous ? name : null)
						});
					}
				}
			}
		}

		// aliases

		if((kinds & SqlCompletionKinds.ALIASES) != 0)
		{
			HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
			foreach(SqlTableReference i in context.Tables)
			{
				if((i.ReferenceName.Length == 0) || (!seen.Add(i.ReferenceName))) { continue; }

				object image = "table";
				if((i.Source == SqlTableSource.TABLE) && (cache is not null) &&
				   (await _FindRelationAsync(cache, database, i.Parts, cancellationToken).ConfigureAwait(false) is ICatalogItem item))
				{
					image = item;
				}
				string insert = language.QuoteScriptName(i.ReferenceName);
				if((dialect.TriggerRowPrefix.Length > 0) && (i.Source == SqlTableSource.TABLE) && (i.Alias is not null) &&
				   (i.Alias.Equals("NEW", StringComparison.OrdinalIgnoreCase) || i.Alias.Equals("OLD", StringComparison.OrdinalIgnoreCase)))
				{
					insert = (dialect.TriggerRowPrefix + insert);
				}
				rval.Add(new(i.IsOuter ? _RANK_FUNCTION : _RANK_ALIAS, i.ReferenceName, insert, null,
							 (i.Alias is null) ? null : string.Join('.', i.Parts), null, image));
			}
		}

		// tables and views

		if(((kinds & (SqlCompletionKinds.TABLES | SqlCompletionKinds.VIEWS)) != 0) && (cache is not null))
		{
			IReadOnlyList<ICatalogItem> candidates = scope;
			bool qualified = (context.Qualifier.Count > 0);

			if(qualified)
			{
				ICatalogItem? container = await _FindContainerAsync(cache, database, context.Qualifier, cancellationToken).ConfigureAwait(false);
				candidates = ((container is null) ? [] : await cache.GetObjectsAsync(container, cancellationToken).ConfigureAwait(false));
			}

			HashSet<ICatalogItem> related = ((qualified || ((kinds & SqlCompletionKinds.COLUMNS) != 0)) ? new(ReferenceEqualityComparer.Instance)
											: _GetRelatedTables(cache, context, columns, items, objects));
			bool containers = (objects.Select(SqlCatalogCache.GetContainer).Distinct().Count() > 1);

			foreach(ICatalogItem i in candidates)
			{
				bool table = (SqlCatalogCache.IsTable(i) || SqlCatalogCache.IsKind(i, CatalogKind.Synonym));
				bool view = SqlCatalogCache.IsView(i);

				if(table && (i is ISynonymItem synonym))
				{
					if((synonym.TargetKind is null) && i.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { continue; }

					view = (SqlCatalogCache.IsKindOrSynonym(i, CatalogKind.View) || SqlCatalogCache.IsKindOrSynonym(i, CatalogKind.MaterializedView));
					table = ((!view) && SqlCatalogCache.IsRelation(i));
				}

				if(!((table && ((kinds & SqlCompletionKinds.TABLES) != 0)) || (view && ((kinds & SqlCompletionKinds.VIEWS) != 0)))) { continue; }

				int rank = (i.Flags.HasFlag(CatalogItemFlag.SYSTEM) ? _RANK_SYSTEM : (related.Contains(i) ? _RANK_FIRST : _RANK_OBJECT));
				string? detail = ((containers && (!qualified)) ? SqlCatalogCache.GetContainer(i)?.DisplayName : null);
				rval.Add(new(rank, i.Name, language.QuoteIdentifier(i.Name), null, detail, i.Kind.Text + " " + (i.QualifiedName.Length > 0 ? i.QualifiedName : i.Name), i));
			}

			if(context.IsJoinTarget && (!qualified) && (!context.IsQuoted) && ((kinds & SqlCompletionKinds.TABLES) != 0))
			{
				await _AddJoinTargetsAsync(cache, context, columns, items, related, language, rval, cancellationToken).ConfigureAwait(false);
			}
		}
		if(((kinds & SqlCompletionKinds.TABLES) != 0) && (context.Qualifier.Count == 0))
		{
			foreach(SqlTableReference i in context.CommonTables)
			{
				rval.Add(new(_RANK_FIRST, i.Name, language.QuoteScriptName(i.Name), null, "WITH", null, "table"));
			}
		}

		// schemas

		if(((kinds & SqlCompletionKinds.SCHEMAS) != 0) && (context.Qualifier.Count == 0) && (cache is not null))
		{
			foreach(ICatalogItem i in await cache.GetContainersAsync(cancellationToken).ConfigureAwait(false))
			{
				if(!(SqlCatalogCache.IsKind(i, CatalogKind.Schema) || SqlCatalogCache.IsKind(i, CatalogKind.Database))) { continue; }
				if(dialect.ImplicitSchemas.Contains(i.Name)) { continue; }
				rval.Add(new(_RANK_SCHEMA, i.Name, language.QuoteIdentifier(i.Name), null, (i.DisplayName == i.Name) ? null : i.DisplayName, null, i));
			}
		}

		// functions

		if((kinds & (SqlCompletionKinds.FUNCTIONS | SqlCompletionKinds.PROCEDURES)) != 0)
		{
			IReadOnlyList<ICatalogItem> routines = scope;

			if(context.Qualifier.Count > 0)
			{
				routines = [];
				if(cache is not null)
				{
					ICatalogItem? container = await _FindContainerAsync(cache, database, context.Qualifier, cancellationToken).ConfigureAwait(false);
					if(container is not null) { routines = await cache.GetObjectsAsync(container, cancellationToken).ConfigureAwait(false); }
					else if(await cache.FindObjectAsync(context.Qualifier, m => SqlCatalogCache.IsKindOrSynonym(m, CatalogKind.Package), cancellationToken).ConfigureAwait(false) is ICatalogItem package)
					{
						routines = await cache.GetMembersAsync(package, cancellationToken).ConfigureAwait(false);
					}
				}
			}
			else if(((kinds & SqlCompletionKinds.FUNCTIONS) != 0) && (!context.IsQuoted))
			{
				foreach(string i in language.Functions)
				{
					string name = _Case(i, keywordCase, typed);
					bool parentheses = _HasParentheses(language, i);
					rval.Add(new(_RANK_FUNCTION, name, parentheses ? (name + "()") : name, parentheses ? (name.Length + 1) : null, null, _DescribeFunction(language, i), "function")
					{
						IsFunction = true
					});
				}
			}

			foreach(ICatalogItem i in routines)
			{
				bool function = SqlCatalogCache.IsKindOrSynonym(i, CatalogKind.Function);
				bool procedure = SqlCatalogCache.IsKindOrSynonym(i, CatalogKind.Procedure);
				bool package = SqlCatalogCache.IsKindOrSynonym(i, CatalogKind.Package);
				int rank = (i.Flags.HasFlag(CatalogItemFlag.SYSTEM) ? _RANK_SYSTEM : _RANK_FUNCTION);

				if(!((function && ((kinds & SqlCompletionKinds.FUNCTIONS) != 0)) || (procedure && ((kinds & SqlCompletionKinds.PROCEDURES) != 0)) ||
					 (package && (context.Qualifier.Count == 0))))
				{
					continue;
				}

				string name = language.QuoteIdentifier(i.Name);
				if(package) { rval.Add(new(rank, i.Name, name, null, i.Kind.Text, null, i)); }
				else { rval.Add(new(rank, i.Name, name + "()", name.Length + 1, i.Kind.Text, null, i) { IsFunction = true }); }
			}
		}

		// pseudo columns of sequences

		IReadOnlyList<string> members = language.CompletionDialect.SequenceMembers;
		if(((kinds & (SqlCompletionKinds.COLUMNS | SqlCompletionKinds.FUNCTIONS)) != 0) && (context.Qualifier.Count > 0) && (context.QualifierTable is null) &&
		   (members.Count > 0) && (cache is not null) && (!context.IsQuoted) &&
		   (await cache.FindObjectAsync(context.Qualifier, m => SqlCatalogCache.IsKindOrSynonym(m, CatalogKind.Sequence), cancellationToken).ConfigureAwait(false) is ICatalogItem sequence))
		{
			foreach(string i in members)
			{
				string name = _Case(i, keywordCase, typed);
				rval.Add(new(_RANK_FIRST, name, name, null, sequence.Kind.Text, sequence.Kind.Text + " " + sequence.QualifiedName, "keyword"));
			}
		}

		// data types

		if((kinds & SqlCompletionKinds.DATA_TYPES) != 0)
		{
			foreach(string i in language.DataTypes)
			{
				string name = _Case(i, keywordCase, typed);
				rval.Add(new(typeContext ? _RANK_ALIAS : _RANK_OBJECT, name, name, null, null, null, "type"));
			}
		}

		// client commands

		if((kinds & SqlCompletionKinds.CLIENT_COMMANDS) != 0)
		{
			foreach(ISqlClientCommand i in commands)
			{
				rval.Add(new(_RANK_OBJECT, i.Name, i.Name, null, i.Syntax, i.Description, "command"));
			}
		}

		// keywords

		if((kinds & SqlCompletionKinds.KEYWORDS) != 0)
		{
			HashSet<string> seen = new(rval.Where(m => m.IsFunction).Select(m => m.Text), StringComparer.OrdinalIgnoreCase);
			foreach(string i in context.Keywords)
			{
				if(seen.Contains(i)) { continue; }

				string name = _Case(i, keywordCase, typed);
				rval.Add(new(typeContext ? _RANK_FIRST : (mixed ? _RANK_KEYWORD : _RANK_OBJECT), name, name, null, null, null, "keyword"));
			}
		}

		return rval;
	}



	/// <summary>Gets the items of a language that provides its own auto completion.</summary>
	/// <param name="source">Language.</param>
	/// <param name="text">Text.</param>
	/// <param name="position">Position.</param>
	/// <param name="trigger">Typed trigger character, NULL if none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result, NULL if nothing fits.</returns>
	private async Task<AutoCompletionResult?> _GetSourceItemsAsync(ISqlCompletionSource source, string text, int position, char? trigger,
																   CancellationToken cancellationToken)
	{
		string? prefix = _Editor.CompletionPrefix;
		int offset = (prefix?.Length ?? 0);
		if(offset > 0)
		{
			text = (prefix + text);
			position += offset;
		}

		SqlCatalogCache? cache = _Editor.CatalogCache;
		string? current = _Editor.CurrentDatabase;
		SqlCompletionList? list = await Task.Run(async () => await source.GetCompletionsAsync(text, position, cache, trigger, current, cancellationToken).ConfigureAwait(false),
												 cancellationToken);
		cancellationToken.ThrowIfCancellationRequested();
		if((list is null) || (list.Items.Count == 0) || (list.ReplaceStart < offset)) { return null; }

		await new _ControlThreadAwaiter(_Editor);
		if(_Editor.IsDisposed) { return null; }

		CatalogImageList images = _Editor._Images;
		bool parenthesis = ((list.ReplaceStart + list.ReplaceLength < text.Length) && (text[list.ReplaceStart + list.ReplaceLength] == '('));
		HashSet<(string, string)> seen = [];
		List<IAutoCompletionItem> items = [];

		foreach(SqlCompletionItem i in list.Items)
		{
			string insert = (i.InsertText ?? i.Text);
			if(!seen.Add((i.Text, insert))) { continue; }

			string key = ((i.CatalogItem is ICatalogItem item) ? images.GetImageKey(item) : images.GetImageKey(i.Kind switch
			{
				SqlCompletionItemKind.KEYWORD or SqlCompletionItemKind.OPERATOR => "keyword",
				SqlCompletionItemKind.FUNCTION => "function",
				SqlCompletionItemKind.COLUMN => "column",
				SqlCompletionItemKind.OBJECT => "table",
				_ => DefaultProviderVisuals.OBJECT_ICON
			}));
			_SqlCompletionItemKind kind = i.Kind switch
			{
				SqlCompletionItemKind.KEYWORD => _SqlCompletionItemKind.KEYWORD,
				SqlCompletionItemKind.FUNCTION => _SqlCompletionItemKind.FUNCTION,
				SqlCompletionItemKind.OBJECT => _SqlCompletionItemKind.NAME,
				SqlCompletionItemKind.COLUMN => _SqlCompletionItemKind.COLUMN,
				_ => _SqlCompletionItemKind.OTHER
			};

			bool call = ((kind == _SqlCompletionItemKind.FUNCTION) && parenthesis && insert.EndsWith("()", StringComparison.Ordinal));
			items.Add(new AutoCompletionItem(i.Text, key)
			{
				InsertText = (call ? insert[..^2] : insert),
				CaretPosition = (call ? null : i.CaretPosition),
				Detail = i.Detail,
				Description = i.Description,
				SortText = i.Rank.ToString("D3", CultureInfo.InvariantCulture) + i.Text,
				Tag = kind
			});
		}

		_Editor._CompletionStart = (list.ReplaceStart - offset);
		return new AutoCompletionResult(items)
		{
			ReplaceStart = (list.ReplaceStart - offset),
			ReplaceLength = ((list.ReplaceStart + list.ReplaceLength > position) ? list.ReplaceLength : null)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the items for a position.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="space">Determines if the request has been started by typing a space.</param>
	/// <param name="trigger">Typed trigger character, NULL if none; passed on to languages with their own auto completion
	///                       (<see cref="ISqlCompletionSource"/>). A typed opening parenthesis only opens column lists, for example
	///                       <c>INSERT INTO t (</c> or <c>REFERENCES t (</c>.</param>
	/// <returns>Returns the result, NULL if nothing fits.</returns>
	internal async Task<AutoCompletionResult?> _GetItemsAsync(string text, int position, CancellationToken cancellationToken, bool space = false,
														   char? trigger = null)
	{
		ISqlLanguage? language = _Editor.Language;
		if((language is null) || _Editor.ReadOnly) { return null; }
		if(space && (!_Editor.AutoCompletionOnTyping)) { return null; }

		bool parenthesisTyped = (trigger == '(');
		if(parenthesisTyped && (!_Editor.AutoCompletionOnTyping)) { return null; }
		if(language is ISqlCompletionSource source)
		{
			if(parenthesisTyped) { return null; }
			return await _GetSourceItemsAsync(source, text, position, (trigger ?? (space ? ' ' : null)), cancellationToken);
		}

		string? prefix = _Editor.CompletionPrefix;
		int offset = (prefix?.Length ?? 0);
		if(offset > 0)
		{
			text = (prefix + text);
			position += offset;
		}

		SqlDocument doc = ((_Editor.Document is SqlDocument d) && string.Equals(d.Text, text, StringComparison.Ordinal)) ? d : new(language, text);
		SqlCompletionContext context = SqlCompletionAnalyzer.Analyze(doc, position);
		if(context.IsEmpty || (space && (!_OpensOnSpace(context, text)))) { return null; }
		if(parenthesisTyped && (context.Kinds != SqlCompletionKinds.COLUMNS)) { return null; }

		SqlCatalogCache? cache = _Editor.CatalogCache;
		IReadOnlyList<ISqlClientCommand> commands = _Editor.ClientCommands;
		SqlKeywordCase keywordCase = _Editor.KeywordCase;
		string? current = _Editor.CurrentDatabase;
		CatalogImageList images = _Editor._Images;

		List<_SqlCompletionEntry> entries = await Task.Run(() => _CollectAsync(context, language, cache, commands, keywordCase, current, cancellationToken), cancellationToken);
		cancellationToken.ThrowIfCancellationRequested();

		await new _ControlThreadAwaiter(_Editor);
		if(_Editor.IsDisposed) { return null; }

		bool parenthesis = ((context.ReplaceStart + context.ReplaceLength < text.Length) && (text[context.ReplaceStart + context.ReplaceLength] == '('));
		string quote = (context.IsQuoted ? text[context.ReplaceStart].ToString() : string.Empty);
		HashSet<(string, string)> seen = [];
		List<IAutoCompletionItem> items = [];

		foreach(_SqlCompletionEntry i in entries)
		{
			if(!seen.Add((i.Text, i.Insert))) { continue; }

			string? key = i.Image switch
			{
				ICatalogItem item => images.GetImageKey(item),
				string icon => images.GetImageKey(icon),
				_ => null
			};

			bool call = (i.IsFunction && parenthesis && i.Insert.EndsWith("()", StringComparison.Ordinal));
			items.Add(new AutoCompletionItem(i.Text, key)
			{
				InsertText = (call ? i.Insert[..^2] : i.Insert),
				CaretPosition = (call ? null : i.Caret),
				Detail = i.Detail,
				Description = i.Description,
				SortText = i.Rank.ToString() + i.Text,
				FilterText = (context.IsQuoted ? (quote + (i.FilterText ?? i.Text)) : i.FilterText),
				Tag = _GetKind(i)
			});
		}

		if(items.Count == 0) { return null; }

		_Editor._CompletionStart = (context.IsQuoted ? -1 : (context.ReplaceStart - offset));

		bool inner = (context.IsQuoted && (context.ReplaceStart + context.ReplaceLength > position));
		return new AutoCompletionResult(items)
		{
			ReplaceStart = (context.ReplaceStart - offset),
			ReplaceLength = (inner ? context.ReplaceLength : null)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IAutoCompletionSource                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public async ValueTask<AutoCompletionResult?> GetItemsAsync(AutoCompletionContext context, CancellationToken cancellationToken)
	{
		try
		{
			if((context.Trigger == AutoCompletionTrigger.TRIGGER_CHARACTER) && (!_Editor.AutoCompletionOnTyping)) { return null; }

			bool space = ((context.Trigger == AutoCompletionTrigger.TRIGGER_CHARACTER) && (context.TriggerCharacter == ' '));
			char? trigger = ((context.Trigger == AutoCompletionTrigger.TRIGGER_CHARACTER) ? context.TriggerCharacter : null);
			AutoCompletionResult? rval = await _GetItemsAsync(context.Text, context.CaretIndex, cancellationToken, space, trigger);

			// typing a word always gives a prefix, so a list without one that no trigger character has opened has been invoked
			_Editor._CompletionInvoked = ((trigger is null) && (rval is not null) && (rval.ReplaceStart == context.CaretIndex));
			return rval;
		}
		catch(OperationCanceledException) { throw; }
		catch(Exception ex)
		{
			_Editor._CompletionError = ex.Message;
			return null;
		}
	}
}
