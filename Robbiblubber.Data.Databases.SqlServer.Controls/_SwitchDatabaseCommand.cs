namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Switch to Database…" of the databases in the folder "Databases", which opens
///          <see cref="_SwitchDatabaseEditor"/>.</summary>
/// <remarks>The connection switches to the database in the explorer and in the tabs of the window
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>), on request also in the saved connection.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _SwitchDatabaseCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _SwitchDatabaseCommand(): base("switchdatabase", CatalogCommandKind.CONNECTION, "sqlserver:command.switchdatabase", "&Switch to Database…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the databases that can be accessed, except for the database of the connection, if the provider can
	///          switch (<see cref="SqlServerCapabilities.CHANGE_DATABASE"/>); not as guest of an ODBC connection.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is SqlServerDatabaseItem { IsHome: false, IsAccessible: true }) && DbCapabilities.Supports(item, SqlServerCapabilities.CHANGE_DATABASE));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		SqlServerDatabaseItem database = ((context.Item as SqlServerDatabaseItem) ?? throw new InvalidOperationException("The item is no database."));
		using _SwitchDatabaseEditor editor = new(database, context);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
