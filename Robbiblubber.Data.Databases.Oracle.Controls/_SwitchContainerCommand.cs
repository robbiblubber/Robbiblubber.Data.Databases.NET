namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command "Switch to Container…" of the database, which opens
///          <see cref="_SwitchContainerEditor"/>.</summary>
/// <remarks>The connection switches to the container in the explorer and in the tabs of the window
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>), on request also in the saved connection.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _SwitchContainerCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _SwitchContainerCommand(): base("switchcontainer", CatalogCommandKind.CONNECTION, "oracle:command.switchcontainer", "&Switch to Container…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the database, if the provider can switch (<see cref="OracleCapabilities.CHANGE_CONTAINER"/>).
	///          Whether the user may switch is only known when the command runs.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return ((item is OracleServerItem) && DbCapabilities.Supports(item, OracleCapabilities.CHANGE_CONTAINER));
	}


	/// <inheritdoc/>
	/// <exception cref="InvalidOperationException">Thrown when the database is no container database or the user may not
	///                                             switch.</exception>
	public override async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		OracleServerItem server = ((context.Item as OracleServerItem) ?? throw new InvalidOperationException("The item is no database."));
		OracleContainers containers = await server.LoadContainersAsync(context.CancellationToken);
		if(!containers.IsContainerDatabase)
		{
			throw new InvalidOperationException("oracle:switch.error.nocdb".LookUp("The database is no container database."));
		}
		if(!containers.CanSwitch)
		{
			throw new InvalidOperationException("oracle:switch.error.privilege".LookUp("Switching the container needs a common user with the privilege SET CONTAINER. Connect to the service of the pluggable database instead."));
		}

		using _SwitchContainerEditor editor = new(containers, context);
		return CatalogTaskDialog.Show(editor, context);
	}
}
