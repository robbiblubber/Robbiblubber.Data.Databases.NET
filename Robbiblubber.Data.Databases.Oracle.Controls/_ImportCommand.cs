namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Import… for the Oracle server and user schemas: it runs an SQL script file.</summary>
/// <remarks>For a schema, the script runs in that schema (<see cref="OracleScriptOptions.Schema"/>).</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _ImportCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "import"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.IMPORT; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.import".LookUp("Import…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for the server and user schemas.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is OracleServerItem) || _EditorCommand._IsUserSchema(item));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		if(!IsAvailable(context.Item)) { throw new InvalidOperationException("The item is neither the server nor a user schema."); }

		using _ImportEditor editor = new(context.Item.Catalog, (context.Item as OracleSchemaItem));
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
