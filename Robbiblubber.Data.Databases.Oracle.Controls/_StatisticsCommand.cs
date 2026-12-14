namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Statistics…" of the database and the schemas of users, which opens
///          <see cref="_StatisticsWindow"/>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _StatisticsCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _StatisticsCommand(): base("statistics", CatalogCommandKind.MONITOR, "oracle:command.statistics", "S&tatistics…", 11)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the database (all schemas of users) and for the schemas of users.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is OracleServerItem) || _IsUserSchema(item));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		_StatisticsWindow._Show(context.Item, context);
		return Task.FromResult(CatalogCommandResult.None);
	}
}
