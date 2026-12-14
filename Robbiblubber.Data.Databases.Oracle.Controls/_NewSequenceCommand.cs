namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Sequence… for Oracle schemas.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _NewSequenceCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewSequenceCommand(): base("new.sequence", CatalogCommandKind.NEW, "oracle:command.new.sequence", "&Sequence…", 20)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for user schemas and their "Sequences" folder.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_OracleEditors._GetSchema(item, CatalogKind.Sequence) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		OracleSchemaItem target = (_OracleEditors._GetSchema(context.Item, CatalogKind.Sequence) ?? throw new InvalidOperationException("The item has no schema."));
		return _SequenceEditor._CreateAsync(target, context);
	}
}
