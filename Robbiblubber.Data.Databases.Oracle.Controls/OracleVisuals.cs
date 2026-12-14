namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the visuals of the Oracle provider.</summary>
/// <remarks>The provider has an image of its own; catalog items use the default images (see <see cref="GetIconKey"/>).</remarks>
[SupportedOSPlatform("windows")]
[DbProviderVisuals(OracleProviderDescriptor.KEY)]
public sealed class OracleVisuals: DefaultProviderVisuals
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Prefix of the image resources.</summary>
	private const string _RESOURCE_PREFIX = "Robbiblubber.Data.Databases.Oracle.Controls.Catalog.";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public OracleVisuals(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DefaultProviderVisuals                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Database links use the icon of connections, partitions and objects in the recycle bin the icon of tables, profiles
	///          the icon of users, tablespaces the icon of files, directories the icon of folders and contexts the icon of
	///          packages.</remarks>
	public override string GetIconKey(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		if(GetImage(item.Kind.Key, 16, false) is null)
		{
			if(item.Kind == OracleKinds.DatabaseLink) { return CONNECTION_ICON; }
			if((item.Kind == OracleKinds.Partition) || (item.Kind == OracleKinds.RecycledObject)) { return CatalogKind.Table.Key; }
			if(item.Kind == OracleKinds.Profile) { return CatalogKind.User.Key; }
			if(item.Kind == OracleKinds.Tablespace) { return FILE_ICON; }
			if(item.Kind == OracleKinds.Directory) { return FOLDER_ICON; }
			if(item.Kind == OracleKinds.Context) { return CatalogKind.Package.Key; }
		}
		return base.GetIconKey(item);
	}


	/// <inheritdoc/>
	public override Image? GetImage(string iconKey, int size, bool dark)
	{
		return (_LoadImage(typeof(OracleVisuals).Assembly, _RESOURCE_PREFIX, iconKey, size, dark) ?? base.GetImage(iconKey, size, dark));
	}
}
