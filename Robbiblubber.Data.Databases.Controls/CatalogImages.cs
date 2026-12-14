namespace Robbiblubber.Data.Databases.Controls;

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.Versioning;



/// <summary>This class creates the images of catalog items and providers.</summary>
/// <remarks><para>The image of an item is resolved in this order, the first image found is used:</para>
/// <list type="number">
///   <item>the image for the icon key from the visuals of the provider (<see cref="IDbProviderVisuals.GetIconKey"/>),</item>
///   <item>the image for the icon key from the default visuals,</item>
///   <item>the image for the base kind (<see cref="CatalogKind.Base"/>) from the visuals of the provider, then from the default
///         visuals,</item>
///   <item>the image for <see cref="DefaultProviderVisuals.OBJECT_ICON"/>.</item>
/// </list>
/// <para>One overlay is drawn on top, chosen by the flags in this order: <see cref="CatalogItemFlag.INVALID"/>,
///          <see cref="CatalogItemFlag.CURRENT"/>, <see cref="CatalogItemFlag.PRIMARY_KEY"/>, <see cref="CatalogItemFlag.FOREIGN_KEY"/>,
///          <see cref="CatalogItemFlag.NOT_NULL"/>. Items with <see cref="CatalogItemFlag.SYSTEM"/> are drawn gray and lighter; the
///          overlay keeps its colors.</para>
/// <para>Images are drawn from the 16 pixel source up to 16 pixels and from the 32 pixel source above; other sizes are
///          scaled.</para>
/// <para>A host provider with a guest (<see cref="IDbHostProvider"/>) is drawn with the image of the guest and the image of the
///          host small in the lower right corner, for example MariaDB over ODBC.</para>
/// <para>For tree and list views, <see cref="CatalogImageList"/> keeps the images of a control in an image list.</para></remarks>
[SupportedOSPlatform("windows")]
public static class CatalogImages
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Icon key of the overlay for invalid items.</summary>
	public const string OVERLAY_INVALID = "overlay.invalid";

	/// <summary>Icon key of the overlay for the current database of the connection.</summary>
	public const string OVERLAY_CURRENT = "overlay.current";

	/// <summary>Icon key of the overlay for primary key columns.</summary>
	public const string OVERLAY_PRIMARY_KEY = "overlay.pk";

	/// <summary>Icon key of the overlay for foreign key columns.</summary>
	public const string OVERLAY_FOREIGN_KEY = "overlay.fk";

	/// <summary>Icon key of the overlay for columns that do not allow NULL values.</summary>
	public const string OVERLAY_NOT_NULL = "overlay.nn";

	/// <summary>Icon key of the overlay for locked connection files.</summary>
	public const string OVERLAY_LOCKED = "overlay.lock";

	/// <summary>Icon key of an empty image, for example for placeholder nodes; an overlay is still drawn.</summary>
	public const string NO_ICON = "@none";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opacity of system items.</summary>
	private const float _SYSTEM_OPACITY = 0.6f;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for drawing shared images.</summary>
	private static readonly object _Lock = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the source size for a size.</summary>
	/// <param name="size">Size in pixels.</param>
	/// <returns>Returns 16 or 32.</returns>
	internal static int _GetSourceSize(int size)
	{
		return ((size > 16) ? 32 : 16);
	}


	/// <summary>Gets the overlay for flags.</summary>
	/// <param name="flags">Flags.</param>
	/// <returns>Returns the icon key of the overlay, NULL for no overlay.</returns>
	internal static string? _GetOverlay(CatalogItemFlag flags)
	{
		if(flags.HasFlag(CatalogItemFlag.INVALID)) { return OVERLAY_INVALID; }
		if(flags.HasFlag(CatalogItemFlag.CURRENT)) { return OVERLAY_CURRENT; }
		if(flags.HasFlag(CatalogItemFlag.PRIMARY_KEY)) { return OVERLAY_PRIMARY_KEY; }
		if(flags.HasFlag(CatalogItemFlag.FOREIGN_KEY)) { return OVERLAY_FOREIGN_KEY; }
		if(flags.HasFlag(CatalogItemFlag.NOT_NULL)) { return OVERLAY_NOT_NULL; }

		return null;
	}


	/// <summary>Gets the image specification of a catalog item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the specification.</returns>
	internal static _CatalogImageSpec _GetSpec(ICatalogItem item)
	{
		return _GetSpec(item, item.Flags);
	}


	/// <summary>Gets the image specification of a catalog item with other flags.</summary>
	/// <param name="item">Item.</param>
	/// <param name="flags">Flags used instead of the flags of the item.</param>
	/// <returns>Returns the specification.</returns>
	internal static _CatalogImageSpec _GetSpec(ICatalogItem item, CatalogItemFlag flags)
	{
		IDbProviderVisuals visuals = DbProviderVisuals.Find(item.Catalog.Provider);
		return new(visuals, visuals.GetIconKey(item), item.Kind.Base?.Key, _GetOverlay(flags), flags.HasFlag(CatalogItemFlag.SYSTEM));
	}


	/// <summary>Gets the image specification of a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the specification.</returns>
	internal static _CatalogImageSpec _GetSpec(IDbProvider provider)
	{
		if((provider is IDbHostProvider host) && (host.Guest is IDbProvider guest))
		{
			return new(DbProviderVisuals.Find(guest), null, null, null, false, DbProviderVisuals.Find(provider));
		}
		return new(DbProviderVisuals.Find(provider), null, null, null, false);
	}


	/// <summary>Gets the image specification of a provider type.</summary>
	/// <param name="descriptor">Provider descriptor.</param>
	/// <returns>Returns the specification.</returns>
	internal static _CatalogImageSpec _GetSpec(DbProviderDescriptor descriptor)
	{
		return new(DbProviderVisuals.Find(descriptor.Key), null, null, null, false);
	}


	/// <summary>Gets the image specification of an icon key of the default visuals.</summary>
	/// <param name="iconKey">Icon key.</param>
	/// <param name="overlay">Icon key of the overlay, NULL for no overlay.</param>
	/// <returns>Returns the specification.</returns>
	internal static _CatalogImageSpec _GetSpec(string iconKey, string? overlay = null)
	{
		return new(DbProviderVisuals.Default, iconKey, null, overlay, false);
	}


	/// <summary>Creates an image.</summary>
	/// <param name="spec">Specification.</param>
	/// <param name="size">Size in pixels.</param>
	/// <param name="dark">Determines if the image for dark themes is created.</param>
	/// <returns>Returns a new image.</returns>
	internal static Bitmap _Create(_CatalogImageSpec spec, int size, bool dark)
	{
		int src = _GetSourceSize(size);
		Image? image;

		if(spec.IconKey is null)
		{
			image = (spec.Visuals.GetProviderImage(src, dark) ?? DbProviderVisuals.Default.GetProviderImage(src, dark));
		}
		else if(spec.IconKey == NO_ICON) { image = null; }
		else
		{
			image = _Find(spec.Visuals, spec.IconKey, src, dark);
			if((image is null) && (spec.BaseKey is not null)) { image = _Find(spec.Visuals, spec.BaseKey, src, dark); }
		}
		if(spec.IconKey != NO_ICON) { image ??= DbProviderVisuals.Default.GetImage(DefaultProviderVisuals.OBJECT_ICON, src, dark); }

		Image? overlay = ((spec.Overlay is null) ? null : _Find(spec.Visuals, spec.Overlay, src, dark));
		Image? badge = spec.Badge?.GetProviderImage(src, dark);
		Bitmap rval = new(size, size, PixelFormat.Format32bppArgb);

		lock(_Lock)
		{
			using Graphics g = Graphics.FromImage(rval);
			g.InterpolationMode = ((size == src) ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic);
			g.PixelOffsetMode = PixelOffsetMode.Half;

			Rectangle r = new(0, 0, size, size);
			if(image is not null)
			{
				using ImageAttributes? attributes = (spec.IsSystem ? _CreateSystemAttributes() : null);
				g.DrawImage(image, r, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
			}
			if(overlay is not null) { g.DrawImage(overlay, r, 0, 0, overlay.Width, overlay.Height, GraphicsUnit.Pixel); }
			if(badge is not null)
			{
				int n = ((size + 1) / 2);
				g.InterpolationMode = InterpolationMode.HighQualityBicubic;
				g.DrawImage(badge, new Rectangle(size - n, size - n, n, n), 0, 0, badge.Width, badge.Height, GraphicsUnit.Pixel);
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an image from visuals, then from the default visuals.</summary>
	/// <param name="visuals">Visuals.</param>
	/// <param name="iconKey">Icon key.</param>
	/// <param name="size">Source size.</param>
	/// <param name="dark">Determines if the image for dark themes is returned.</param>
	/// <returns>Returns the image, NULL if neither provides one.</returns>
	private static Image? _Find(IDbProviderVisuals visuals, string iconKey, int size, bool dark)
	{
		return (visuals.GetImage(iconKey, size, dark) ?? ((visuals == DbProviderVisuals.Default) ? null : DbProviderVisuals.Default.GetImage(iconKey, size, dark)));
	}


	/// <summary>Creates the image attributes for system items.</summary>
	/// <returns>Returns the attributes.</returns>
	private static ImageAttributes _CreateSystemAttributes()
	{
		ImageAttributes rval = new();
		rval.SetColorMatrix(new ColorMatrix(
		[
			[0.3f, 0.3f, 0.3f, 0, 0],
			[0.59f, 0.59f, 0.59f, 0, 0],
			[0.11f, 0.11f, 0.11f, 0, 0],
			[0, 0, 0, _SYSTEM_OPACITY, 0],
			[0, 0, 0, 0, 1]
		]));
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the image of a catalog item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="size">Size in pixels.</param>
	/// <param name="dark">Determines if the image for dark themes is created.</param>
	/// <returns>Returns a new image; the caller disposes it.</returns>
	public static Bitmap CreateImage(ICatalogItem item, int size = 16, bool dark = false)
	{
		ArgumentNullException.ThrowIfNull(item);
		ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);

		return _Create(_GetSpec(item), size, dark);
	}


	/// <summary>Creates the image of a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="size">Size in pixels.</param>
	/// <param name="dark">Determines if the image for dark themes is created.</param>
	/// <returns>Returns a new image; the caller disposes it.</returns>
	public static Bitmap CreateImage(IDbProvider provider, int size = 16, bool dark = false)
	{
		ArgumentNullException.ThrowIfNull(provider);
		ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);

		return _Create(_GetSpec(provider), size, dark);
	}


	/// <summary>Creates the image of a provider type.</summary>
	/// <param name="descriptor">Provider descriptor.</param>
	/// <param name="size">Size in pixels.</param>
	/// <param name="dark">Determines if the image for dark themes is created.</param>
	/// <returns>Returns a new image; the caller disposes it.</returns>
	public static Bitmap CreateImage(DbProviderDescriptor descriptor, int size = 16, bool dark = false)
	{
		ArgumentNullException.ThrowIfNull(descriptor);
		ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);

		return _Create(_GetSpec(descriptor), size, dark);
	}


	/// <summary>Creates an image of the default visuals.</summary>
	/// <param name="iconKey">Icon key, for example <c>folder</c>.</param>
	/// <param name="size">Size in pixels.</param>
	/// <param name="dark">Determines if the image for dark themes is created.</param>
	/// <param name="overlay">Icon key of the overlay, for example <see cref="OVERLAY_LOCKED"/>; NULL for no overlay.</param>
	/// <returns>Returns a new image; the caller disposes it.</returns>
	public static Bitmap CreateImage(string iconKey, int size = 16, bool dark = false, string? overlay = null)
	{
		ArgumentNullException.ThrowIfNull(iconKey);
		ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);

		return _Create(_GetSpec(iconKey, overlay), size, dark);
	}
}
