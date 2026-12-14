namespace Robbiblubber.Data.Databases.MongoDb;

using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class represents a field of the documents of a collection.</summary>
/// <remarks><para>Fields are determined from a sample of documents and the <c>$jsonSchema</c> of the validator, so they are a guess:
///          a field that no document of the sample has and that the schema does not name is missing. Fields of nested documents
///          (also in arrays) are children of their field.</para>
///          <para>The data type lists the types of the values, the most frequent first, for example <c>string | null</c>. A field
///          is marked <see cref="CatalogItemFlag.NOT_NULL"/> if the schema requires it or if every document of the sample has it
///          with a value other than <c>null</c>; <c>_id</c> is marked <see cref="CatalogItemFlag.PRIMARY_KEY"/>.</para></remarks>
public sealed class MongoDbFieldItem: CatalogItemBase, IColumnItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Field.</summary>
	private readonly _MongoDbField _Field;

	/// <summary>Number of documents of the sample.</summary>
	private readonly int _SampleSize;

	/// <summary>Fields of nested documents.</summary>
	private readonly IReadOnlyList<ICatalogItem> _Children;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item: the folder of the fields or the field of the nested document.</param>
	/// <param name="collection">Collection.</param>
	/// <param name="field">Field.</param>
	/// <param name="ordinal">Position of the field in its level, from 1.</param>
	/// <param name="sampleSize">Number of documents of the sample.</param>
	private MongoDbFieldItem(MongoDbCatalog catalog, ICatalogItem parent, MongoDbCollectionItem collection, _MongoDbField field, int ordinal, int sampleSize):
							 base(catalog, parent, field.Name, MongoDbKinds.Field, (field.Children.Count > 0), _GetFlags(field, parent, sampleSize))
	{
		Collection = collection;
		Ordinal = ordinal;
		_Field = field;
		_SampleSize = sampleSize;
		_Children = _Create(catalog, this, collection, field.Children, sampleSize);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the flags of a field.</summary>
	/// <param name="field">Field.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="sampleSize">Number of documents of the sample.</param>
	/// <returns>Returns the flags.</returns>
	private static CatalogItemFlag _GetFlags(_MongoDbField field, ICatalogItem parent, int sampleSize)
	{
		CatalogItemFlag rval = CatalogItemFlag.NONE;
		if((field.Path == "_id") && (parent is not MongoDbFieldItem)) { rval |= (CatalogItemFlag.PRIMARY_KEY | CatalogItemFlag.NOT_NULL); }
		if(field.IsRequired || ((sampleSize > 0) && (field.Count == sampleSize) && (!field.Types.ContainsKey("null")))) { rval |= CatalogItemFlag.NOT_NULL; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the items of the fields of a level.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item: the folder of the fields or the field of the nested document.</param>
	/// <param name="collection">Collection.</param>
	/// <param name="fields">Fields of the level.</param>
	/// <param name="sampleSize">Number of documents of the sample.</param>
	/// <returns>Returns the items.</returns>
	internal static IReadOnlyList<ICatalogItem> _Create(MongoDbCatalog catalog, ICatalogItem parent, MongoDbCollectionItem collection, List<_MongoDbField> fields, int sampleSize)
	{
		List<ICatalogItem> rval = new(fields.Count);
		for(int i = 0; i < fields.Count; i++) { rval.Add(new MongoDbFieldItem(catalog, parent, collection, fields[i], (i + 1), sampleSize)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the collection.</summary>
	public MongoDbCollectionItem Collection
	{
		get;
	}


	/// <summary>Gets the path of the field, for example <c>address.city</c>.</summary>
	public string Path
	{
		get { return _Field.Path; }
	}


	/// <summary>Gets in how many documents of the sample the field occurs.</summary>
	public int Count
	{
		get { return _Field.Count; }
	}


	/// <summary>Gets the number of documents of the sample.</summary>
	public int SampleSize
	{
		get { return _SampleSize; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns the expression of the collection followed by the path, for example <c>db.people.address.city</c>.</remarks>
	public override string QualifiedName
	{
		get { return (Collection.QualifiedName + "." + Path); }
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Children);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval =
		[
			new("name", "mongodb:property.name".LookUp("Name"), Name),
			new("path", "mongodb:property.path".LookUp("Path"), Path),
			new("type", "mongodb:property.types".LookUp("Types"), DataType)
		];
		foreach(KeyValuePair<string, int> i in _Field.Types.OrderByDescending(m => m.Value).ThenBy(m => m.Key, StringComparer.Ordinal))
		{
			rval.Add(new("type." + i.Key, i.Key, i.Value, "mongodb:property.typecounts".LookUp("Values by type")));
		}
		if(_SampleSize > 0)
		{
			rval.Add(new("occurrences", "mongodb:property.occurrences".LookUp("Occurrences"),
						 "mongodb:property.occurrences.value".LookUp("$n of $m documents", ("n", Count.ToString("N0", CultureInfo.CurrentCulture)),
																	 ("m", _SampleSize.ToString("N0", CultureInfo.CurrentCulture)))));
		}
		if(_Field.SchemaTypes is string schema) { rval.Add(new("schematype", "mongodb:property.schematype".LookUp("Schema type"), schema)); }
		if(_Field.IsRequired) { rval.Add(new("required", "mongodb:property.required".LookUp("Required"), true)); }
		if(_Field.Description is string description) { rval.Add(new("description", "mongodb:property.description".LookUp("Description"), description)); }
		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IColumnItem                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public int Ordinal
	{
		get;
	}


	/// <inheritdoc/>
	/// <remarks>Returns the types of the values, the most frequent first, for example <c>string | null</c>.</remarks>
	public string DataType
	{
		get { return _Field.DataType; }
	}


	/// <inheritdoc/>
	/// <remarks>MongoDB has no defaults.</remarks>
	public string? Default
	{
		get { return null; }
	}


	/// <inheritdoc/>
	/// <remarks>MongoDB has no foreign keys.</remarks>
	public string? ReferencedTable
	{
		get { return null; }
	}


	/// <inheritdoc/>
	/// <remarks>MongoDB has no foreign keys.</remarks>
	public string? ReferencedColumn
	{
		get { return null; }
	}
}
