namespace Robbiblubber.Data.Databases;



/// <summary>Languages that provide their own auto completion implement this interface.</summary>
/// <remarks><para>The auto completion of the SQL editor asks the language first: if it implements this interface, its items are
///          shown and <see cref="SqlCompletionAnalyzer"/> is not used. Languages whose scripts are not SQL, for example the
///          shell syntax of MongoDB, use it; the SQL languages do not implement it and are completed as before.</para>
///          <para>The method is called on a thread of the thread pool. It may read the catalog through the cache, which loads
///          what it needs.</para></remarks>
public interface ISqlCompletionSource
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the items for a position of a script.</summary>
	/// <param name="script">Script.</param>
	/// <param name="position">Position of the cursor.</param>
	/// <param name="catalog">Catalog cache of the connection, NULL if the editor has no connection.</param>
	/// <param name="trigger">Character whose typing has opened the list, for example a dot or a space; NULL if the list has been
	///                       opened by typing a word or with the shortcut keys.</param>
	/// <param name="database">Database that the connection of the editor currently uses (<see cref="System.Data.Common.DbConnection.Database"/>), for
	///                        example after <c>use</c> in an earlier run; NULL or empty if it is unknown or the default database of
	///                        the connection. A database selected in the script before the position takes precedence.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items, NULL if nothing fits.</returns>
	public ValueTask<SqlCompletionList?> GetCompletionsAsync(string script, int position, SqlCatalogCache? catalog, char? trigger,
															 string? database = null, CancellationToken cancellationToken = default);
}
