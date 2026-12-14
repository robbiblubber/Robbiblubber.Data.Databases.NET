namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class is the base of the commands New › Unique Constraint…, Check Constraint… and Foreign Key… for SQLite tables:
///          the table properties with a new constraint on its page.</summary>
[SupportedOSPlatform("windows")]
internal abstract class _NewConstraintCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="type">Type of the constraint: UNIQUE, CHECK or FOREIGN_KEY.</param>
	protected _NewConstraintCommand(CatalogConstraintType type)
	{
		ConstraintType = type;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected properties                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type of the constraint.</summary>
	protected CatalogConstraintType ConstraintType
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public abstract string Key { get; }


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public abstract string Text { get; }


	/// <inheritdoc/>
	public int Order
	{
		get { return (21 + (int) ConstraintType); }
	}


	/// <inheritdoc/>
	/// <remarks>Available for user tables and their "Constraints" folder.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return _SqliteObjects._IsUserTable(_GetTable(item));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqliteTableItem table = (_GetTable(context.Item) ?? throw new InvalidOperationException("The item has no table."));
		return _TableEditor._EditAsync(table, null, false, context, ConstraintType);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table of an item.</summary>
	/// <param name="item">Item: a table or its "Constraints" folder.</param>
	/// <returns>Returns the table, NULL for other items.</returns>
	private static SqliteTableItem? _GetTable(ICatalogItem item)
	{
		return ((item is SqliteTableItem or CatalogFolder) ? _SqliteObjects._GetTable(item, CatalogKind.Constraint) : null);
	}
}
