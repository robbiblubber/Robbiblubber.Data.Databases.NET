namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Statistics…" of the databases and the schemas of users, which opens
///          <see cref="_StatisticsWindow"/>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _StatisticsCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _StatisticsCommand(): base("statistics", CatalogCommandKind.MONITOR, "sqlserver:command.statistics", "S&tatistics…", 11)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the databases that can be accessed (all schemas) and for the schemas of users in them.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is SqlServerDatabaseItem { IsAccessible: true }) || _IsUserSchema(item));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		_StatisticsWindow._Show(context.Item, context);
		return Task.FromResult(CatalogCommandResult.None);
	}
}
