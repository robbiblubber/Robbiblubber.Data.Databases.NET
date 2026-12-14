namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Properties… for H2 domains.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _DomainPropertiesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _DomainPropertiesCommand(): base("properties.domain", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for domains outside the system schemas.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return _H2Editors._IsUserObject(item, CatalogKind.UserDefinedType);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2ObjectItem domain = ((context.Item as H2ObjectItem) ?? throw new InvalidOperationException("The item is no domain."));
		return _DomainEditor._EditAsync(domain, context);
	}
}
