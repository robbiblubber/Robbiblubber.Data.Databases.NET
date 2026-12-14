namespace Robbiblubber.Data.Databases.Oracle;

using Robbiblubber.Localization;



/// <summary>This class represents a column of a table, view or materialized view of an Oracle catalog.</summary>
/// <remarks><para><see cref="IColumnItem.Default"/> is the default as it is written in SQL; for virtual columns it is the
///          expression. Identity columns have no default.</para>
///          <para>Virtual and identity columns have the flag <see cref="CatalogItemFlag.GENERATED"/>.</para></remarks>
public sealed class OracleColumnItem: CatalogItemBase, IColumnItem, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	/// <param name="ordinal">Position, starting at 1.</param>
	/// <param name="dataType">Data type as it is written in SQL.</param>
	/// <param name="default">Default or expression of a virtual column, NULL for none.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="isVirtual">Determines if the column is virtual.</param>
	/// <param name="identity">Generation of an identity column (<c>ALWAYS</c>, <c>BY DEFAULT</c> or <c>BY DEFAULT ON NULL</c>),
	///                        NULL for other columns.</param>
	/// <param name="comment">Comment, NULL for none.</param>
	/// <param name="referencedTable">Table of the first foreign key on the column, NULL for none.</param>
	/// <param name="referencedColumn">Column of the first foreign key on the column, NULL for none.</param>
	internal OracleColumnItem(OracleCatalog catalog, ICatalogItem parent, OracleTableItem table, string name, int ordinal, string dataType, string? @default, CatalogItemFlag flags,
							  bool isVirtual, string? identity, string? comment, string? referencedTable, string? referencedColumn):
							  base(catalog, parent, name, CatalogKind.Column, false, flags)
	{
		Table = table;
		Ordinal = ordinal;
		DataType = dataType;
		Default = @default;
		IsVirtual = isVirtual;
		Identity = identity;
		Comment = comment;
		ReferencedTable = referencedTable;
		ReferencedColumn = referencedColumn;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the line of the column in <c>CREATE TABLE</c>.</summary>
	/// <returns>Returns the name, the data type and the default, identity, expression or <c>NOT NULL</c>.</returns>
	internal string _GetDefinitionLine()
	{
		string rval = (((OracleCatalog) Catalog)._Quote(Name) + " " + DataType);
		if(IsVirtual) { return (rval + " GENERATED ALWAYS AS (" + Default + ") VIRTUAL"); }
		if(Identity is not null) { rval += " GENERATED " + Identity + " AS IDENTITY"; }
		else if(Default is not null) { rval += " DEFAULT " + Default; }
		if(Flags.HasFlag(CatalogItemFlag.NOT_NULL) && (Identity is null)) { rval += " NOT NULL"; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public OracleTableItem Table
	{
		get;
	}


	/// <summary>Gets if the column is virtual (<c>GENERATED ALWAYS AS (…) VIRTUAL</c>).</summary>
	public bool IsVirtual
	{
		get;
	}


	/// <summary>Gets the generation of an identity column: <c>ALWAYS</c>, <c>BY DEFAULT</c> or <c>BY DEFAULT ON NULL</c>; NULL for
	///          other columns.</summary>
	public string? Identity
	{
		get;
	}


	/// <summary>Gets the comment, NULL for none.</summary>
	public string? Comment
	{
		get;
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
	public string DataType
	{
		get;
	}


	/// <inheritdoc/>
	public string? Default
	{
		get;
	}


	/// <inheritdoc/>
	public string? ReferencedTable
	{
		get;
	}


	/// <inheritdoc/>
	public string? ReferencedColumn
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (Table.QualifiedName + "." + ((OracleCatalog) Catalog)._Quote(Name)); }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _OracleActions._ForColumn(this);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>ALTER TABLE … ADD</c> for columns of tables, NULL for columns of views.</remarks>
	protected override Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		if(Table.Kind != CatalogKind.Table) { return Task.FromResult<string?>(null); }

		string rval = ("ALTER TABLE " + Table.QualifiedName + "\n    ADD " + _GetDefinitionLine() + ";\n");
		if(Comment is not null) { rval += "\nCOMMENT ON COLUMN " + QualifiedName + " IS " + OracleCatalog._Literal(Comment) + ";\n"; }
		return Task.FromResult<string?>(rval);
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [new CatalogProperty("datatype", "databases:property.datatype".LookUp("Data type"), DataType),
									  new CatalogProperty("notnull", "databases:property.notnull".LookUp("Not null"), Flags.HasFlag(CatalogItemFlag.NOT_NULL)),
									  new CatalogProperty("default", "databases:property.default".LookUp("Default"), (IsVirtual ? null : Default)),
									  new CatalogProperty("primarykey", "databases:property.primarykey".LookUp("Primary key"), Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY)),
									  new CatalogProperty("unique", "databases:property.unique".LookUp("Unique"), Flags.HasFlag(CatalogItemFlag.UNIQUE)),
									  new CatalogProperty("identity", "oracle:property.identity".LookUp("Identity"), Identity),
									  new CatalogProperty("generated", "databases:property.generated".LookUp("Generated"), (IsVirtual ? (Default + " (VIRTUAL)") : null))];
		if(ReferencedTable is not null)
		{
			rval.Add(new CatalogProperty("references", "databases:property.references".LookUp("References"), ReferencedTable + "." + ((OracleCatalog) Catalog)._Quote(ReferencedColumn ?? string.Empty)));
		}
		rval.Add(new CatalogProperty("comment", "oracle:property.comment".LookUp("Comment"), Comment));
		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Columns of tables are renamed with <c>ALTER TABLE … RENAME COLUMN</c>; columns of views and of tables of schemas
	///          that Oracle maintains cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return ((Table.Kind == CatalogKind.Table) && (!Table.Flags.HasFlag(CatalogItemFlag.SYSTEM))); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_OracleActions._GetRenameStatements(this, name));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _OracleActions._RenameAsync(this, name, cancellationToken);
	}
}
