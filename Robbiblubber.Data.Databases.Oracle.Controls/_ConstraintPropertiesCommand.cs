namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… for the constraints of Oracle tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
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
	/// <remarks>Available for the constraints of tables of user schemas; the editor shows the constraint on its page, a primary key on the page Columns.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is OracleConstraintItem constraint) && _OracleEditors._IsUserObject(constraint.Table, CatalogKind.Table));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		OracleConstraintItem item = ((context.Item as OracleConstraintItem) ?? throw new InvalidOperationException("The item is no constraint."));
		return _TableEditor._EditAsync(item.Table, context, constraint: item.Name);
	}
}
