namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the commands New › Unique Constraint…, Check Constraint… and Foreign Key… for PostgreSQL tables:
///          the table properties with a new constraint.</summary>
[SupportedOSPlatform("windows")]
internal abstract class _NewConstraintCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Symbol of the text.</summary>
	private readonly string _Symbol;

	/// <summary>Default text.</summary>
	private readonly string _DefaultText;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Key.</param>
	/// <param name="type">Type of the constraint: UNIQUE, CHECK or FOREIGN_KEY.</param>
	/// <param name="symbol">Symbol of the text.</param>
	/// <param name="defaultText">Default text.</param>
	protected _NewConstraintCommand(string key, CatalogConstraintType type, string symbol, string defaultText)
	{
		Key = key;
		_ConstraintType = type;
		_Symbol = symbol;
		_DefaultText = defaultText;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected properties                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type of the constraint.</summary>
	protected CatalogConstraintType _ConstraintType
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the table, or the table of a "Constraints" folder; NULL for other items.</returns>
	private static PostgreSqlTableItem? _GetTable(ICatalogItem item)
	{
		return ((item is PostgreSqlTableItem or CatalogFolder) ? _PostgreSqlEditors._GetTable(item, CatalogKind.Constraint) : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get;
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return _Symbol.LookUp(_DefaultText); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return (21 + (int) _ConstraintType); }
	}


	/// <inheritdoc/>
	/// <remarks>Available for tables, partitioned tables, partitions and their "Constraints" folder; foreign tables have none.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return _PostgreSqlEditors._IsEditableTable(_GetTable(item));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlTableItem table = (_GetTable(context.Item) ?? throw new InvalidOperationException("The item has no table."));
		return _TableEditor._EditAsync(table, context, newConstraint: _ConstraintType);
	}
}
