namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Profiler…" of MongoDB databases, which opens <see cref="_ProfilerWindow"/> with the profiler of the database.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _ProfilerCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _ProfilerCommand(): base("profiler", CatalogCommandKind.MONITOR, "mongodb:command.profiler", "Pro&filer…", 20)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for databases other than <c>local</c> and <c>$external</c>; changing the settings needs the action <c>enableProfiler</c>, which the window reports if it is missing.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_MongoDbEditors._GetSecurityDatabase(item) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbDatabaseItem database = (_MongoDbEditors._GetSecurityDatabase(context.Item) ?? throw new InvalidOperationException("The item is no database."));
		_ProfilerWindow._Show(database, context);
		return Task.FromResult(CatalogCommandResult.None);
	}
}
