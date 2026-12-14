namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Index… for H2 tables.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _NewIndexCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewIndexCommand(): base("new.index", CatalogCommandKind.NEW, "h2:command.new.index", "&Index…", 30)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for tables outside the system schemas and their "Indexes" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is H2TableItem or CatalogFolder) && _H2Editors._IsTable(_H2Editors._GetTable(item, CatalogKind.Index)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2TableItem table = (_H2Editors._GetTable(context.Item, CatalogKind.Index) ?? throw new InvalidOperationException("The item has no table."));
		return _IndexEditor._CreateAsync(table, context);
	}
}
