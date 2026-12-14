namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Session Activity…" of the server, which opens <see cref="_ActivityWindow"/>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _ActivityCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _ActivityCommand(): base("activity", CatalogCommandKind.MONITOR, "sqlserver:command.activity", "Session &Activity…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the server; reading the sessions needs the permission <c>VIEW SERVER STATE</c>, which the window
	///          reports if it is missing.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (item is SqlServerServerItem);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		_ActivityWindow._Show(context.Item, context);
		return Task.FromResult(CatalogCommandResult.None);
	}
}
