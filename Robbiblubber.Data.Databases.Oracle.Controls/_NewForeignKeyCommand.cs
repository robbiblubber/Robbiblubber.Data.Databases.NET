namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Foreign Key… for Oracle tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _NewForeignKeyCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewForeignKeyCommand(): base("new.foreignkey", CatalogCommandKind.NEW, "oracle:command.new.foreignkey", "&Foreign Key…", 22)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for tables of user schemas and their "Constraints" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_OracleEditors._GetTable(item, CatalogKind.Constraint, CatalogKind.Table) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		OracleTableItem target = (_OracleEditors._GetTable(context.Item, CatalogKind.Constraint, CatalogKind.Table) ?? throw new InvalidOperationException("The item has no table."));
		return _TableEditor._EditAsync(target, context, newConstraint: CatalogConstraintType.FOREIGN_KEY);
	}
}
