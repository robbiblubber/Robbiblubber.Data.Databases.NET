namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class supplies the menu images and their dark variants.</summary>
/// <remarks><para>In dark themes, a menu item shows the image resource with the suffix <c>_dark</c> from
///          <c>Properties\Resources.resx</c> if there is one: for an item whose image was set with <see cref="_Set"/> the dark variant
///          of that image (<c>_MenuEditCopy_dark</c> for <c>_MenuEditCopy</c>), otherwise the dark variant named like the item.
///          Items with the same name as an item set with <see cref="_Set"/>, for example in a context menu that mirrors the main
///          menu, show the same dark variant.</para>
///          <para>Items whose images do not come from a resource, for example commands of plug-ins, get their dark variant with
///          <see cref="_SetDark"/>.</para>
///          <para>Without a dark variant, the theme manager lightens the dark outlines of the image.</para></remarks>
[SupportedOSPlatform("windows")]
internal static class _DarkImages
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Suffix of the resource names of the dark variants.</summary>
	private const string _SUFFIX = "_dark";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Dark variants by item name, NULL if an item has none.</summary>
	private static readonly Dictionary<string, Image?> _Images = new();

	/// <summary>Image resources of the items whose images were set with <see cref="_Set"/>.</summary>
	private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ToolStripItem, string> _Items = new();

	/// <summary>Image resources by item name, for items with a name whose images were set with <see cref="_Set"/>.</summary>
	private static readonly Dictionary<string, string> _Names = new();

	/// <summary>Dark variants of items whose images do not come from a resource (see <see cref="_SetDark"/>).</summary>
	private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ToolStripItem, Image> _Own = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Lets the menus show the dark variants of their images in dark themes.</summary>
	internal static void _Enable()
	{
		ThemeManager.ResolveImage -= _ThemeManager_ResolveImage;
		ThemeManager.ResolveImage += _ThemeManager_ResolveImage;
	}


	/// <summary>Sets the image of a menu item from an image resource and remembers the resource for the dark variant.</summary>
	/// <typeparam name="T">Type of the item.</typeparam>
	/// <param name="item">Item.</param>
	/// <param name="resource">Name of the image resource, for example <c>_MenuEditCopy</c>.</param>
	/// <returns>Returns the item.</returns>
	internal static T _Set<T>(T item, string resource) where T: ToolStripItem
	{
		item.Image = (Properties.Resources.ResourceManager.GetObject(resource) as Image);
		_Items.AddOrUpdate(item, resource);
		if(!string.IsNullOrEmpty(item.Name)) { _Names[item.Name] = resource; }

		return item;
	}


	/// <summary>Sets the dark variant of the image of a menu item whose image does not come from a resource.</summary>
	/// <param name="item">Item.</param>
	/// <param name="dark">Dark variant; it stays owned by the caller.</param>
	internal static void _SetDark(ToolStripItem item, Image dark)
	{
		_Own.AddOrUpdate(item, dark);
	}


	/// <summary>Gets the dark variant of the image of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the image, NULL if there is no dark variant. The image is cached and owned by this class, or by the caller
	///          of <see cref="_SetDark"/>.</returns>
	internal static Image? _Get(ToolStripItem item)
	{
		if(_Own.TryGetValue(item, out Image? own)) { return own; }
		if(_Items.TryGetValue(item, out string? resource)) { return _Get(resource); }
		if(string.IsNullOrEmpty(item.Name)) { return null; }

		return _Get(_Names.TryGetValue(item.Name, out resource) ? resource : item.Name);
	}


	/// <summary>Gets the dark variant of an image resource.</summary>
	/// <param name="name">Name of the image resource, or of an item named like the resource.</param>
	/// <returns>Returns the image, NULL if there is no dark variant. The image is cached and owned by this class.</returns>
	internal static Image? _Get(string name)
	{
		if(_Images.TryGetValue(name, out Image? rval)) { return rval; }

		try
		{
			rval = Properties.Resources.ResourceManager.GetObject(name + _SUFFIX) as Image;
		}
		catch(Exception) { rval = null; }

		_Images.Add(name, rval);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>An image of a menu is drawn: in dark themes, the dark variant of the item is shown if there is one.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private static void _ThemeManager_ResolveImage(object? sender, ThemeImageEventArgs e)
	{
		if(!e.Theme.IsDark) return;

		if((e.Source is ToolStripItem item) && (item.Image is not null) && (_Get(item) is Image dark))
		{
			e.Image = dark;
		}
	}
}
