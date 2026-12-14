namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of sequences for PostgreSQL sequences.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _SequencePropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _SequencePropertiesCommand(): base("properties.sequence", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for sequences outside the system schemas; sequences of identity columns are shown read-only.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is PostgreSqlObjectItem sequence) && (sequence.Kind == CatalogKind.Sequence) && (!sequence.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlObjectItem sequence = ((context.Item as PostgreSqlObjectItem) ?? throw new InvalidOperationException("The item is no sequence."));
		return _SequenceEditor._EditAsync(sequence, context);
	}
}
