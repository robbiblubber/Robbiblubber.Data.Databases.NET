namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;
using Robbiblubber.Data.Databases.Controls;



/// <summary>This class is the base of the commands New › Foreign Key…, UNIQUE… and CHECK… for SQL Server tables.</summary>
[SupportedOSPlatform("windows")]
internal abstract class _NewConstraintCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Key.</param>
	/// <param name="type">Type of the constraint.</param>
	/// <param name="symbol">Symbol of the text.</param>
	/// <param name="defaultText">Default text.</param>
	protected _NewConstraintCommand(string key, CatalogConstraintType type, string symbol, string defaultText): base(key, CatalogCommandKind.NEW, symbol, defaultText, (21 + (int) type))
	{
		_ConstraintType = type;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type of the constraint.</summary>
	private CatalogConstraintType _ConstraintType
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for tables of user schemas that the editor can change, and their "Constraints" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return _SqlServerEditors._IsEditableTable(_SqlServerEditors._GetTable(item, CatalogKind.Constraint, CatalogKind.Table));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		SqlServerTableItem table = (_SqlServerEditors._GetTable(context.Item, CatalogKind.Constraint, CatalogKind.Table) ?? throw new InvalidOperationException("The item has no table."));
		return _TableEditor._EditAsync(table, context, newConstraint: _ConstraintType);
	}
}
