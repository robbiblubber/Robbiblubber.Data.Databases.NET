namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Text;



/// <summary>This class describes the structure of a database for the model: the tables and views that a statement or a question
///          refers to, with their columns and keys, and the names of the other tables and views.</summary>
/// <remarks>No data is read; the structure comes from the catalog of the connection, as the explorer shows it.</remarks>
internal sealed class _SchemaContext
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of tables and views that are described with their columns.</summary>
	internal const int _MAX_DESCRIBED = 20;

	/// <summary>Maximum length of the list of the names of the other tables and views.</summary>
	internal const int _MAX_NAMES_LENGTH = 6000;

	/// <summary>Maximum number of indexes described per table.</summary>
	internal const int _MAX_INDEXES = 12;

	/// <summary>Maximum length of the description of an index.</summary>
	internal const int _MAX_INDEX_LENGTH = 300;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog cache.</summary>
	private readonly SqlCatalogCache _Cache;

	/// <summary>Language of the connection.</summary>
	private readonly ISqlLanguage _Lang;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="language">Language of the connection.</param>
	internal _SchemaContext(ICatalog catalog, ISqlLanguage language)
	{
		_Cache = new SqlCatalogCache(catalog);
		_Lang = language;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	internal ICatalog _Catalog
	{
		get { return _Cache.Catalog; }
	}


	/// <summary>Gets the SQL language of the connection.</summary>
	internal ISqlLanguage _Language
	{
		get { return _Lang; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the names that a text may refer to: identifiers and qualified names of SQL, and words of a question.</summary>
	/// <param name="language">Language.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns the names, each as its parts without quotes, without duplicates.</returns>
	internal static IReadOnlyList<string[]> _GetNames(ISqlLanguage language, string text)
	{
		List<string[]> rval = [];
		HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
		List<string> parts = [];
		bool dot = false;

		void flush()
		{
			if((parts.Count > 0) && seen.Add(string.Join(".", parts))) { rval.Add(parts.ToArray()); }
			parts.Clear();
			dot = false;
		}

		foreach(SqlToken i in language.Tokenize(text))
		{
			string t = i.GetText(text);
			switch(i.Kind)
			{
				case SqlTokenKind.IDENTIFIER:
				case SqlTokenKind.QUOTED_IDENTIFIER:
					if((parts.Count > 0) && (!dot)) { flush(); }
					parts.Add((i.Kind == SqlTokenKind.QUOTED_IDENTIFIER) ? _Unquote(t) : t);
					dot = false;
					break;
				case SqlTokenKind.OPERATOR:
				case SqlTokenKind.DELIMITER:
					if((t == ".") && (parts.Count > 0) && (!dot))
					{
						dot = true;
					}
					else { flush(); }
					break;
				case SqlTokenKind.WHITESPACE:
				case SqlTokenKind.COMMENT:
					if(!dot) { flush(); }
					break;
				default:
					flush();
					break;
			}
		}
		flush();
		return rval;
	}


	/// <summary>Guesses the table that a column refers to by its name, when no reference is declared: <c>kcontract</c>,
	///          <c>contract_id</c>, <c>contractid</c>, <c>fk_contract</c> or <c>contract</c> suggest a table <c>contract</c>,
	///          <c>contracts</c> or <c>contractes</c>; <c>kcategory</c> also <c>categories</c>.</summary>
	/// <param name="column">Name of the column.</param>
	/// <param name="table">Table of the column.</param>
	/// <param name="tables">Tables of the database.</param>
	/// <returns>Returns the qualified name of the table, NULL if there is none or the name fits several tables.</returns>
	/// <remarks>A table in the schema of the column's table is preferred.</remarks>
	internal static string? _GuessReference(string column, ICatalogItem table, IReadOnlyList<ICatalogItem> tables)
	{
		string name = column.ToLowerInvariant();
		List<string> stems = [name];
		if(name.EndsWith("_id", StringComparison.Ordinal) && (name.Length > 3)) { stems.Add(name[..^3]); }
		else if(name.EndsWith("id", StringComparison.Ordinal) && (name.Length > 3)) { stems.Add(name[..^2]); }
		if(name.StartsWith("fk_", StringComparison.Ordinal) && (name.Length > 4)) { stems.Add(name[3..]); }
		else if(name.StartsWith("id_", StringComparison.Ordinal) && (name.Length > 4)) { stems.Add(name[3..]); }
		else if(name.StartsWith('k') && (name.Length > 3) && char.IsLetter(name[1])) { stems.Add(name[1..]); }

		HashSet<string> candidates = [];
		foreach(string i in stems.Where(m => m.Length > 1))
		{
			candidates.UnionWith([i, i + "s", i + "es"]);
			if(i.EndsWith('y')) { candidates.Add(i[..^1] + "ies"); }
		}

		ICatalogItem[] found = tables.Where(m => (m != table) && candidates.Contains(m.Name.ToLowerInvariant())).ToArray();
		if(found.Length > 1)
		{
			ICatalogItem? container = SqlCatalogCache.GetContainer(table);
			found = found.Where(m => Equals(SqlCatalogCache.GetContainer(m), container)).ToArray();
		}
		return ((found.Length == 1) ? found[0].QualifiedName : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes the quotes of a quoted identifier.</summary>
	/// <param name="text">Text of the token.</param>
	/// <returns>Returns the name.</returns>
	private static string _Unquote(string text)
	{
		if(text.Length < 2) { return text; }

		char open = text[0];
		char close = (open == '[') ? ']' : open;
		if(text[^1] != close) { return text; }
		return text[1..^1].Replace(new string(close, 2), close.ToString());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds the tables and views that texts refer to.</summary>
	/// <param name="texts">Texts, for example the statement and the question.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tables and views, at most <see cref="_MAX_DESCRIBED"/>.</returns>
	internal async Task<IReadOnlyList<ICatalogItem>> _FindAsync(IEnumerable<string> texts, CancellationToken cancellationToken)
	{
		List<ICatalogItem> rval = [];
		foreach(string i in texts.Where(m => !string.IsNullOrWhiteSpace(m)))
		{
			foreach(string[] j in _GetNames(_Lang, i))
			{
				if(rval.Count >= _MAX_DESCRIBED) { return rval; }

				ICatalogItem? item = await _Cache.FindObjectAsync(j, SqlCatalogCache.IsRelation, cancellationToken).ConfigureAwait(false);
				if((item is not null) && (!rval.Contains(item))) { rval.Add(item); }
			}
		}
		return rval;
	}


	/// <summary>Describes the indexes of a table, one line each.</summary>
	/// <param name="table">Table.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the lines: <c>INDEX</c>, the name of the table and the definition of the index or its name.</returns>
	/// <remarks>The indexes are the items of the folder of the indexes of the table, as the explorer shows them. Indexes that
	///          cannot be read are left out.</remarks>
	internal static async Task<IReadOnlyList<string>> _DescribeIndexesAsync(ICatalogItem table, CancellationToken cancellationToken)
	{
		List<string> rval = [];
		try
		{
			foreach(ICatalogItem i in await table.GetChildrenAsync(cancellationToken).ConfigureAwait(false))
			{
				if((i is not CatalogFolder folder) || (folder.ContentKind != CatalogKind.Index)) continue;

				foreach(ICatalogItem j in (await folder.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).Take(_MAX_INDEXES))
				{
					string? definition = null;
					try
					{
						definition = await j.GetDefinitionAsync(cancellationToken).ConfigureAwait(false);
					}
					catch(Exception) when (!cancellationToken.IsCancellationRequested) {}

					string text = (string.IsNullOrWhiteSpace(definition) ? j.Name : string.Join(" ", definition.Split((char[]?) null, StringSplitOptions.RemoveEmptyEntries)).TrimEnd(';'));
					if(text.Length > _MAX_INDEX_LENGTH) { text = text[.._MAX_INDEX_LENGTH] + " …"; }
					rval.Add("INDEX ON " + table.QualifiedName + ": " + text);
				}
			}
		}
		catch(Exception) when (!cancellationToken.IsCancellationRequested) {}
		return rval;
	}


	/// <summary>Finds an object by its name, which can be qualified and quoted.</summary>
	/// <param name="name">Name.</param>
	/// <param name="filter">Filter, NULL for objects of all kinds.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the object, NULL if there is none.</returns>
	/// <remarks>A name that is a keyword, for example <c>order</c>, is found also when it is not quoted.</remarks>
	internal async Task<ICatalogItem?> _FindObjectAsync(string name, Func<ICatalogItem, bool>? filter, CancellationToken cancellationToken)
	{
		IReadOnlyList<string[]> names = _GetNames(_Lang, name);
		if((names.Count == 1) && (await _Cache.FindObjectAsync(names[0], filter, cancellationToken).ConfigureAwait(false) is ICatalogItem rval)) { return rval; }

		string[] parts = name.Split('.').Select(m => _Unquote(m.Trim())).ToArray();
		if(parts.Any(string.IsNullOrEmpty)) { return null; }
		return await _Cache.FindObjectAsync(parts, filter, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the objects whose names contain a text.</summary>
	/// <param name="text">Text; it is compared without regard to case.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns tables, views, sequences, types, functions, procedures and packages.</returns>
	internal async Task<IReadOnlyList<ICatalogItem>> _FindObjectsAsync(string text, CancellationToken cancellationToken)
	{
		string t = text.Trim();
		IReadOnlyList<ICatalogItem> all = await _Cache.GetObjectsAsync(cancellationToken).ConfigureAwait(false);
		return all.Where(m => (t.Length == 0) || m.QualifiedName.Contains(t, StringComparison.OrdinalIgnoreCase)).ToArray();
	}


	/// <summary>Describes the structure for the model: the tables and views given, and the names of the others.</summary>
	/// <param name="items">Tables and views to describe with their columns.</param>
	/// <param name="indexes">Determines if the indexes of the tables are described too, for example for an execution plan.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the description.</returns>
	internal async Task<string> _DescribeAsync(IReadOnlyList<ICatalogItem> items, bool indexes, CancellationToken cancellationToken)
	{
		StringBuilder rval = new(await _DescribeItemsAsync(items, indexes, cancellationToken).ConfigureAwait(false));

		IReadOnlyList<ICatalogItem> all = await _Cache.GetObjectsAsync(cancellationToken).ConfigureAwait(false);
		StringBuilder names = new();
		int count = 0;
		foreach(ICatalogItem i in all.Where(SqlCatalogCache.IsRelation).Where(m => !items.Contains(m)))
		{
			if((names.Length + i.QualifiedName.Length) > _MAX_NAMES_LENGTH)
			{
				names.Append(", …");
				break;
			}
			if(count++ > 0) { names.Append(", "); }
			names.Append(i.QualifiedName);
		}
		if(names.Length > 0) { rval.Append("Other tables and views: ").Append(names).Append('\n'); }
		return rval.ToString();
	}


	/// <summary>Describes tables and views for the model with their columns and keys.</summary>
	/// <param name="items">Tables and views.</param>
	/// <param name="indexes">Determines if the indexes of the tables are described too.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the description.</returns>
	internal async Task<string> _DescribeItemsAsync(IReadOnlyList<ICatalogItem> items, bool indexes, CancellationToken cancellationToken)
	{
		StringBuilder rval = new();
		IReadOnlyList<ICatalogItem> tables = (await _Cache.GetObjectsAsync(cancellationToken).ConfigureAwait(false)).Where(SqlCatalogCache.IsTable).ToArray();
		foreach(ICatalogItem i in items)
		{
			ICatalogItem target = (await SqlCatalogCache.ResolveAsync(i, cancellationToken).ConfigureAwait(false) ?? i);
			string kind = (SqlCatalogCache.IsView(target) ? "VIEW" : "TABLE");
			rval.Append(kind).Append(' ').Append(i.QualifiedName);

			IReadOnlyList<IColumnItem> columns = await _Cache.GetColumnsAsync(target, cancellationToken).ConfigureAwait(false);
			HashSet<string> keys = new(StringComparer.OrdinalIgnoreCase);
			if(target is ITableItem table)
			{
				try
				{
					keys.UnionWith(await table.GetKeyColumnsAsync(cancellationToken).ConfigureAwait(false));
				}
				catch(Exception) when (!cancellationToken.IsCancellationRequested) {}
			}

			rval.Append(" (");
			rval.Append(string.Join(", ", columns.OrderBy(m => m.Ordinal).Select(m =>
			{
				string c = m.Name + " " + m.DataType;
				if(keys.Contains(m.Name)) { c += " PRIMARY KEY"; }
				if(!string.IsNullOrEmpty(m.ReferencedTable))
				{
					c += " REFERENCES " + m.ReferencedTable + (string.IsNullOrEmpty(m.ReferencedColumn) ? string.Empty : "(" + m.ReferencedColumn + ")");
				}
				else if((!keys.Contains(m.Name)) && (_GuessReference(m.Name, target, tables) is string guess)) { c += " (name suggests a reference to " + guess + ")"; }
				return c;
			})));
			rval.Append(")\n");

			if(indexes && (target is ITableItem))
			{
				foreach(string j in await _DescribeIndexesAsync(target, cancellationToken).ConfigureAwait(false)) { rval.Append(j).Append('\n'); }
			}
		}

		return rval.ToString();
	}
}
