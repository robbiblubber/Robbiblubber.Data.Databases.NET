namespace Robbiblubber.Data.Databases;

using Robbiblubber.Localization;



/// <summary>This class represents a folder that groups catalog items, for example the tables of a schema.</summary>
/// <remarks>The name is looked up in the current locale on each access; the children are loaded by a function, so most folders do
///          not need a class of their own. Common folders use symbols with the prefix <c>databases</c>, for example
///          <c>databases:folder.tables</c>, DBMS-specific folders the provider key.</remarks>
/// <example><code>
/// new CatalogFolder(Catalog, this, "databases:folder.tables", "Tables", _LoadTablesAsync);
/// </code></example>
public class CatalogFolder: CatalogItemBase, ICatalogItem, ILocaleSymbolBearing
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default text.</summary>
	private readonly string _DefaultText;

	/// <summary>Function that loads the children.</summary>
	private readonly Func<CatalogFolder, CancellationToken, Task<IReadOnlyList<ICatalogItem>>> _Load;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item, NULL for a root folder.</param>
	/// <param name="symbol">Locale symbol of the name.</param>
	/// <param name="defaultText">Default text of the name.</param>
	/// <param name="load">Function that loads the children; it gets the folder and a cancellation token.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="contentKind">Kind of the items in the folder, the default value if it is unknown or mixed.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	public CatalogFolder(CatalogBase catalog, ICatalogItem? parent, string symbol, string defaultText,
						 Func<CatalogFolder, CancellationToken, Task<IReadOnlyList<ICatalogItem>>> load,
						 CatalogItemFlag flags = CatalogItemFlag.NONE, CatalogKind contentKind = default): base(catalog, parent, defaultText, CatalogKind.Folder, true, flags)
	{
		ArgumentNullException.ThrowIfNull(symbol);
		ArgumentNullException.ThrowIfNull(load);

		LocaleSymbol = symbol;
		_DefaultText = defaultText;
		_Load = load;
		ContentKind = contentKind;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of the items in the folder.</summary>
	/// <remarks>Commands that create objects use it to find out what a folder contains, for example "New Index" on the indexes of
	///          a table. It is the default value if the kind is unknown or the folder contains items of several kinds.</remarks>
	public CatalogKind ContentKind
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the names of the columns in the folder as a list, for example to copy the columns of a table.</summary>
	/// <param name="qualified">Determines if the qualified names are used (<see cref="ICatalogItem.QualifiedName"/>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names of the columns separated by commas, NULL if the folder does not contain columns
	///          (<see cref="ContentKind"/>).</returns>
	/// <remarks>The children are loaded if they have not been loaded yet.</remarks>
	public async Task<string?> GetColumnListAsync(bool qualified, CancellationToken cancellationToken = default)
	{
		if(ContentKind != CatalogKind.Column) { return null; }

		IReadOnlyList<ICatalogItem> children = await GetChildrenAsync(cancellationToken).ConfigureAwait(false);
		return string.Join(", ", children.Where(m => m.Kind == CatalogKind.Column).Select(m => (qualified && (!string.IsNullOrEmpty(m.QualifiedName))) ? m.QualifiedName : m.Name));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns the text in the current locale.</remarks>
	public override string Name
	{
		get { return LocaleSymbol.LookUp(_DefaultText); }
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return _Load(this, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ILocaleSymbolBearing                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string LocaleSymbol
	{
		get;
	}
}
