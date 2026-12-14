namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Column… for H2 tables: the table properties with a new column.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _NewColumnCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewColumnCommand(): base("new.column", CatalogCommandKind.NEW, "h2:command.new.column", "&Column…", 20)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for tables outside the system schemas and their "Columns" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is H2TableItem or CatalogFolder) && _H2Editors._IsTable(_H2Editors._GetTable(item, CatalogKind.Column)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2TableItem table = (_H2Editors._GetTable(context.Item, CatalogKind.Column) ?? throw new InvalidOperationException("The item has no table."));
		return _TableEditor._EditAsync(table, context, newColumn: true);
	}
}
