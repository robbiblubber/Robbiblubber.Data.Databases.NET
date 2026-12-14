namespace Robbiblubber.Data.Databases.MongoDb;



/// <summary>This class implements the auto completion of SQL statements (<see cref="MongoDbProvider.Sql"/>).</summary>
/// <remarks><para>After <c>FROM</c>, <c>JOIN</c>, <c>INTO</c> and <c>UPDATE</c> the list shows the collections of the current
///          database, after <c>database.</c> those of that database. After <c>alias.</c> it shows the fields of the collection with
///          that alias (or name), after <c>field.</c> the fields below it. Elsewhere it shows the fields of the first collection,
///          the aliases of the joined collections, the SQL keywords and functions. Names that are no plain SQL names are quoted
///          with double quotes.</para></remarks>
internal static partial class _MongoDbCompletion
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords after which collections are expected.</summary>
	private static readonly HashSet<string> _SqlCollectionKeywords = new(["FROM", "JOIN", "INTO", "UPDATE"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Keywords that are offered, in this order.</summary>
	private static readonly string[] _SqlOfferedKeywords =
	[
		"SELECT", "DISTINCT", "FROM", "WHERE", "GROUP BY", "HAVING", "ORDER BY", "ASC", "DESC", "LIMIT", "OFFSET", "JOIN", "LEFT JOIN", "ON",
		"AS", "AND", "OR", "NOT", "IN", "LIKE", "ILIKE", "BETWEEN", "IS NULL", "IS NOT NULL", "IS MISSING", "NULL", "TRUE", "FALSE",
		"INSERT INTO", "VALUES", "UPDATE", "SET", "DELETE FROM"
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes a name for SQL, in double quotes if it is no plain name or is a keyword.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name.</returns>
	private static string _SqlName(string name)
	{
		return ((_IsPlain(name) && (!name.Contains('$')) && (!MongoDbLanguage._SqlKeywords.Contains(name))) ? name : ("\"" + name.Replace("\"", "\"\"") + "\""));
	}


	/// <summary>Gets the text of a name token without SQL quotes.</summary>
	/// <param name="text">Text.</param>
	/// <param name="token">Token.</param>
	/// <returns>Returns the name.</returns>
	private static string _SqlUnquote(string text, SqlToken token)
	{
		string s = token.GetText(text);
		if((s.Length >= 2) && (s[0] is '"' or '`') && (s[^1] == s[0])) { return s[1..^1].Replace(new string(s[0], 2), s[0].ToString()); }
		return s;
	}


	/// <summary>Gets if a token is a name (an identifier, a keyword of JavaScript or a quoted name).</summary>
	/// <param name="token">Token.</param>
	/// <returns>Returns TRUE if the token is a name.</returns>
	private static bool _IsSqlName(SqlToken token)
	{
		return (token.Kind is SqlTokenKind.IDENTIFIER or SqlTokenKind.QUOTED_IDENTIFIER);
	}


	/// <summary>Gets the collections of a statement: the collection after FROM, INTO or UPDATE and the joined ones.</summary>
	/// <param name="text">Statement text.</param>
	/// <param name="tokens">Significant tokens of the statement.</param>
	/// <param name="database">Current database.</param>
	/// <returns>Returns the collections (name used in the statement, database, collection), the first collection first.</returns>
	private static List<(string Name, string Database, string Collection)> _GetSqlCollections(string text, List<SqlToken> tokens, string database)
	{
		List<(string, string, string)> rval = [];
		for(int i = 0; i + 1 < tokens.Count; i++)
		{
			if((tokens[i].Kind != SqlTokenKind.KEYWORD) || (!_SqlCollectionKeywords.Contains(tokens[i].GetText(text))) || (!_IsSqlName(tokens[i + 1]))) { continue; }

			int n = i + 1;
			string db = database, collection = _SqlUnquote(text, tokens[n]);
			if((n + 2 < tokens.Count) && (tokens[n + 1].GetText(text) == ".") && _IsSqlName(tokens[n + 2]))
			{
				if(collection != "db") { db = collection; }
				collection = _SqlUnquote(text, tokens[n + 2]);
				n += 2;
			}
			string name = collection;
			int a = n + 1;
			if((a < tokens.Count) && string.Equals(tokens[a].GetText(text), "AS", StringComparison.OrdinalIgnoreCase)) { a++; }
			if((a < tokens.Count) && _IsSqlName(tokens[a])) { name = _SqlUnquote(text, tokens[a]); }
			rval.Add((name, db, collection));
		}
		return rval;
	}


	/// <summary>Adds fields as SQL paths.</summary>
	/// <param name="items">Items.</param>
	/// <param name="fields">Fields.</param>
	/// <param name="prefix">Prefix of the inserted text (an alias with a dot), empty for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	private static async Task _AddSqlFieldsAsync(List<SqlCompletionItem> items, IEnumerable<MongoDbFieldItem> fields, string prefix, CancellationToken cancellationToken)
	{
		async Task add(MongoDbFieldItem field, string path, string insert, int depth)
		{
			items.Add(new(prefix + path, SqlCompletionItemKind.COLUMN)
			{
				InsertText = (prefix + insert), Detail = field.DataType, CatalogItem = field, Rank = ((depth > 0) ? _RANK_PATH : _RANK_NAME)
			});

			if((depth + 1 >= _MAX_PATH_DEPTH) || (!field.HasChildren)) { return; }
			foreach(MongoDbFieldItem i in (await field.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<MongoDbFieldItem>())
			{
				await add(i, (path + "." + i.Name), (insert + "." + _SqlName(i.Name)), (depth + 1)).ConfigureAwait(false);
			}
		}

		foreach(MongoDbFieldItem i in fields) { await add(i, i.Name, _SqlName(i.Name), 0).ConfigureAwait(false); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the items for a position in an SQL statement.</summary>
	/// <param name="language">Language.</param>
	/// <param name="script">Script.</param>
	/// <param name="statement">SQL statement at the position (its whole text).</param>
	/// <param name="ws">Start of the word at the position.</param>
	/// <param name="we">End of the word at the position.</param>
	/// <param name="database">Current database.</param>
	/// <param name="catalog">Catalog cache, NULL if none.</param>
	/// <param name="trigger">Typed trigger character, NULL if none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items, NULL if nothing fits.</returns>
	internal static async ValueTask<SqlCompletionList?> _GetSqlAsync(MongoDbLanguage language, string script, SqlStatement statement, int ws, int we, string database,
																	 SqlCatalogCache? catalog, char? trigger, CancellationToken cancellationToken)
	{
		string text = statement.Text;
		int offset = (ws - statement.Start);
		List<SqlToken> all = language.Tokenize(text).ToList();

		SqlToken? inside = all.Where(m => (m.Start < offset) && (m.End > offset)).Select(m => (SqlToken?) m).FirstOrDefault();
		if((inside is SqlToken x) && (x.Kind is SqlTokenKind.COMMENT or SqlTokenKind.STRING or SqlTokenKind.UNKNOWN)) { return null; }
		if((all.Where(m => m.Start < offset).Select(m => (SqlToken?) m).LastOrDefault() is SqlToken c) && (c.Kind == SqlTokenKind.COMMENT) && (c.End >= offset)) { return null; }

		List<SqlToken> significant = all.Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).ToList();
		List<SqlToken> before = significant.Where(m => m.End <= offset).ToList();
		List<(string Name, string Database, string Collection)> collections = _GetSqlCollections(text, significant, database);
		List<SqlCompletionItem> items = [];

		bool member = ((before.Count > 0) && (before[^1].GetText(text) == "."));
		if(trigger == '.' && (!member)) { return null; }

		if(member)
		{
			// a chain of names before the dot: alias.field.…, database. or field.…
			int k = before.Count - 1;
			List<string> chain = [];
			while((k > 0) && (before[k].GetText(text) == ".") && _IsSqlName(before[k - 1]))
			{
				chain.Insert(0, _SqlUnquote(text, before[k - 1]));
				k -= 2;
			}
			if(chain.Count == 0) { return null; }

			bool afterCollectionKeyword = ((k >= 0) && (before[k].Kind == SqlTokenKind.KEYWORD) && _SqlCollectionKeywords.Contains(before[k].GetText(text)));
			if(afterCollectionKeyword && (chain.Count == 1))
			{
				string db = ((chain[0] == "db") ? database : chain[0]);
				foreach(MongoDbCollectionItem i in await _GetCollectionsAsync(catalog, db, cancellationToken).ConfigureAwait(false))
				{
					items.Add(new(i.Name, SqlCompletionItemKind.OBJECT) { InsertText = _SqlName(i.Name), Detail = i.Kind.Text, CatalogItem = i, Rank = _RANK_NAME });
				}
			}
			else
			{
				(string Name, string Database, string Collection) target = collections.FirstOrDefault(m => m.Name == chain[0]);
				List<string> path = chain;
				if(target.Name is null)
				{
					if(collections.Count == 0) { return null; }
					target = collections[0];
				}
				else { path = chain.Skip(1).ToList(); }

				_Object o = new(_Type.COLLECTION, target.Database, target.Collection);
				List<MongoDbFieldItem> fields = await _GetFieldsAsync(catalog, o, ((path.Count == 0) ? null : string.Join(".", path)), cancellationToken).ConfigureAwait(false);
				foreach(MongoDbFieldItem i in fields)
				{
					items.Add(new(i.Name, SqlCompletionItemKind.COLUMN) { InsertText = _SqlName(i.Name), Detail = i.DataType, CatalogItem = i, Rank = _RANK_NAME });
				}
			}
		}
		else if((before.Count > 0) && (before[^1].Kind == SqlTokenKind.KEYWORD) && _SqlCollectionKeywords.Contains(before[^1].GetText(text)))
		{
			foreach(MongoDbCollectionItem i in await _GetCollectionsAsync(catalog, database, cancellationToken).ConfigureAwait(false))
			{
				items.Add(new(i.Name, SqlCompletionItemKind.OBJECT) { InsertText = _SqlName(i.Name), Detail = i.Kind.Text, CatalogItem = i, Rank = _RANK_NAME });
			}
		}
		else
		{
			if(trigger == ' ') { return null; }
			if(collections.Count > 0)
			{
				_Object o = new(_Type.COLLECTION, collections[0].Database, collections[0].Collection);
				await _AddSqlFieldsAsync(items, await _GetFieldsAsync(catalog, o, null, cancellationToken).ConfigureAwait(false), string.Empty, cancellationToken).ConfigureAwait(false);
				foreach((string name, string _, string _) in collections.Skip(1)) { items.Add(_Item(name, SqlCompletionItemKind.OBJECT, _RANK_NAME, _SqlName(name))); }
			}
			foreach(string i in _SqlOfferedKeywords) { items.Add(_Item(i, SqlCompletionItemKind.KEYWORD, _RANK_OTHER)); }
			foreach(string i in MongoDbLanguage._SqlFunctions)
			{
				items.Add(new(i, SqlCompletionItemKind.FUNCTION) { InsertText = i + "()", CaretPosition = (i.Length + 1), Rank = _RANK_OTHER });
			}
		}

		return ((items.Count == 0) ? null : new SqlCompletionList(ws, (we - ws), items));
	}
}
