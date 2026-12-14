namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides a base implementation for the visuals of the providers of the MySQL family.</summary>
/// <remarks><para>The kinds of the MySQL family (<see cref="MySqlBaseKinds"/>) use the images of procedures (events) and tables
///          (partitions), unless the visuals have images of their own for them.</para>
///          <para>Derived classes are marked with <see cref="DbProviderVisualsAttribute"/> and override
///          <see cref="DefaultProviderVisuals.GetImage"/> to add the images of their assembly, for example the image of the
///          provider type.</para></remarks>
[SupportedOSPlatform("windows")]
public abstract class MySqlBaseVisuals: DefaultProviderVisuals
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <remarks>The provider key is taken from the <see cref="DbProviderVisualsAttribute"/> of the class.</remarks>
	protected MySqlBaseVisuals(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DefaultProviderVisuals                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Events use the icon of procedures, partitions the icon of tables.</remarks>
	public override string GetIconKey(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		if(GetImage(item.Kind.Key, 16, false) is null)
		{
			if(item.Kind == MySqlBaseKinds.Event) { return CatalogKind.Procedure.Key; }
			if(item.Kind == MySqlBaseKinds.Partition) { return CatalogKind.Table.Key; }
		}
		return base.GetIconKey(item);
	}
}
