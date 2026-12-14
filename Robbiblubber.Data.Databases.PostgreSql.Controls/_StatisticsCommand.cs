namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Statistics…" of a PostgreSQL database or schema: it opens the window with the sizes
///          and the use of the tables and indexes (<see cref="_StatisticsWindow"/>).</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _StatisticsCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _StatisticsCommand(): base("statistics", CatalogCommandKind.MONITOR, "postgresql:command.statistics", "S&tatistics…", 11)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>It is available for the database and for user schemas.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is PostgreSqlDatabaseItem) || _PostgreSqlEditors._IsUserSchema(item));
	}


	/// <inheritdoc/>
	/// <remarks>The window is not modal; the command returns when it is shown.</remarks>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		_StatisticsWindow._Show(context.Item, context);
		return Task.FromResult(CatalogCommandResult.None);
	}
}
