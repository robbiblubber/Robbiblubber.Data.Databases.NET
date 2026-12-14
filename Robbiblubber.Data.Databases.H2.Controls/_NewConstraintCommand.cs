namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class is the base of the commands New › Unique Constraint…, Check Constraint… and Foreign Key… for H2 tables:
///          the table properties with a new constraint.</summary>
[SupportedOSPlatform("windows")]
internal abstract class _NewConstraintCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Type of the constraint.</summary>
	private readonly CatalogConstraintType _ConstraintType;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Key.</param>
	/// <param name="type">Type of the constraint: UNIQUE, CHECK or FOREIGN_KEY.</param>
	/// <param name="symbol">Symbol of the text.</param>
	/// <param name="defaultText">Default text.</param>
	protected _NewConstraintCommand(string key, CatalogConstraintType type, string symbol, string defaultText): base(key, CatalogCommandKind.NEW, symbol, defaultText, (21 + (int) type))
	{
		_ConstraintType = type;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for tables outside the system schemas and their "Constraints" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is H2TableItem or CatalogFolder) && _H2Editors._IsTable(_H2Editors._GetTable(item, CatalogKind.Constraint)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2TableItem table = (((context.Item is H2TableItem or CatalogFolder) ? _H2Editors._GetTable(context.Item, CatalogKind.Constraint) : null)
							 ?? throw new InvalidOperationException("The item has no table."));
		return _TableEditor._EditAsync(table, context, newConstraint: _ConstraintType);
	}
}
