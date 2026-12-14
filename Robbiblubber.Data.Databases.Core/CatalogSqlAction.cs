namespace Robbiblubber.Data.Databases;

using System.Data.Common;

using Robbiblubber.Localization;



/// <summary>This class implements a catalog action that executes SQL, for example <c>DROP TABLE</c>.</summary>
/// <remarks>The SQL is executed on the catalog connection (see <see cref="CatalogBase.UseConnectionAsync{T}"/>), so it does not
///          interfere with a script running on the main connection. After the execution, the item, its parent or its owner is invalidated
///          according to <see cref="Options"/>.</remarks>
/// <example><code>
/// new CatalogSqlAction("drop", "databases:action.drop", "Drop", CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE |
///                      CatalogActionOption.REFRESH_PARENT, m => "DROP TABLE " + m.QualifiedName);
/// </code></example>
public class CatalogSqlAction: ICatalogAction, ILocaleSymbolBearing
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default text.</summary>
	private readonly string _DefaultText;

	/// <summary>Function that creates the SQL for an item.</summary>
	private readonly Func<ICatalogItem, string> _Sql;

	/// <summary>Function that reads the notice for an item, NULL for none.</summary>
	private readonly Func<ICatalogItem, CancellationToken, Task<string?>>? _Notice;

	/// <summary>Function that gets the related items of an item, NULL for none.</summary>
	private readonly Func<ICatalogItem, CancellationToken, Task<IReadOnlyList<ICatalogItem>>>? _Related;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Key.</param>
	/// <param name="symbol">Locale symbol of the text.</param>
	/// <param name="defaultText">Default text.</param>
	/// <param name="options">Options.</param>
	/// <param name="sql">Function that creates the SQL for an item.</param>
	/// <param name="notice">Function that reads the notice of the confirmation for an item (<see cref="GetNoticeAsync"/>), NULL for
	///                      none.</param>
	/// <param name="related">Function that gets the items that are refreshed after the action in addition to those of the
	///                       options (<see cref="GetRelatedItemsAsync"/>), NULL for none.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public CatalogSqlAction(string key, string symbol, string defaultText, CatalogActionOption options, Func<ICatalogItem, string> sql,
							Func<ICatalogItem, CancellationToken, Task<string?>>? notice = null,
							Func<ICatalogItem, CancellationToken, Task<IReadOnlyList<ICatalogItem>>>? related = null)
	{
		ArgumentNullException.ThrowIfNull(key);
		ArgumentNullException.ThrowIfNull(symbol);
		ArgumentNullException.ThrowIfNull(defaultText);
		ArgumentNullException.ThrowIfNull(sql);

		Key = key;
		LocaleSymbol = symbol;
		_DefaultText = defaultText;
		Options = options;
		_Sql = sql;
		_Notice = notice;
		_Related = related;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object that contains an item, which <see cref="CatalogActionOption.REFRESH_OWNER"/> reloads.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the parent of the item, or the parent of its folder; NULL if there is none.</returns>
	public static ICatalogItem? GetOwner(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		ICatalogItem? rval = item.Parent;
		return ((rval?.Kind == CatalogKind.Folder) ? (rval.Parent ?? rval) : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogAction                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get;
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return LocaleSymbol.LookUp(_DefaultText); }
	}


	/// <inheritdoc/>
	public CatalogActionOption Options
	{
		get;
	}


	/// <inheritdoc/>
	public virtual string? GetSql(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		return _Sql(item);
	}


	/// <inheritdoc/>
	public virtual async ValueTask<string?> GetNoticeAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);
		return ((_Notice is null) ? null : await _Notice(item, cancellationToken).ConfigureAwait(false));
	}


	/// <inheritdoc/>
	public virtual async ValueTask<IReadOnlyList<ICatalogItem>> GetRelatedItemsAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);
		return ((_Related is null) ? [] : await _Related(item, cancellationToken).ConfigureAwait(false));
	}


	/// <inheritdoc/>
	/// <remarks>After the statement, the items of the options and the related items (<see cref="GetRelatedItemsAsync"/>) are
	///          invalidated.</remarks>
	/// <exception cref="ArgumentException">Thrown when the item does not derive from <see cref="CatalogItemBase"/>.</exception>
	public virtual async ValueTask ExecuteAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);
		if(item is not CatalogItemBase b) { throw new ArgumentException("Catalog items have to derive from CatalogItemBase.", nameof(item)); }

		string sql = _Sql(item);

		await b.Catalog.UseConnectionAsync(async (m, n) =>
		{
			await using DbCommand cmd = m.CreateCommand();
			cmd.CommandText = sql;
			await cmd.ExecuteNonQueryAsync(n).ConfigureAwait(false);
		}, cancellationToken).ConfigureAwait(false);

		if(Options.HasFlag(CatalogActionOption.REFRESH_ITEM)) { item.Invalidate(); }
		if(Options.HasFlag(CatalogActionOption.REFRESH_PARENT)) { item.Parent?.Invalidate(); }
		if(Options.HasFlag(CatalogActionOption.REFRESH_OWNER)) { GetOwner(item)?.Invalidate(); }
		foreach(ICatalogItem i in await GetRelatedItemsAsync(item, cancellationToken).ConfigureAwait(false)) { i.Invalidate(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ILocaleSymbolBearing                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string LocaleSymbol
	{
		get;
	}
}
