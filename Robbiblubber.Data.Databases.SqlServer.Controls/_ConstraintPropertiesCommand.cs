namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;
using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of the constraints of SQL Server tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _ConstraintPropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _ConstraintPropertiesCommand(): base("properties.constraint", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 20)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for constraints of tables of user schemas; it opens the table editor on the constraint, for the primary
	///          key on its first column.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is SqlServerConstraintItem constraint) && (constraint.Table.Kind == CatalogKind.Table) && _SqlServerEditors._IsUserObject(constraint.Table, CatalogKind.Table));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		SqlServerConstraintItem constraint = ((context.Item as SqlServerConstraintItem) ?? throw new InvalidOperationException("The item is no constraint."));
		if(constraint.ConstraintType == CatalogConstraintType.PRIMARY_KEY) { return _TableEditor._EditAsync(constraint.Table, context, column: constraint.Columns.FirstOrDefault()); }
		return _TableEditor._EditAsync(constraint.Table, context, constraint: constraint.Name);
	}
}
