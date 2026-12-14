namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class keeps the images of catalog items and providers for a control in an image list.</summary>
/// <remarks><para>Images are added on first use and identified by string keys, which are assigned to
///          <see cref="TreeNode.ImageKey"/> or <see cref="ListViewItem.ImageKey"/>. The image size follows the DPI of the owner
///          (16 pixels at 96 DPI) and the images follow its theme (<see cref="ThemeManager.GetTheme"/>): on a change all images
///          are created again under the same keys, so nodes and items keep their keys.</para>
///          <para>The list is used on the thread of the owner. The image list keeps the created images; they are released with
///          it.</para></remarks>
/// <example><code>
/// CatalogImageList images = new(treeView);
/// treeView.ImageList = images.ImageList;
///
/// node.ImageKey = node.SelectedImageKey = images.GetImageKey(item);
/// </code></example>
[SupportedOSPlatform("windows")]
public sealed class CatalogImageList: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Image specifications by key.</summary>
	private readonly Dictionary<string, _CatalogImageSpec> _Specs = new(StringComparer.Ordinal);

	/// <summary>Determines if the images are for a dark theme.</summary>
	private bool _Dark;

	/// <summary>Determines if the instance has been disposed.</summary>
	private bool _Disposed = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">Control that shows the images.</param>
	public CatalogImageList(Control owner)
	{
		ArgumentNullException.ThrowIfNull(owner);

		Owner = owner;
		_Dark = ThemeManager.GetTheme(owner).IsDark;
		ImageList = new() { ColorDepth = ColorDepth.Depth32Bit, ImageSize = new(_GetSize(), _GetSize()) };

		ThemeManager.ThemeChanged += _ThemeManager_ThemeChanged;
		owner.DpiChangedAfterParent += _Owner_DpiChanged;
		owner.HandleCreated += _Owner_DpiChanged;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the image size for the DPI of the owner.</summary>
	/// <returns>Returns the size in pixels.</returns>
	private int _GetSize()
	{
		return Math.Max(16, (int) Math.Round(16 * Owner.DeviceDpi / 96.0));
	}


	/// <summary>Adds an image.</summary>
	/// <param name="spec">Specification.</param>
	/// <returns>Returns the key.</returns>
	private string _Add(_CatalogImageSpec spec)
	{
		ObjectDisposedException.ThrowIf(_Disposed, this);

		if(_Specs.TryAdd(spec.Key, spec))
		{
			ImageList.Images.Add(spec.Key, CatalogImages._Create(spec, ImageList.ImageSize.Width, _Dark));
		}
		return spec.Key;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the control that shows the images.</summary>
	public Control Owner
	{
		get;
	}


	/// <summary>Gets the image list.</summary>
	public ImageList ImageList
	{
		get;
	}


	/// <summary>Gets if the images are for a dark theme.</summary>
	public bool IsDark
	{
		get { return _Dark; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the image key of a catalog item and adds its image if necessary.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the image key.</returns>
	public string GetImageKey(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		return _Add(CatalogImages._GetSpec(item));
	}


	/// <summary>Gets the image key of a catalog item with other flags and adds its image if necessary.</summary>
	/// <param name="item">Item.</param>
	/// <param name="flags">Flags used instead of the flags of the item, for example with <see cref="CatalogItemFlag.CURRENT"/> for
	///                     the database of the active tab.</param>
	/// <returns>Returns the image key.</returns>
	public string GetImageKey(ICatalogItem item, CatalogItemFlag flags)
	{
		ArgumentNullException.ThrowIfNull(item);
		return _Add(CatalogImages._GetSpec(item, flags));
	}


	/// <summary>Gets the image key of a provider and adds its image if necessary.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the image key.</returns>
	public string GetImageKey(IDbProvider provider)
	{
		ArgumentNullException.ThrowIfNull(provider);
		return _Add(CatalogImages._GetSpec(provider));
	}


	/// <summary>Gets the image key of an image of the default visuals and adds the image if necessary.</summary>
	/// <param name="iconKey">Icon key, for example <c>folder</c>.</param>
	/// <param name="overlay">Icon key of the overlay, for example <see cref="CatalogImages.OVERLAY_LOCKED"/>; NULL for no
	///                       overlay.</param>
	/// <returns>Returns the image key.</returns>
	public string GetImageKey(string iconKey, string? overlay = null)
	{
		ArgumentNullException.ThrowIfNull(iconKey);
		return _Add(CatalogImages._GetSpec(iconKey, overlay));
	}


	/// <summary>Creates all images again for the current theme and DPI of the owner.</summary>
	/// <remarks>Called automatically when the theme or the DPI changes; call it after registering visuals.</remarks>
	public void Refresh()
	{
		ObjectDisposedException.ThrowIf(_Disposed, this);

		_Dark = ThemeManager.GetTheme(Owner).IsDark;
		int size = _GetSize();

		ImageList.Images.Clear();
		if(ImageList.ImageSize.Width != size) { ImageList.ImageSize = new(size, size); }

		foreach(_CatalogImageSpec i in _Specs.Values)
		{
			ImageList.Images.Add(i.Key, CatalogImages._Create(i, size, _Dark));
		}
		Owner.Invalidate();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Dispose()
	{
		if(_Disposed) { return; }
		_Disposed = true;

		ThemeManager.ThemeChanged -= _ThemeManager_ThemeChanged;
		Owner.DpiChangedAfterParent -= _Owner_DpiChanged;
		Owner.HandleCreated -= _Owner_DpiChanged;

		ImageList.Dispose();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles a change of the application theme.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ThemeManager_ThemeChanged(object? sender, EventArgs e)
	{
		if(_Disposed || Owner.IsDisposed) { return; }

		if(Owner.InvokeRequired)
		{
			Owner.BeginInvoke(() => _ThemeManager_ThemeChanged(sender, e));
			return;
		}
		if(ThemeManager.GetTheme(Owner).IsDark != _Dark) { Refresh(); }
	}


	/// <summary>Handles a change of the DPI of the owner.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Owner_DpiChanged(object? sender, EventArgs e)
	{
		if(_Disposed) { return; }
		if(_GetSize() != ImageList.ImageSize.Width) { Refresh(); }
	}
}
