namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… for H2 constraints: the table properties with the constraint selected.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _ConstraintPropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _ConstraintPropertiesCommand(): base("properties.constraint", 20)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for constraints of tables the table editor shows; the primary key selects its first column.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is H2ConstraintItem constraint) && _H2Editors._IsTable(constraint.Table));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2ConstraintItem constraint = ((context.Item as H2ConstraintItem) ?? throw new InvalidOperationException("The item is no constraint."));
		if(constraint.ConstraintType == CatalogConstraintType.PRIMARY_KEY) { return _TableEditor._EditAsync(constraint.Table, context, column: constraint.Columns.FirstOrDefault()); }
		return _TableEditor._EditAsync(constraint.Table, context, constraint: constraint.Name);
	}
}
