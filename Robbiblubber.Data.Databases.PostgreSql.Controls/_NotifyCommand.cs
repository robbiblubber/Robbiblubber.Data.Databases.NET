namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Send Notification… for PostgreSQL databases, which sends a notification with
///          <c>NOTIFY</c>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NotifyCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NotifyCommand(): base("notify", CatalogCommandKind.MONITOR, "postgresql:command.notify", "Send &Notification…", 20)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the database of the connection.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is PostgreSqlDatabaseItem);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		using _NotifyEditor editor = new(context.Item.Catalog);
		return Task.FromResult(CatalogObjectDialog.Show(editor, context));
	}
}
