namespace Robbiblubber.Data.Databases.Odbc.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command "Switch to Database…" of the databases of ODBC connections, which opens
///          <see cref="_SwitchDatabaseEditor"/>.</summary>
/// <remarks>The databases are the catalogs of the driver; the explorer shows them if the connection has several. The connection
///          switches to the database in the explorer and in the tabs of the window
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>, <see cref="OdbcProvider.ChangeDatabaseAsync"/>).</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(OdbcProviderDescriptor.KEY)]
internal sealed class _SwitchDatabaseCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "switchdatabase"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.CONNECTION; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "odbc:command.switchdatabase".LookUp("&Switch to Database…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for the databases except the current one and the system catalogs.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is OdbcContainerItem { IsCurrent: false, CatalogName: not null } database) && (database.Kind == CatalogKind.Database) &&
				(!database.Flags.HasFlag(CatalogItemFlag.SYSTEM)));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		OdbcContainerItem database = ((context.Item as OdbcContainerItem) ?? throw new InvalidOperationException("The item is no database."));
		using _SwitchDatabaseEditor editor = new(database, context);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
