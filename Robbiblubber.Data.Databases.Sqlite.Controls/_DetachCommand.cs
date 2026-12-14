namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Detach Database… for attached SQLite databases.</summary>
/// <remarks>The database is detached from all connections of the application that belong to the explorer
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>), on request also from the saved connection.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _DetachCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "detach"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.CONNECTION; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.detach".LookUp("Detach Database…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 20; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for attached databases, not for the main database.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (item is SqliteDatabaseItem { IsAttached: true });
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		using _AttachEditor editor = new((SqliteDatabaseItem) context.Item, context, true);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
