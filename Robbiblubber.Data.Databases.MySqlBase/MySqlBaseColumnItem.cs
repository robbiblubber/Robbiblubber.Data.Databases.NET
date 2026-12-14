namespace Robbiblubber.Data.Databases.MySqlBase;

using Robbiblubber.Localization;



/// <summary>This class represents a column of a table or view of a catalog of the MySQL family.</summary>
/// <remarks>The default is written as in SQL, for example <c>'abc'</c>, <c>5</c> or <c>CURRENT_TIMESTAMP</c>; MySQL and MariaDB
///          report it differently in <c>information_schema</c> (<see cref="MySqlBaseTableItem"/>).</remarks>
public sealed class MySqlBaseColumnItem: CatalogItemBase, IColumnItem, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item (the columns folder).</param>
	/// <param name="table">Table.</param>
	/// <param name="name">Name.</param>
	/// <param name="ordinal">Position, starting with 1.</param>
	/// <param name="dataType">Data type as declared, for example <c>varchar(20)</c> or <c>int unsigned</c>.</param>
	/// <param name="default">Default as written in SQL, the expression of a generated column, NULL for none.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="extra">Column <c>EXTRA</c> of <c>information_schema.COLUMNS</c>, for example <c>auto_increment</c>.</param>
	/// <param name="generated">Generated column: <c>STORED</c>, <c>VIRTUAL</c> or an empty string for none.</param>
	/// <param name="characterSet">Character set, NULL for columns without text.</param>
	/// <param name="collation">Collation, NULL for columns without text.</param>
	/// <param name="comment">Comment, NULL for none.</param>
	/// <param name="referencedTable">Referenced table of a foreign key, NULL for none.</param>
	/// <param name="referencedColumn">Referenced column of a foreign key, NULL for none.</param>
	internal MySqlBaseColumnItem(MySqlBaseCatalog catalog, ICatalogItem parent, MySqlBaseTableItem table, string name, int ordinal, string dataType, string? @default,
								 CatalogItemFlag flags, string extra, string generated, string? characterSet, string? collation, string? comment, string? referencedTable,
								 string? referencedColumn): base(catalog, parent, name, CatalogKind.Column, false, flags)
	{
		Table = table;
		Ordinal = ordinal;
		DataType = dataType;
		Default = @default;
		Extra = extra;
		Generated = generated;
		CharacterSet = characterSet;
		Collation = collation;
		Comment = comment;
		ReferencedTable = referencedTable;
		ReferencedColumn = referencedColumn;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table.</summary>
	public MySqlBaseTableItem Table
	{
		get;
	}


	/// <summary>Gets the column <c>EXTRA</c> of <c>information_schema.COLUMNS</c>, for example <c>auto_increment</c> or
	///          <c>on update CURRENT_TIMESTAMP</c>.</summary>
	public string Extra
	{
		get;
	}


	/// <summary>Gets if the column is generated: <c>STORED</c>, <c>VIRTUAL</c> or an empty string for none.</summary>
	/// <remarks>The expression of a generated column is <see cref="Default"/>.</remarks>
	public string Generated
	{
		get;
	}


	/// <summary>Gets if the column is <c>AUTO_INCREMENT</c>.</summary>
	public bool IsAutoIncrement
	{
		get { return Extra.Contains("auto_increment", StringComparison.OrdinalIgnoreCase); }
	}


	/// <summary>Gets if the column is invisible: <c>SELECT *</c> leaves it out.</summary>
	public bool IsInvisible
	{
		get { return Extra.Contains("INVISIBLE", StringComparison.OrdinalIgnoreCase); }
	}


	/// <summary>Gets the expression of <c>ON UPDATE</c>, NULL for none.</summary>
	public string? OnUpdate
	{
		get
		{
			int n = Extra.IndexOf("on update ", StringComparison.OrdinalIgnoreCase);
			return ((n < 0) ? null : Extra[(n + 10)..].Trim());
		}
	}


	/// <summary>Gets the character set, NULL for columns without text.</summary>
	public string? CharacterSet
	{
		get;
	}


	/// <summary>Gets the collation, NULL for columns without text.</summary>
	public string? Collation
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
		get { return (Table.QualifiedName + "." + ((MySqlBaseCatalog) Catalog)._Quote(Name)); }
	}


	/// <inheritdoc/>
	/// <remarks>Columns of user tables are dropped ("Drop"); columns of views have no actions.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _MySqlBaseActions._ForColumn(this);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>ALTER TABLE … ADD COLUMN</c> with the column as in <c>SHOW CREATE TABLE</c>; columns of views have no
	///          definition.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		if(Table.Kind != CatalogKind.Table) { return null; }

		string line = (MySqlBaseCatalog._GetCreateLine(await Table._GetCreateTableAsync(cancellationToken).ConfigureAwait(false), MySqlBaseCatalog._Backtick(Name) + " ") ??
					   (MySqlBaseCatalog._Backtick(Name) + " " + DataType));
		return ("ALTER TABLE " + Table.QualifiedName + "\n    ADD COLUMN " + line + ";\n");
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		bool generated = (Generated.Length > 0);
		List<CatalogProperty> rval = [new CatalogProperty("datatype", "databases:property.datatype".LookUp("Data type"), DataType),
									  new CatalogProperty("notnull", "databases:property.notnull".LookUp("Not null"), Flags.HasFlag(CatalogItemFlag.NOT_NULL)),
									  new CatalogProperty("default", "databases:property.default".LookUp("Default"), (generated ? null : Default)),
									  new CatalogProperty("primarykey", "databases:property.primarykey".LookUp("Primary key"), Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY)),
									  new CatalogProperty("unique", "databases:property.unique".LookUp("Unique"), Flags.HasFlag(CatalogItemFlag.UNIQUE)),
									  new CatalogProperty("autoincrement", "mysqlbase:property.autoincrement".LookUp("Auto increment"), IsAutoIncrement),
									  new CatalogProperty("generated", "databases:property.generated".LookUp("Generated"), (generated ? (Default + " (" + Generated + ")") : null))];
		if(OnUpdate is string update) { rval.Add(new CatalogProperty("onupdate", "mysqlbase:property.onupdate".LookUp("On update"), update)); }
		if(IsInvisible) { rval.Add(new CatalogProperty("invisible", "mysqlbase:property.invisible".LookUp("Invisible"), true)); }
		if(CharacterSet is not null) { rval.Add(new CatalogProperty("characterset", "mysqlbase:property.characterset".LookUp("Character set"), CharacterSet)); }
		if(Collation is not null) { rval.Add(new CatalogProperty("collation", "mysqlbase:property.collation".LookUp("Collation"), Collation)); }
		if(ReferencedTable is not null)
		{
			rval.Add(new CatalogProperty("references", "databases:property.references".LookUp("References"),
										 ReferencedTable + "." + ((MySqlBaseCatalog) Catalog)._Quote(ReferencedColumn ?? string.Empty)));
		}
		rval.Add(new CatalogProperty("comment", "mysqlbase:property.comment".LookUp("Comment"), Comment));
		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Columns of user tables are renamed with <c>RENAME COLUMN</c>; columns of views cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return ((Table.Kind == CatalogKind.Table) && !Table.Flags.HasFlag(CatalogItemFlag.SYSTEM)); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_MySqlBaseActions._GetRenameStatements(this, name, m => "ALTER TABLE " + Table.QualifiedName + " RENAME COLUMN " + MySqlBaseCatalog._Backtick(Name) + " TO " + m));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _MySqlBaseActions._RenameAsync(this, name, cancellationToken);
	}
}
