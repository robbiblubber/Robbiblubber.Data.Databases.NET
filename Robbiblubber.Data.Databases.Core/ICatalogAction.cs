namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface represent an action on a catalog item, for example dropping a table.</summary>
/// <remarks>Actions contain their SQL and run without user interface. Clients add icons and ask for confirmation according to
///          <see cref="Options"/>; actions that need a user interface (such as editing data) are provided by the client.</remarks>
public interface ICatalogAction
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of the action, for example <c>drop</c> or <c>vacuum</c>.</summary>
	public string Key { get; }


	/// <summary>Gets the text of the action in the current locale.</summary>
	/// <remarks>The text is looked up on each access, so it follows a change of the locale. Common actions use symbols with
	///          the prefix <c>databases</c>, DBMS-specific actions the provider key, for example <c>postgresql:action.vacuum</c>.</remarks>
	public string Text { get; }


	/// <summary>Gets the action options.</summary>
	public CatalogActionOption Options { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the SQL the action executes for an item, for display and confirmation.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the SQL, NULL if the action does not execute plain SQL.</returns>
	public string? GetSql(ICatalogItem item);


	/// <summary>Gets a notice that the confirmation of the action shows in addition to its SQL, for example the objects that are
	///          dropped with the item.</summary>
	/// <param name="item">Catalog item.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice, NULL if there is none.</returns>
	/// <remarks>The notice is read when the action is confirmed, so it may query the database. The default implementation returns
	///          NULL.</remarks>
	public ValueTask<string?> GetNoticeAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult<string?>(null);
	}


	/// <summary>Gets further items that show the result of the action and are refreshed after it, in addition to those of
	///          <see cref="Options"/>; for example the recycle bin after a table has been dropped, or the other folder that shows a
	///          trigger that has been disabled.</summary>
	/// <param name="item">Catalog item.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items. The default implementation returns an empty list.</returns>
	/// <remarks>Clients reload the items they show after the action has been executed; items that have not been loaded need no
	///          refresh and should not be loaded for it.</remarks>
	public ValueTask<IReadOnlyList<ICatalogItem>> GetRelatedItemsAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult<IReadOnlyList<ICatalogItem>>([]);
	}


	/// <summary>Executes the action.</summary>
	/// <param name="item">Catalog item.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the action has been executed.</returns>
	public ValueTask ExecuteAsync(ICatalogItem item, CancellationToken cancellationToken = default);
}
