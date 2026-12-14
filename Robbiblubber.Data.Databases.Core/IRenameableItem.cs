namespace Robbiblubber.Data.Databases;



/// <summary>Catalog items that can be renamed implement this interface.</summary>
/// <remarks><para>The explorer renames such items in place (F2) and the property windows of the objects change their name.</para>
///          <para>How an object is renamed depends on the DBMS: some have a statement for it, others drop the object and create it
///          again with the new name. <see cref="GetRenameStatementsAsync"/> returns the statements, so they can be shown before they
///          are executed.</para></remarks>
public interface IRenameableItem: ICatalogItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the item can be renamed.</summary>
	/// <remarks>System objects and objects created by the DBMS itself usually cannot be renamed.</remarks>
	public bool CanRename { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statements that rename the item.</summary>
	/// <param name="name">New name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if the name does not change.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the item cannot be renamed.</exception>
	/// <exception cref="ArgumentException">Thrown when the name is empty.</exception>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default);


	/// <summary>Renames the item.</summary>
	/// <param name="name">New name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the item has been renamed.</returns>
	/// <remarks>The statements of <see cref="GetRenameStatementsAsync"/> are executed in one transaction on the catalog connection.
	///          The catalog is not loaded again; the caller refreshes what it shows.</remarks>
	/// <exception cref="InvalidOperationException">Thrown when the item cannot be renamed.</exception>
	/// <exception cref="ArgumentException">Thrown when the name is empty.</exception>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default);
}
