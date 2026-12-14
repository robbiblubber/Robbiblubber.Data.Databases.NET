namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class represents a column of a table or view of a SQL Server catalog.</summary>
/// <remarks>Identity columns, computed columns, <c>rowversion</c> columns, the period columns of system-versioned tables and the
///          internal columns of graph tables have the flag <see cref="CatalogItemFlag.GENERATED"/>.</remarks>
public sealed class SqlServerColumnItem: CatalogItemBase, IColumnItem, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Folder of the columns.</param>
	/// <param name="table">Table or view.</param>
	/// <param name="info">Column information.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="referencedTable">Table a foreign key of the column refers to, NULL for none.</param>
	/// <param name="referencedColumn">Column a foreign key of the column refers to, NULL for none.</param>
	internal SqlServerColumnItem(SqlServerCatalog catalog, ICatalogItem parent, SqlServerTableItem table, _SqlServerColumn info, CatalogItemFlag flags, string? referencedTable,
								 string? referencedColumn): base(catalog, parent, info.Name, CatalogKind.Column, false, flags)
	{
		Table = table;
		_Info = info;
		ReferencedTable = referencedTable;
		ReferencedColumn = referencedColumn;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of a data type.</summary>
	/// <param name="type">Name of the type.</param>
	/// <param name="typeSchema">Schema of the type, NULL if unknown.</param>
	/// <param name="userDefined">Determines if the type is a user-defined type.</param>
	/// <param name="maxLength">Maximum length in bytes; -1 for <c>max</c>.</param>
	/// <param name="precision">Precision.</param>
	/// <param name="scale">Scale.</param>
	/// <returns>Returns the type with length, precision or scale, for example <c>nvarchar(50)</c> or <c>decimal(10, 2)</c>;
	///          user-defined types qualified with their schema. <c>timestamp</c> is returned as <c>rowversion</c>.</returns>
	internal static string _FormatType(string type, string? typeSchema, bool userDefined, long maxLength, long precision, long scale)
	{
		if(userDefined) { return ((typeSchema is null) ? SqlServerCatalog._Quote(type) : SqlServerCatalog._Qualify(typeSchema, type)); }

		string length(long n) => ((maxLength < 0) ? "max" : n.ToString(CultureInfo.InvariantCulture));
		return type.ToLowerInvariant() switch
		{
			"varchar" or "char" or "varbinary" or "binary" => (type + "(" + length(maxLength) + ")"),
			"nvarchar" or "nchar" => (type + "(" + length(maxLength / 2) + ")"),
			"decimal" or "numeric" => (type + "(" + precision.ToString(CultureInfo.InvariantCulture) + ", " + scale.ToString(CultureInfo.InvariantCulture) + ")"),
			"datetime2" or "time" or "datetimeoffset" => ((scale == 7) ? type : (type + "(" + scale.ToString(CultureInfo.InvariantCulture) + ")")),
			"float" => (((precision == 53) || (precision == 0)) ? type : (type + "(" + precision.ToString(CultureInfo.InvariantCulture) + ")")),
			"vector" => (type + "(" + ((maxLength - 8) / 4).ToString(CultureInfo.InvariantCulture) + ")"),
			"timestamp" => "rowversion",
			_ => type
		};
	}


	/// <summary>Reads the columns of a table, view or table type.</summary>
	/// <param name="database">Database.</param>
	/// <param name="objectId">Object ID.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns in their order.</returns>
	internal static async Task<List<_SqlServerColumn>> _ReadAsync(SqlServerDatabaseItem database, long objectId, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await database._QueryAsync("SELECT c.name, c.column_id, t.name, SCHEMA_NAME(t.schema_id), t.is_user_defined, c.max_length, c.precision, c.scale, c.is_nullable, " +
														  "c.is_identity, c.is_computed, cc.definition, cc.is_persisted, d.name, d.definition, d.is_system_named, " +
														  "CONVERT(nvarchar(40), i.seed_value), CONVERT(nvarchar(40), i.increment_value), c.collation_name, c.is_sparse, c.generated_always_type, " +
														  "c.is_hidden, c.is_rowguidcol, c.graph_type, CAST(p.value AS nvarchar(4000)) FROM sys.all_columns c " +
														  "JOIN sys.types t ON t.user_type_id = c.user_type_id LEFT JOIN sys.computed_columns cc ON cc.object_id = c.object_id AND cc.column_id = c.column_id " +
														  "LEFT JOIN sys.default_constraints d ON d.object_id = c.default_object_id LEFT JOIN sys.identity_columns i ON i.object_id = c.object_id " +
														  "AND i.column_id = c.column_id LEFT JOIN sys.extended_properties p ON p.class = 1 AND p.major_id = c.object_id AND p.minor_id = c.column_id " +
														  "AND p.name = 'MS_Description' WHERE c.object_id = " + objectId.ToString(CultureInfo.InvariantCulture) + " ORDER BY c.column_id",
														  cancellationToken).ConfigureAwait(false);
		return rows.Select(m =>
		{
			string type = (SqlServerCatalog._String(m[2]) ?? string.Empty);
			bool user = SqlServerCatalog._Bool(m[4]);
			return new _SqlServerColumn(SqlServerCatalog._String(m[0])!, (int) (SqlServerCatalog._Long(m[1]) ?? 0),
										_FormatType(type, SqlServerCatalog._String(m[3]), user, (SqlServerCatalog._Long(m[5]) ?? 0), (SqlServerCatalog._Long(m[6]) ?? 0), (SqlServerCatalog._Long(m[7]) ?? 0)),
										SqlServerCatalog._Bool(m[8]), SqlServerCatalog._Bool(m[9]), SqlServerCatalog._String(m[16]), SqlServerCatalog._String(m[17]), SqlServerCatalog._Bool(m[10]),
										SqlServerCatalog._String(m[11]), SqlServerCatalog._Bool(m[12]), SqlServerCatalog._String(m[13]), SqlServerCatalog._String(m[14]),
										(!SqlServerCatalog._Bool(m[15])), SqlServerCatalog._String(m[18]), SqlServerCatalog._Bool(m[19]), (int) (SqlServerCatalog._Long(m[20]) ?? 0),
										SqlServerCatalog._Bool(m[21]), SqlServerCatalog._Bool(m[22]), ((!user) && type.Equals("timestamp", StringComparison.OrdinalIgnoreCase)),
										(int?) SqlServerCatalog._Long(m[23]), SqlServerCatalog._NullIfEmpty(SqlServerCatalog._String(m[24])));
		}).ToList();
	}


	/// <summary>Gets the line of a column in <c>CREATE TABLE</c>.</summary>
	/// <param name="column">Column.</param>
	/// <param name="collation">Collation of the database; the collation of a column is only written if it differs.</param>
	/// <returns>Returns the line.</returns>
	internal static string _GetDefinitionLine(_SqlServerColumn column, string? collation)
	{
		StringBuilder rval = new(SqlServerCatalog._Quote(column.Name));
		if(column.IsComputed)
		{
			rval.Append(" AS ").Append(column.Expression);
			if(column.IsPersisted) { rval.Append(" PERSISTED").Append(column.IsNullable ? string.Empty : " NOT NULL"); }
			return rval.ToString();
		}

		rval.Append(' ').Append(column.DataType);
		if((column.Collation is not null) && (!string.Equals(column.Collation, collation, StringComparison.OrdinalIgnoreCase))) { rval.Append(" COLLATE ").Append(column.Collation); }
		if(column.IsSparse) { rval.Append(" SPARSE"); }
		if(column.Default is not null)
		{
			if(column.IsDefaultNamed && (column.DefaultName is not null)) { rval.Append(" CONSTRAINT ").Append(SqlServerCatalog._Quote(column.DefaultName)); }
			rval.Append(" DEFAULT ").Append(column.Default);
		}
		if(column.IsIdentity) { rval.Append(" IDENTITY(").Append(column.Seed ?? "1").Append(", ").Append(column.Increment ?? "1").Append(')'); }
		string? generated = column.GeneratedAlways switch
		{
			1 => "ROW START", 2 => "ROW END", 7 => "TRANSACTION_ID START", 8 => "TRANSACTION_ID END", 9 => "SEQUENCE_NUMBER START", 10 => "SEQUENCE_NUMBER END", _ => null
		};
		if(generated is not null) { rval.Append(" GENERATED ALWAYS AS ").Append(generated).Append(column.IsHidden ? " HIDDEN" : string.Empty); }
		rval.Append(column.IsNullable ? " NULL" : " NOT NULL");
		if(column.IsRowGuid) { rval.Append(" ROWGUIDCOL"); }
		return rval.ToString();
	}


	/// <summary>Gets the flags of a column.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns <see cref="CatalogItemFlag.NOT_NULL"/> and <see cref="CatalogItemFlag.GENERATED"/>.</returns>
	internal static CatalogItemFlag _GetFlags(_SqlServerColumn column)
	{
		return ((column.IsNullable ? CatalogItemFlag.NONE : CatalogItemFlag.NOT_NULL) | (column.IsGenerated ? CatalogItemFlag.GENERATED : CatalogItemFlag.NONE));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the column information.</summary>
	internal _SqlServerColumn _Info
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table or view.</summary>
	public SqlServerTableItem Table
	{
		get;
	}


	/// <summary>Gets if the column is an identity column.</summary>
	public bool IsIdentity
	{
		get { return _Info.IsIdentity; }
	}


	/// <summary>Gets if the column is a computed column.</summary>
	public bool IsComputed
	{
		get { return _Info.IsComputed; }
	}


	/// <summary>Gets if the column is a <c>rowversion</c> column.</summary>
	public bool IsRowVersion
	{
		get { return _Info.IsRowVersion; }
	}


	/// <summary>Gets if the database generates the value of the column: identities, computed columns, <c>rowversion</c>,
	///          period columns (<c>GENERATED ALWAYS</c>) and the internal columns of graph tables.</summary>
	public bool IsGenerated
	{
		get { return _Info.IsGenerated; }
	}


	/// <summary>Gets the description (<c>MS_Description</c>), NULL if there is none.</summary>
	public string? Comment
	{
		get { return _Info.Comment; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (Table.QualifiedName + "." + SqlServerCatalog._Quote(Name)); }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _SqlServerActions._ForColumn(this);
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		if(Table.Kind != CatalogKind.Table) { return null; }
		return ("ALTER TABLE " + Table.LocalName + "\n    ADD " + _GetDefinitionLine(_Info, await Table.Database._GetCollationAsync(cancellationToken).ConfigureAwait(false)) + ";\n");
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		List<CatalogProperty> rval = [new CatalogProperty("datatype", "databases:property.datatype".LookUp("Data type"), DataType),
									  new CatalogProperty("notnull", "databases:property.notnull".LookUp("Not null"), Flags.HasFlag(CatalogItemFlag.NOT_NULL)),
									  new CatalogProperty("default", "databases:property.default".LookUp("Default"), Default),
									  new CatalogProperty("primarykey", "databases:property.primarykey".LookUp("Primary key"), Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY)),
									  new CatalogProperty("unique", "databases:property.unique".LookUp("Unique"), Flags.HasFlag(CatalogItemFlag.UNIQUE)),
									  new CatalogProperty("identity", "sqlserver:property.identitycolumn".LookUp("Identity"),
														  (IsIdentity ? ("(" + (_Info.Seed ?? "1") + ", " + (_Info.Increment ?? "1") + ")") : null)),
									  new CatalogProperty("generated", "databases:property.generated".LookUp("Generated"),
														  (IsComputed ? (_Info.Expression + (_Info.IsPersisted ? " PERSISTED" : string.Empty)) : null)),
									  new CatalogProperty("collation", "sqlserver:property.collation".LookUp("Collation"), _Info.Collation)];
		if(IsRowVersion) { rval.Add(new CatalogProperty("rowversion", "sqlserver:property.rowversion".LookUp("Row version"), true)); }
		if(_Info.IsSparse) { rval.Add(new CatalogProperty("sparse", "sqlserver:property.sparse".LookUp("Sparse"), true)); }
		if(_Info.IsHidden) { rval.Add(new CatalogProperty("hidden", "sqlserver:property.hidden".LookUp("Hidden"), true)); }
		if(ReferencedTable is not null)
		{
			rval.Add(new CatalogProperty("references", "databases:property.references".LookUp("References"), ReferencedTable + "." + SqlServerCatalog._Quote(ReferencedColumn ?? string.Empty)));
		}
		rval.Add(new CatalogProperty("comment", "sqlserver:property.comment".LookUp("Description"), Comment));
		return Task.FromResult<IReadOnlyList<CatalogProperty>>(rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IColumnItem                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public int Ordinal
	{
		get { return _Info.Ordinal; }
	}


	/// <inheritdoc/>
	public string DataType
	{
		get { return _Info.DataType; }
	}


	/// <inheritdoc/>
	public string? Default
	{
		get { return _Info.Default; }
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
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool CanRename
	{
		get { return ((Table.Kind == CatalogKind.Table) && (!Table.Flags.HasFlag(CatalogItemFlag.SYSTEM))); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		if(!CanRename) { throw new InvalidOperationException("The item cannot be renamed."); }
		if(name == Name) { return ValueTask.FromResult<IReadOnlyList<string>>([]); }

		return ValueTask.FromResult<IReadOnlyList<string>>([_SqlServerActions._SpRename(Table.Database, Table.LocalName + "." + SqlServerCatalog._Quote(Name), name, "COLUMN")]);
	}


	/// <inheritdoc/>
	public async ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		await Table.Catalog._ExecuteInAsync(null, await GetRenameStatementsAsync(name, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
	}
}



/// <summary>This class holds the information about a column.</summary>
/// <param name="Name">Name.</param>
/// <param name="Ordinal">Column ID.</param>
/// <param name="DataType">Data type.</param>
/// <param name="IsNullable">Determines if the column accepts NULL.</param>
/// <param name="IsIdentity">Determines if the column is an identity column.</param>
/// <param name="Seed">Seed of the identity column.</param>
/// <param name="Increment">Increment of the identity column.</param>
/// <param name="IsComputed">Determines if the column is computed.</param>
/// <param name="Expression">Expression of a computed column.</param>
/// <param name="IsPersisted">Determines if a computed column is persisted.</param>
/// <param name="DefaultName">Name of the default constraint.</param>
/// <param name="Default">Default.</param>
/// <param name="IsDefaultNamed">Determines if the default constraint has been named by the user.</param>
/// <param name="Collation">Collation.</param>
/// <param name="IsSparse">Determines if the column is sparse.</param>
/// <param name="GeneratedAlways">Type of <c>GENERATED ALWAYS</c> (<c>generated_always_type</c>), 0 for none.</param>
/// <param name="IsHidden">Determines if the column is hidden.</param>
/// <param name="IsRowGuid">Determines if the column is the <c>ROWGUIDCOL</c>.</param>
/// <param name="IsRowVersion">Determines if the column is a <c>rowversion</c> column.</param>
/// <param name="GraphType">Graph type of an internal column of a graph table, NULL for other columns.</param>
/// <param name="Comment">Description, NULL for none.</param>
internal sealed record class _SqlServerColumn(string Name, int Ordinal, string DataType, bool IsNullable, bool IsIdentity, string? Seed, string? Increment, bool IsComputed,
											  string? Expression, bool IsPersisted, string? DefaultName, string? Default, bool IsDefaultNamed, string? Collation, bool IsSparse,
											  int GeneratedAlways, bool IsHidden, bool IsRowGuid, bool IsRowVersion, int? GraphType, string? Comment)
{
	/// <summary>Gets if the database generates the value of the column.</summary>
	public bool IsGenerated
	{
		get { return (IsIdentity || IsComputed || IsRowVersion || (GeneratedAlways != 0) || (GraphType is not null)); }
	}
}
