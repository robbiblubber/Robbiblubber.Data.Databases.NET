namespace Robbiblubber.Data.Databases.Sqlite;

using Robbiblubber.Localization;



/// <summary>This class represents a column of an SQLite table or view.</summary>
public sealed class SqliteColumnItem: CatalogItemBase, IColumnItem, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent folder.</param>
	/// <param name="table">Table or view.</param>
	/// <param name="name">Name.</param>
	/// <param name="ordinal">Position, starting with 1.</param>
	/// <param name="dataType">Declared data type.</param>
	/// <param name="defaultValue">Default expression, NULL if the column has none.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="primaryKeyPosition">Position in the primary key, starting with 1, 0 if the column is not part of it.</param>
	/// <param name="referencedTable">Qualified name of the referenced table, NULL if the column is not a foreign key.</param>
	/// <param name="referencedColumn">Referenced column, NULL if it is not a foreign key or references the primary key.</param>
	internal SqliteColumnItem(SqliteCatalog catalog, ICatalogItem parent, SqliteTableItem table, string name, int ordinal, string dataType, string? defaultValue,
							  CatalogItemFlag flags, int primaryKeyPosition, string? referencedTable, string? referencedColumn): base(catalog, parent, name, CatalogKind.Column, false, flags)
	{
		Table = table;
		Ordinal = ordinal;
		DataType = dataType;
		Default = defaultValue;
		PrimaryKeyPosition = primaryKeyPosition;
		ReferencedTable = referencedTable;
		ReferencedColumn = referencedColumn;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords that start a table constraint instead of a column definition.</summary>
	private static readonly HashSet<string> _Constraints = new(["CONSTRAINT", "PRIMARY", "UNIQUE", "CHECK", "FOREIGN"], StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of a column definition from its first token.</summary>
	/// <param name="token">Token text.</param>
	/// <returns>Returns the name without quotes.</returns>
	private static string _Unquote(string token)
	{
		if(token.Length >= 2)
		{
			char first = token[0], last = token[^1];
			if(((first == '"') && (last == '"')) || ((first == '`') && (last == '`'))) { return token[1..^1].Replace(new string(first, 2), first.ToString()); }
			if((first == '[') && (last == ']')) { return token[1..^1]; }
		}
		return token;
	}


	/// <summary>Finds the definition of a column in a CREATE TABLE statement.</summary>
	/// <param name="sql">CREATE TABLE statement.</param>
	/// <param name="name">Column name.</param>
	/// <returns>Returns the column definition as written in the statement, NULL if the statement is not a CREATE TABLE statement
	///          with a column list or does not contain the column.</returns>
	internal static string? _FindDefinition(string sql, string name)
	{
		SqlToken[] tokens = SqliteLanguage.Instance.Tokenize(sql).Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).ToArray();

		int open = Array.FindIndex(tokens, m => m.GetText(sql) == "(");
		if((open < 0) || (!tokens.Take(open).Any(m => m.GetText(sql).Equals("TABLE", StringComparison.OrdinalIgnoreCase)))) { return null; }

		int depth = 0, start = -1;
		for(int i = open; i < tokens.Length; i++)
		{
			string text = tokens[i].GetText(sql);

			if(text == "(")
			{
				depth++;
				if(depth == 1) { start = (i + 1); }
				continue;
			}
			if((text == ")") && (depth > 1)) { depth--; continue; }
			if(!((depth == 1) && ((text == ",") || (text == ")")))) { continue; }

			if((start < i) && (!_Constraints.Contains(tokens[start].GetText(sql))) && _Unquote(tokens[start].GetText(sql)).Equals(name, StringComparison.OrdinalIgnoreCase))
			{
				return sql[tokens[start].Start..tokens[i - 1].End].Trim();
			}
			if(text == ")") { break; }
			start = (i + 1);
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Builds a column definition from the properties of the column.</summary>
	/// <returns>Returns the definition.</returns>
	private string _BuildDefinition()
	{
		string rval = SqliteLanguage.Instance.QuoteIdentifier(Name);

		if(!string.IsNullOrWhiteSpace(DataType)) { rval += " " + DataType; }
		if(Flags.HasFlag(CatalogItemFlag.NOT_NULL)) { rval += " NOT NULL"; }
		if(Default is not null) { rval += " DEFAULT " + Default; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table or view.</summary>
	public SqliteTableItem Table
	{
		get;
	}


	/// <summary>Gets the position in the primary key, starting with 1, 0 if the column is not part of it.</summary>
	public int PrimaryKeyPosition
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return (Table.QualifiedName + "." + SqliteLanguage.Instance.QuoteIdentifier(Name)); }
	}


	/// <inheritdoc/>
	/// <remarks>The definition is the column definition as written in the CREATE TABLE statement of the table. Columns of views
	///          and tables whose statement cannot be read get a definition built from their properties.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		string? table = await Table.GetDefinitionAsync(cancellationToken).ConfigureAwait(false);

		return (((table is null) ? null : _FindDefinition(table, Name)) ?? _BuildDefinition());
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult<IReadOnlyList<CatalogProperty>>([new CatalogProperty("datatype", "databases:property.datatype".LookUp("Data type"), DataType),
																new CatalogProperty("notnull", "databases:property.notnull".LookUp("Not null"), Flags.HasFlag(CatalogItemFlag.NOT_NULL)),
																new CatalogProperty("default", "databases:property.default".LookUp("Default"), Default),
																new CatalogProperty("primarykey", "databases:property.primarykey".LookUp("Primary key"), PrimaryKeyPosition),
																new CatalogProperty("unique", "databases:property.unique".LookUp("Unique"), Flags.HasFlag(CatalogItemFlag.UNIQUE)),
																new CatalogProperty("generated", "databases:property.generated".LookUp("Generated"), Flags.HasFlag(CatalogItemFlag.GENERATED)),
																new CatalogProperty("references", "databases:property.references".LookUp("References"),
																					((ReferencedTable is null) ? null : (ReferencedTable + ((ReferencedColumn is null) ? string.Empty : ("." + ReferencedColumn)))))]);
	}


	/// <inheritdoc/>
	/// <remarks>Columns of tables can be dropped (ALTER TABLE … DROP COLUMN); SQLite refuses columns of the primary key, UNIQUE
	///          columns and columns that indexes, constraints, triggers or views use.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(!CanRename) { return []; }

		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_OWNER),
									 m => "ALTER TABLE " + Table.QualifiedName + " DROP COLUMN " + SqliteLanguage.Instance.QuoteIdentifier(Name))];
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
	/// <remarks>Foreign keys in SQLite reference tables of the same database.</remarks>
	public string? ReferencedTable
	{
		get;
	}


	/// <inheritdoc/>
	/// <remarks>NULL if the foreign key references the primary key without naming its columns.</remarks>
	public string? ReferencedColumn
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Columns of tables can be renamed (ALTER TABLE … RENAME COLUMN), columns of views and system tables cannot.</remarks>
	public bool CanRename
	{
		get { return ((!Table.Flags.HasFlag(CatalogItemFlag.SYSTEM)) && (Table.TableType == "table")); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		SqliteCatalog._CheckRename(this, name);
		if(name == Name) { return new([]); }

		SqliteLanguage lang = SqliteLanguage.Instance;
		return new(["ALTER TABLE " + Table.QualifiedName + " RENAME COLUMN " + lang.QuoteIdentifier(Name) + " TO " + lang.QuoteIdentifier(name)]);
	}


	/// <inheritdoc/>
	public async ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		IReadOnlyList<string> statements = await GetRenameStatementsAsync(name, cancellationToken).ConfigureAwait(false);
		try
		{
			await Catalog.ExecuteScriptAsync(statements, cancellationToken).ConfigureAwait(false);
		}
		catch(Exception ex) when (SqliteCatalog._GetRenameError(ex) is not null) { throw SqliteCatalog._GetRenameError(ex)!; }
	}
}