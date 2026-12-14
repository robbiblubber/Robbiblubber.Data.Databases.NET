namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Data.Common;



/// <summary>This class implements the maintenance actions of the MySQL family: <c>ANALYZE</c>, <c>OPTIMIZE</c>, <c>CHECK</c> and
///          <c>REBUILD</c> of tables and partitions.</summary>
/// <remarks>The statements return a result with the columns <c>Table</c>, <c>Op</c>, <c>Msg_type</c> and <c>Msg_text</c> instead of
///          failing. The action reads it and fails with the messages of the type <c>error</c>; a <c>status</c> other than
///          <c>OK</c> (for example <c>Corrupt</c>) is added to them.</remarks>
internal sealed class _MySqlBaseMaintenanceAction: CatalogSqlAction
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Key.</param>
	/// <param name="symbol">Locale symbol of the text.</param>
	/// <param name="defaultText">Default text.</param>
	/// <param name="options">Options.</param>
	/// <param name="sql">Function that creates the SQL for an item.</param>
	/// <param name="notice">Function that reads the notice, NULL for none.</param>
	internal _MySqlBaseMaintenanceAction(string key, string symbol, string defaultText, CatalogActionOption options, Func<ICatalogItem, string> sql,
										 Func<ICatalogItem, CancellationToken, Task<string?>>? notice = null): base(key, symbol, defaultText, options, sql, notice)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the errors of a result of a maintenance statement.</summary>
	/// <param name="rows">Rows with the columns <c>Table</c>, <c>Op</c>, <c>Msg_type</c> and <c>Msg_text</c>.</param>
	/// <returns>Returns the messages of the type <c>error</c> and the states other than <c>OK</c>.</returns>
	internal static IReadOnlyList<string> _GetErrors(IEnumerable<object?[]> rows)
	{
		List<string> rval = [];
		foreach(object?[] i in rows)
		{
			if(i.Length < 4) { continue; }

			string type = (MySqlBaseCatalog._String(i[2]) ?? string.Empty), text = (MySqlBaseCatalog._String(i[3]) ?? string.Empty);
			bool error = (type.Equals("error", StringComparison.OrdinalIgnoreCase) ||
						  (type.Equals("status", StringComparison.OrdinalIgnoreCase) && (!text.Equals("OK", StringComparison.OrdinalIgnoreCase)) &&
						   (!text.Equals("Table is already up to date", StringComparison.OrdinalIgnoreCase))));
			if(error && (!rval.Contains(text))) { rval.Add(text); }
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogSqlAction                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <exception cref="InvalidOperationException">Thrown when the server reports errors.</exception>
	public override async ValueTask ExecuteAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);
		if(item is not CatalogItemBase b) { throw new ArgumentException("Catalog items have to derive from CatalogItemBase.", nameof(item)); }

		string sql = GetSql(item)!;
		List<object?[]> rows = await b.Catalog.UseConnectionAsync((m, n) => MySqlBaseCatalog._ReadAsync(m, sql, n), cancellationToken).ConfigureAwait(false);

		IReadOnlyList<string> errors = _GetErrors(rows);
		if(errors.Count > 0) { throw new InvalidOperationException(string.Join(" ", errors)); }

		if(Options.HasFlag(CatalogActionOption.REFRESH_ITEM)) { item.Invalidate(); }
		if(Options.HasFlag(CatalogActionOption.REFRESH_PARENT)) { item.Parent?.Invalidate(); }
		if(Options.HasFlag(CatalogActionOption.REFRESH_OWNER)) { GetOwner(item)?.Invalidate(); }
	}
}
