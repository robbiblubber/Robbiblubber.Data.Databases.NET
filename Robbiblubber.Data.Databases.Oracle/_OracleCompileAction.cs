namespace Robbiblubber.Data.Databases.Oracle;

using Robbiblubber.Localization;



/// <summary>This class implements the action "Compile" of the catalog items of Oracle.</summary>
/// <remarks>Oracle reports compilation errors of <c>ALTER … COMPILE</c> only in <c>ALL_ERRORS</c>. The action reads them after
///          the statement and fails with an <see cref="OracleCompilationException"/> if there are errors; warnings are ignored.
///          The parent is refreshed either way, so the flag <see cref="CatalogItemFlag.INVALID"/> shows the new status.</remarks>
internal sealed class _OracleCompileAction: CatalogSqlAction
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Owner.</summary>
	private readonly string _Owner;

	/// <summary>Name.</summary>
	private readonly string _Name;

	/// <summary>Types of the object in <c>ALL_ERRORS</c>.</summary>
	private readonly string[] _Types;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement that compiles the object.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="types">Types of the object in <c>ALL_ERRORS</c>.</param>
	/// <param name="related">Function that gets the items that are refreshed in addition to the parent, NULL for none.</param>
	internal _OracleCompileAction(string statement, string owner, string name, string[] types, Func<ICatalogItem, CancellationToken, Task<IReadOnlyList<ICatalogItem>>>? related = null):
								  base("compile", "oracle:action.compile", "Compile", CatalogActionOption.REFRESH_PARENT, m => statement, related: related)
	{
		_Owner = owner;
		_Name = name;
		_Types = types;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogSqlAction                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <exception cref="OracleCompilationException">Thrown when the object has compilation errors.</exception>
	public override async ValueTask ExecuteAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);
		OracleCatalog catalog = (OracleCatalog) item.Catalog;

		try
		{
			await base.ExecuteAsync(item, cancellationToken).ConfigureAwait(false);
		}
		catch(Exception)
		{
			item.Parent?.Invalidate();
			throw;
		}

		List<object?[]> rows = await catalog._QueryAsync("SELECT type, line, position, attribute, text FROM all_errors WHERE owner = :o AND name = :n AND type IN (" +
														 string.Join(", ", _Types.Select(OracleCatalog._Literal)) + ") ORDER BY type, sequence",
														 cancellationToken, ("o", _Owner), ("n", _Name)).ConfigureAwait(false);
		List<OracleCompilationError> errors = rows.Select(m => new OracleCompilationError((OracleCatalog._String(m[0]) ?? string.Empty), (int) (OracleCatalog._Long(m[1]) ?? 0),
																						  (int) (OracleCatalog._Long(m[2]) ?? 0), (OracleCatalog._String(m[4]) ?? string.Empty).Trim(),
																						  (OracleCatalog._String(m[3]) == "WARNING")))
												  .Where(m => !m.IsWarning).ToList();
		if(errors.Count == 0) { return; }

		string message = "oracle:compile.errors.altered".LookUp("$object has been compiled with errors:", ("object", _Types[0] + " " + catalog._Qualify(_Owner, _Name)));
		throw new OracleCompilationException(message + "\n" + string.Join("\n", errors.Select(m => m.ToString())), _Owner, _Name, errors);
	}
}
