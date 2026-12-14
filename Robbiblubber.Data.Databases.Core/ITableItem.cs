namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface are catalog items with columns: tables, views and similar objects.</summary>
public interface ITableItem: ICatalogItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if rows of the object can be inserted, updated and deleted.</summary>
	public bool IsUpdatable { get; }


	/// <summary>Gets if the table has foreign keys, if this is known without loading the columns.</summary>
	/// <remarks>Explorer commands use it to leave out what needs foreign keys, for example "SELECT with Joins". The default
	///          implementation returns NULL: not known.</remarks>
	public bool? HasForeignKeys
	{
		get { return null; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns in their order.</returns>
	public ValueTask<IReadOnlyList<IColumnItem>> GetColumnsAsync(CancellationToken cancellationToken = default);


	/// <summary>Gets the columns that identify a row: the primary key, otherwise a unique key, otherwise a DBMS row identifier.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the column names, an empty list if rows cannot be identified.</returns>
	public ValueTask<IReadOnlyList<string>> GetKeyColumnsAsync(CancellationToken cancellationToken = default);
}
