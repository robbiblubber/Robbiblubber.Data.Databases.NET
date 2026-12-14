namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… of Oracle views.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _ViewPropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _ViewPropertiesCommand(): base("properties.view", CatalogCommandKind.PROPERTIES, "dbclient:command.properties", "Properties…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for views of user schemas.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is OracleTableItem) && _OracleEditors._IsUserObject(item, CatalogKind.View));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		OracleTableItem item = ((context.Item as OracleTableItem) ?? throw new InvalidOperationException("The item is no view."));
		return _ViewEditor._EditAsync(item, context);
	}
}
