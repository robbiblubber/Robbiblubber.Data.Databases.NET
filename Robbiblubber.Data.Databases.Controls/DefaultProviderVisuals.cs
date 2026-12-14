namespace Robbiblubber.Data.Databases.Controls;

using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.Versioning;



/// <summary>This class implements the default visuals and is the base class for the visuals of DBMS implementations.</summary>
/// <remarks><para>The default visuals contain an image for each common <see cref="CatalogKind"/>, an image for unknown objects
///          (<see cref="OBJECT_ICON"/>), for connections (<see cref="CONNECTION_ICON"/>), for unique indexes
///          (<see cref="UNIQUE_INDEX_ICON"/>), for the types of constraints (<see cref="PRIMARY_KEY_ICON"/>,
///          <see cref="FOREIGN_KEY_ICON"/>, <see cref="UNIQUE_CONSTRAINT_ICON"/>; CHECK constraints have the image of the kind), for
///          connection files (<see cref="FILE_ICON"/>) and the overlays used by <see cref="CatalogImages"/>.</para>
///          <para>The image of the provider type is the image for <see cref="PROVIDER_ICON"/>; visuals without one show the
///          connection image.</para>
///          <para>Derived classes provide own images by overriding <see cref="GetImage"/> and loading them with
///          <see cref="_LoadImage"/> from their assembly; keys they do not know are passed to the base method.</para>
///          <para>Images are embedded resources named <c>&lt;prefix&gt;&lt;size&gt;.&lt;key&gt;.png</c>, dark variants
///          <c>&lt;prefix&gt;&lt;size&gt;.&lt;key&gt;_dark.png</c>; a missing dark variant is replaced by the light one.</para></remarks>
/// <example><code>
/// [DbProviderVisuals("oracle")]
/// public sealed class OracleVisuals: DefaultProviderVisuals
/// {
///     public override Image? GetImage(string iconKey, int size, bool dark)
///     {
///         return (_LoadImage(typeof(OracleVisuals).Assembly, "Robbiblubber.Data.Databases.Oracle.Controls.Catalog.", iconKey, size, dark)
///                 ?? base.GetImage(iconKey, size, dark));
///     }
/// }
/// </code></example>
[SupportedOSPlatform("windows")]
public class DefaultProviderVisuals: IDbProviderVisuals
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Icon key for objects without an image.</summary>
	public const string OBJECT_ICON = "object";

	/// <summary>Icon key for connections.</summary>
	public const string CONNECTION_ICON = "connection";

	/// <summary>Icon key for unique indexes.</summary>
	public const string UNIQUE_INDEX_ICON = "index_unique";

	/// <summary>Icon key for primary key constraints.</summary>
	public const string PRIMARY_KEY_ICON = "constraint_pk";

	/// <summary>Icon key for foreign key constraints.</summary>
	public const string FOREIGN_KEY_ICON = "constraint_fk";

	/// <summary>Icon key for UNIQUE constraints.</summary>
	public const string UNIQUE_CONSTRAINT_ICON = "constraint_unique";

	/// <summary>Icon key for connection files.</summary>
	public const string FILE_ICON = "file";

	/// <summary>Icon key for folders.</summary>
	public const string FOLDER_ICON = "folder";

	/// <summary>Icon key for the image of the provider type, for example <c>Catalog.16.provider.png</c> in the assembly of the
	///          visuals.</summary>
	public const string PROVIDER_ICON = "provider";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resource name prefix of the default images.</summary>
	private const string _RESOURCE_PREFIX = "Robbiblubber.Data.Databases.Controls.Catalog.";

	/// <summary>Suffix of dark variants.</summary>
	private const string _DARK_SUFFIX = "_dark";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loaded images by assembly and resource name; NULL for missing resources.</summary>
	private static readonly ConcurrentDictionary<(Assembly Assembly, string Name), Image?> _Images = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="providerKey">Provider key, an empty string for the default visuals.</param>
	public DefaultProviderVisuals(string providerKey)
	{
		ArgumentNullException.ThrowIfNull(providerKey);
		ProviderKey = providerKey;
	}


	/// <summary>Creates a new instance of this class.</summary>
	/// <remarks>The provider key is taken from the <see cref="DbProviderVisualsAttribute"/> of the class.</remarks>
	/// <exception cref="InvalidOperationException">Thrown when the class has no <see cref="DbProviderVisualsAttribute"/>.</exception>
	protected DefaultProviderVisuals()
	{
		ProviderKey = (GetType().GetCustomAttribute<DbProviderVisualsAttribute>(false)?.ProviderKey ??
					   throw new InvalidOperationException($"Type {GetType().FullName} has no DbProviderVisuals attribute."));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads a resource image.</summary>
	/// <param name="assembly">Assembly.</param>
	/// <param name="name">Resource name.</param>
	/// <returns>Returns the image, NULL if the resource does not exist.</returns>
	private static Image? _Load(Assembly assembly, string name)
	{
		return _Images.GetOrAdd((assembly, name), m =>
		{
			using Stream? s = m.Assembly.GetManifestResourceStream(m.Name);
			if(s is null) { return null; }

			using Image source = Image.FromStream(s);
			return new Bitmap(source);
		});
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected static methods                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads an image from the embedded resources of an assembly.</summary>
	/// <param name="assembly">Assembly.</param>
	/// <param name="prefix">Resource name prefix, for example <c>Robbiblubber.Data.Databases.Oracle.Controls.Catalog.</c>.</param>
	/// <param name="iconKey">Icon key.</param>
	/// <param name="size">Source size: 16 or 32.</param>
	/// <param name="dark">Determines if the image for dark themes is loaded.</param>
	/// <returns>Returns the image, NULL if the assembly contains no image for the key.</returns>
	/// <remarks>Images are loaded once and cached.</remarks>
	protected static Image? _LoadImage(Assembly assembly, string prefix, string iconKey, int size, bool dark)
	{
		ArgumentNullException.ThrowIfNull(assembly);
		ArgumentNullException.ThrowIfNull(prefix);
		ArgumentNullException.ThrowIfNull(iconKey);

		string name = prefix + size.ToString() + "." + iconKey;
		return ((dark ? _Load(assembly, name + _DARK_SUFFIX + ".png") : null) ?? _Load(assembly, name + ".png"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbProviderVisuals                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string ProviderKey
	{
		get;
	}


	/// <inheritdoc/>
	/// <remarks>Returns the image for <see cref="PROVIDER_ICON"/>; if there is none in the size, the 16 pixel image, which is then
	///          scaled. Without an image for <see cref="PROVIDER_ICON"/>, returns the connection image.</remarks>
	public virtual Image? GetProviderImage(int size, bool dark)
	{
		return (GetImage(PROVIDER_ICON, size, dark) ?? ((size != 16) ? GetImage(PROVIDER_ICON, 16, dark) : null) ??
				GetImage(CONNECTION_ICON, size, dark));
	}


	/// <inheritdoc/>
	/// <remarks>Returns <see cref="UNIQUE_INDEX_ICON"/> for unique indexes, the icons of the constraint types for constraints, the
	///          key of the target kind for references (<see cref="IReferenceItem"/>), otherwise the key of the item kind.</remarks>
	public virtual string GetIconKey(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		if((item.Kind == CatalogKind.Index) && item.Flags.HasFlag(CatalogItemFlag.UNIQUE)) { return UNIQUE_INDEX_ICON; }
		if(item is IConstraintItem constraint)
		{
			switch(constraint.ConstraintType)
			{
				case CatalogConstraintType.PRIMARY_KEY: return PRIMARY_KEY_ICON;
				case CatalogConstraintType.FOREIGN_KEY: return FOREIGN_KEY_ICON;
				case CatalogConstraintType.UNIQUE: return UNIQUE_CONSTRAINT_ICON;
			}
		}
		if(item is IReferenceItem reference) { return reference.TargetKind.Key; }
		return item.Kind.Key;
	}


	/// <inheritdoc/>
	public virtual Image? GetImage(string iconKey, int size, bool dark)
	{
		return _LoadImage(typeof(DefaultProviderVisuals).Assembly, _RESOURCE_PREFIX, iconKey, size, dark);
	}


	/// <inheritdoc/>
	/// <remarks>Returns a <see cref="DefaultProviderEditor"/>.</remarks>
	public virtual IProviderEditor CreateEditor()
	{
		return new DefaultProviderEditor();
	}


	/// <inheritdoc/>
	/// <remarks>Returns a <see cref="DefaultOptionsEditor"/>.</remarks>
	public virtual IOptionsEditor CreateOptionsEditor()
	{
		return new DefaultOptionsEditor();
	}
}
