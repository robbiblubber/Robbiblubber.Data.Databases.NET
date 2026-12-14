namespace Robbiblubber.Data.Databases.SharepointTables;

using Robbiblubber.Data.SharepointTables;
using Robbiblubber.Localization;



/// <summary>This class represents a column of a SharePoint list in the catalog.</summary>
/// <remarks><para>The name is the internal name of the column, which SQL uses; the display name is shown in brackets when it is
///          different, for example <c>Due (Due date)</c>. Statements accept both names.</para>
///          <para>Lookup columns are not foreign keys for rqoon, because lists cannot be joined; the list they refer to is a
///          property.</para>
///          <para>The definition is the <c>ALTER TABLE … ADD COLUMN</c> statement of the column. Columns can be dropped, except
///          <c>ID</c>, <c>Title</c> and system columns.</para></remarks>
public sealed class SharepointColumnItem: CatalogItemBase, IColumnItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent folder.</param>
	/// <param name="list">List the column belongs to.</param>
	/// <param name="column">Column.</param>
	internal SharepointColumnItem(SharepointCatalog catalog, ICatalogItem parent, SharepointListItem list, SharepointColumn column):
								  base(catalog, parent, column.Name, CatalogKind.Column, false, _GetFlags(column))
	{
		ListItem = list;
		Column = column;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the flags of a column.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns the flags.</returns>
	private static CatalogItemFlag _GetFlags(SharepointColumn column)
	{
		CatalogItemFlag rval = CatalogItemFlag.NONE;

		if(column.IsKey) { rval |= CatalogItemFlag.PRIMARY_KEY; }
		if(column.IsRequired) { rval |= CatalogItemFlag.NOT_NULL; }
		if(column.IsUnique) { rval |= CatalogItemFlag.UNIQUE; }
		if(column.IsReadOnly) { rval |= CatalogItemFlag.GENERATED; }
		if(SharepointListItem._IsSystem(column)) { rval |= CatalogItemFlag.SYSTEM; }

		return rval;
	}


	/// <summary>Gets if values of a column can be written through Microsoft Graph.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns TRUE if the column can be written, otherwise returns FALSE.</returns>
	private static bool _IsWritable(SharepointColumn column)
	{
		return ((!column.IsReadOnly) && (column.Type is not (SharepointColumnType.HYPERLINK or SharepointColumnType.PICTURE or SharepointColumnType.UNKNOWN)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the list the column belongs to.</summary>
	public SharepointListItem ListItem
	{
		get;
	}


	/// <summary>Gets the column.</summary>
	public SharepointColumn Column
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Shows the display name in brackets when it is different from the internal name.</remarks>
	public override string DisplayName
	{
		get { return (string.Equals(Column.DisplayName, Name, StringComparison.Ordinal) ? Name : (Name + " (" + Column.DisplayName + ")")); }
	}


	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (ListItem.QualifiedName + "." + SharepointLanguage.Instance.QuoteIdentifier(Name)); }
	}


	/// <inheritdoc/>
	/// <remarks>The <c>ALTER TABLE … ADD COLUMN</c> statement; if the column or its default value cannot be created with SQL, a
	///          comment at the end says so. NULL for <c>ID</c>.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		if(Column.IsKey) { return null; }

		SharepointColumnDefinition d = await SharepointListDefinition._ColumnAsync((SharepointCatalog) Catalog, Column, cancellationToken).ConfigureAwait(false);
		(string sql, string? note) = d._ToDefinition();

		return ("ALTER TABLE " + ListItem.QualifiedName + " ADD COLUMN " + sql + ((note is null) ? string.Empty : (" -- " + note)));
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		SharepointColumn c = Column;
		string? lookup = null;
		if(!string.IsNullOrEmpty(c.LookupListId))
		{
			lookup = (await ((SharepointCatalog) Catalog)._GetListNameAsync(c.LookupListId, cancellationToken).ConfigureAwait(false) ?? c.LookupListId);
			if(!string.IsNullOrEmpty(c.LookupColumnName)) { lookup += "." + c.LookupColumnName; }
		}

		return [new CatalogProperty("datatype", "databases:property.datatype".LookUp("Data type"), DataType),
				new CatalogProperty("displayname", "sharepoint:property.displayname".LookUp("Display name"), c.DisplayName),
				new CatalogProperty("notnull", "sharepoint:property.required".LookUp("Required"), c.IsRequired),
				new CatalogProperty("default", "databases:property.default".LookUp("Default"), Default),
				new CatalogProperty("primarykey", "databases:property.primarykey".LookUp("Primary key"), c.IsKey),
				new CatalogProperty("unique", "databases:property.unique".LookUp("Unique"), c.IsUnique),
				new CatalogProperty("indexed", "sharepoint:property.indexed".LookUp("Indexed"), c.IsIndexed),
				new CatalogProperty("readonly", "sharepoint:property.readonly".LookUp("Read-only"), c.IsReadOnly),
				new CatalogProperty("writable", "sharepoint:property.writable".LookUp("Writable with SQL"), _IsWritable(c)),
				new CatalogProperty("hidden", "sharepoint:property.hidden".LookUp("Hidden"), c.IsHidden),
				new CatalogProperty("multiple", "sharepoint:property.multiple".LookUp("Multiple values"), c.AllowsMultipleValues),
				new CatalogProperty("maxlength", "sharepoint:property.maxlength".LookUp("Maximum length"), c.MaxLength),
				new CatalogProperty("choices", "sharepoint:property.choices".LookUp("Choices"), ((c.Choices.Count == 0) ? null : string.Join("; ", c.Choices))),
				new CatalogProperty("lookup", "sharepoint:property.lookup".LookUp("Lookup"), lookup),
				new CatalogProperty("formula", "sharepoint:property.formula".LookUp("Formula"), c.Formula),
				new CatalogProperty("group", "sharepoint:property.group".LookUp("Group"), c.Group),
				new CatalogProperty("description", "sharepoint:property.description".LookUp("Description"), c.Description),
				new CatalogProperty("id", "sharepoint:property.id".LookUp("ID"), c.Id)];
	}


	/// <inheritdoc/>
	/// <remarks>Columns can be dropped, except <c>ID</c>, <c>Title</c> and system columns.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Column.IsKey || Column.IsSystem || Column.Name.Equals("Title", StringComparison.OrdinalIgnoreCase)) { return []; }

		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_OWNER),
									 m => "ALTER TABLE " + ListItem.QualifiedName + " DROP COLUMN " + SharepointLanguage.Instance.QuoteIdentifier(Name))];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IColumnItem                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public int Ordinal
	{
		get { return (Column.Ordinal + 1); }
	}


	/// <inheritdoc/>
	/// <remarks>The type of the driver, for example <c>text</c>, <c>choice</c> or <c>multi_lookup</c>.</remarks>
	public string DataType
	{
		get { return Column.DataTypeName; }
	}


	/// <inheritdoc/>
	/// <remarks>The default value as SharePoint stores it, as a literal.</remarks>
	public string? Default
	{
		get { return (string.IsNullOrEmpty(Column.DefaultValue) ? null : SharepointLanguage.Instance.FormatLiteral(Column.DefaultValue)); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns NULL; lookup columns are no foreign keys for rqoon.</remarks>
	public string? ReferencedTable
	{
		get { return null; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns NULL; lookup columns are no foreign keys for rqoon.</remarks>
	public string? ReferencedColumn
	{
		get { return null; }
	}
}
