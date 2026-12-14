namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Server Activity…" of a PostgreSQL database: it opens the window with the sessions
///          and locks of the server (<see cref="_ActivityWindow"/>).</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _ActivityCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _ActivityCommand(): base("activity", CatalogCommandKind.MONITOR, "postgresql:command.activity", "Server &Activity…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is PostgreSqlDatabaseItem);
	}


	/// <inheritdoc/>
	/// <remarks>The window is not modal; the command returns when it is shown.</remarks>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		_ActivityWindow._Show(context.Item, context);
		return Task.FromResult(CatalogCommandResult.None);
	}
}
