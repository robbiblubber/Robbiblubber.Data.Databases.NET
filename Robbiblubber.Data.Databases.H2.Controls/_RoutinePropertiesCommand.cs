namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… for H2 functions and procedures.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _RoutinePropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _RoutinePropertiesCommand(): base("properties.routine", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for functions and procedures outside the system schemas; aggregates are shown read-only.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_H2Editors._IsUserObject(item, CatalogKind.Function) || _H2Editors._IsUserObject(item, CatalogKind.Procedure));
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2ObjectItem routine = ((context.Item as H2ObjectItem) ?? throw new InvalidOperationException("The item is no function or procedure."));
		return _RoutineEditor._EditAsync(routine, context);
	}
}
