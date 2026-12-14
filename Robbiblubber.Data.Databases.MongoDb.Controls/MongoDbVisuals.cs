namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the visuals of the MongoDB provider.</summary>
/// <remarks>The provider has an image of its own; catalog items use the default images, the kinds of MongoDB
///          (<see cref="MongoDbKinds"/>) those of their base kinds: collections and time series collections tables, views views and
///          fields columns.</remarks>
[SupportedOSPlatform("windows")]
[DbProviderVisuals(MongoDbProviderDescriptor.KEY)]
public sealed class MongoDbVisuals: DefaultProviderVisuals
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Prefix of the image resources.</summary>
	private const string _RESOURCE_PREFIX = "Robbiblubber.Data.Databases.MongoDb.Controls.Catalog.";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public MongoDbVisuals(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DefaultProviderVisuals                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Kinds of MongoDB without an image of their own use the image of their base kind.</remarks>
	public override string GetIconKey(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		if((item.Kind.Base is CatalogKind kind) && (GetImage(item.Kind.Key, 16, false) is null)) { return kind.Key; }
		return base.GetIconKey(item);
	}


	/// <inheritdoc/>
	public override Image? GetImage(string iconKey, int size, bool dark)
	{
		return (_LoadImage(typeof(MongoDbVisuals).Assembly, _RESOURCE_PREFIX, iconKey, size, dark) ?? base.GetImage(iconKey, size, dark));
	}
}
