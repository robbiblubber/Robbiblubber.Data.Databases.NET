namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class represents an item of an Oracle catalog that is read from one row of the data dictionary: a user, role,
///          profile, tablespace, directory, context, partition or an object in the recycle bin.</summary>
/// <remarks>The properties are read with the item. The definition comes from <c>DBMS_METADATA.GET_DDL</c> where the user may
///          read it, otherwise it is written from the dictionary where that is possible.</remarks>
public sealed class OracleDictionaryItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Properties.</summary>
	private readonly IReadOnlyList<CatalogProperty> _Properties;

	/// <summary>Function that reads the definition, NULL for none.</summary>
	private readonly Func<CancellationToken, Task<string?>>? _Definition;

	/// <summary>Display name, NULL for the name.</summary>
	private readonly string? _DisplayName;

	/// <summary>Qualified name, NULL for the quoted name.</summary>
	private readonly string? _QualifiedName;

	/// <summary>Actions.</summary>
	private readonly IReadOnlyList<ICatalogAction> _Actions;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="name">Name.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="properties">Properties.</param>
	/// <param name="definition">Function that reads the definition, NULL for none.</param>
	/// <param name="displayName">Display name, NULL for the name.</param>
	/// <param name="qualifiedName">Qualified name, NULL for the quoted name.</param>
	/// <param name="actions">Actions, NULL for none.</param>
	internal OracleDictionaryItem(OracleCatalog catalog, ICatalogItem parent, CatalogKind kind, string name, CatalogItemFlag flags, IReadOnlyList<CatalogProperty> properties,
								  Func<CancellationToken, Task<string?>>? definition = null, string? displayName = null, string? qualifiedName = null,
								  IReadOnlyList<ICatalogAction>? actions = null): base(catalog, parent, name, kind, false, flags)
	{
		_Properties = properties;
		_Definition = definition;
		_DisplayName = displayName;
		_QualifiedName = qualifiedName;
		_Actions = (actions ?? []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the value of a property.</summary>
	/// <param name="key">Key of the property.</param>
	/// <returns>Returns the value, NULL if the item has no such property.</returns>
	internal object? _GetProperty(string key)
	{
		return _Properties.FirstOrDefault(m => (m.Key == key))?.Value;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string DisplayName
	{
		get { return (_DisplayName ?? base.DisplayName); }
	}


	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (_QualifiedName ?? ((OracleCatalog) Catalog)._Quote(Name)); }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _Actions;
	}


	/// <inheritdoc/>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return ((_Definition is null) ? Task.FromResult<string?>(null) : _Definition(cancellationToken));
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Properties);
	}
}
