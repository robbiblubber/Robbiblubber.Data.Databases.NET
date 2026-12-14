namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Statistics…" of MongoDB databases, which opens <see cref="_StatisticsWindow"/> with the statistics of the database.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _StatisticsCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _StatisticsCommand(): base("statistics", CatalogCommandKind.MONITOR, "mongodb:command.statistics", "S&tatistics…", 30)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for databases but <c>$external</c>, which has no collections.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is MongoDbDatabaseItem { IsExternal: false });
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbDatabaseItem database = ((context.Item as MongoDbDatabaseItem) ?? throw new InvalidOperationException("The item is no database."));
		_StatisticsWindow._Show(database, context);
		return Task.FromResult(CatalogCommandResult.None);
	}
}
