namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Current Operations…" of the server, which opens <see cref="_ActivityWindow"/>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _ActivityCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _ActivityCommand(): base("activity", CatalogCommandKind.MONITOR, "mongodb:command.activity", "Current &Operations…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the server; reading the operations of other users needs the action <c>inprog</c>, which the window
	///          reports if it is missing.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is MongoDbServerItem);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		_ActivityWindow._Show(context.Item, context);
		return Task.FromResult(CatalogCommandResult.None);
	}
}
