namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Attach Database… for SQLite connections: a database file is attached with an alias.</summary>
/// <remarks>The database is attached to all connections of the application that belong to the explorer
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>), on request also to the saved connection.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _AttachCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "attach"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.CONNECTION; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.attach".LookUp("Attach Database…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for databases.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return (item is SqliteDatabaseItem);
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		using _AttachEditor editor = new((SqliteDatabaseItem) context.Item, context, false);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
