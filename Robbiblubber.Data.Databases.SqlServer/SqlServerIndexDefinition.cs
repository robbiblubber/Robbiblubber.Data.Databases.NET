namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class describes a rowstore index of a SQL Server table or view, for the index editor.</summary>
/// <remarks><para>A new index is created with <c>CREATE INDEX</c>. A changed index is created again with
///          <c>DROP_EXISTING = ON</c>, which keeps it usable until the new one is there; only a change between clustered and
///          nonclustered drops it first. A changed fill factor alone rebuilds the index. The index is renamed last with
///          <c>sp_rename</c>.</para>
///          <para>Of indexes of primary keys and unique constraints only the name and the fill factor can be changed; columnstore,
///          XML, spatial and hash indexes are read-only.</para></remarks>
public sealed class SqlServerIndexDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema of the table.</param>
	/// <param name="table">Table or view.</param>
	/// <param name="name">Name.</param>
	public SqlServerIndexDefinition(string? database, string schema, string table, string name)
	{
		Database = database;
		Schema = schema;
		Table = table;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, NULL for the database of the connection.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets the schema of the table.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the table or view.</summary>
	public string Table
	{
		get;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the key columns in their order, with their sort order.</summary>
	public List<(string Name, bool Descending)> Columns
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the included columns (<c>INCLUDE</c>), which only the leaf level holds.</summary>
	public List<string> Included
	{
		get; set;
	} = [];


	/// <summary>Gets or sets if the values of the key are unique.</summary>
	public bool Unique
	{
		get; set;
	}


	/// <summary>Gets or sets if the index is clustered: it holds the rows of the table in the order of its key.</summary>
	public bool Clustered
	{
		get; set;
	}


	/// <summary>Gets or sets the condition of a filtered index (<c>WHERE</c>), NULL for none.</summary>
	public string? Filter
	{
		get; set;
	}


	/// <summary>Gets or sets the fill factor in percent, NULL for the default of the server.</summary>
	public int? FillFactor
	{
		get; set;
	}


	/// <summary>Gets if the index belongs to the primary key.</summary>
	public bool IsPrimaryKey
	{
		get; private set;
	}


	/// <summary>Gets if the index belongs to a unique constraint.</summary>
	public bool IsUniqueConstraint
	{
		get; private set;
	}


	/// <summary>Gets if the index belongs to a constraint, so its columns cannot be changed.</summary>
	public bool IsConstraint
	{
		get { return (IsPrimaryKey || IsUniqueConstraint); }
	}


	/// <summary>Gets the columns of the table, in their order.</summary>
	public IReadOnlyList<string> TableColumns
	{
		get; private set;
	} = [];


	/// <summary>Gets why the index cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name of the table as it is written in SQL.</summary>
	public string QualifiedTable
	{
		get { return SqlServerCatalog._Qualify(Schema, Table); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of an index from the database, or only the columns of the table for a new index.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema of the table.</param>
	/// <param name="table">Table or view.</param>
	/// <param name="name">Name; NULL reads only the columns of the table, for a new index.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such index or table.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerIndexDefinition?> LoadAsync(ICatalog catalog, string? database, string schema, string table, string? name, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(schema);
		ArgumentNullException.ThrowIfNull(table);

		string id = ("OBJECT_ID(" + SqlServerCatalog._Literal(SqlServerCatalog._Qualify(schema, table)) + ")");
		List<string> columns = (await c._QueryAsync(database, "SELECT c.name FROM sys.columns c WHERE c.object_id = " + id + " ORDER BY c.column_id", cancellationToken).ConfigureAwait(false))
							   .Select(m => SqlServerCatalog._String(m[0]) ?? string.Empty).ToList();
		if(columns.Count == 0) { return null; }
		if(name is null) { return new SqlServerIndexDefinition(database, schema, table, string.Empty) { TableColumns = columns }; }

		object?[]? row = (await c._QueryAsync(database, "SELECT i.index_id, i.type, i.is_unique, i.is_primary_key, i.is_unique_constraint, i.filter_definition, i.fill_factor, " +
														"i.is_hypothetical, OBJECTPROPERTY(i.object_id, 'IsMSShipped') FROM sys.indexes i WHERE i.object_id = " + id + " AND i.name = " + SqlServerCatalog._Literal(name),
											  cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		long type = (SqlServerCatalog._Long(row[1]) ?? 0), fill = (SqlServerCatalog._Long(row[6]) ?? 0);
		SqlServerIndexDefinition rval = new(database, schema, table, name)
		{
			TableColumns = columns,
			Clustered = (type == 1),
			Unique = SqlServerCatalog._Bool(row[2]),
			IsPrimaryKey = SqlServerCatalog._Bool(row[3]),
			IsUniqueConstraint = SqlServerCatalog._Bool(row[4]),
			Filter = _StripParentheses(SqlServerCatalog._String(row[5])),
			FillFactor = ((fill == 0) ? null : (int) fill)
		};
		if(type is not (1 or 2))
		{
			rval.ReadOnlyReason = "sqlserver:index.readonly.type".LookUp("Only clustered and nonclustered rowstore indexes can be changed with the editor.");
		}
		else if(SqlServerCatalog._Bool(row[8]))
		{
			rval.ReadOnlyReason = "sqlserver:index.readonly.system".LookUp("The index belongs to a table of SQL Server and cannot be changed.");
		}

		foreach(object?[] i in await c._QueryAsync(database, "SELECT c.name, ic.is_descending_key, ic.is_included_column FROM sys.index_columns ic " +
															  "JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id " +
															  "WHERE ic.object_id = " + id + " AND ic.index_id = " + (SqlServerCatalog._Long(row[0]) ?? 0).ToString(CultureInfo.InvariantCulture) +
															  " ORDER BY ic.is_included_column, CASE WHEN ic.key_ordinal = 0 THEN ic.index_column_id ELSE ic.key_ordinal END",
												   cancellationToken).ConfigureAwait(false))
		{
			string column = (SqlServerCatalog._String(i[0]) ?? string.Empty);
			if(SqlServerCatalog._Bool(i[2])) { rval.Included.Add(column); }
			else { rval.Columns.Add((column, SqlServerCatalog._Bool(i[1]))); }
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes the parentheses that SQL Server puts around a filter.</summary>
	/// <param name="filter">Filter, for example <c>([a]&gt;(0))</c>.</param>
	/// <returns>Returns the filter without the outer parentheses, NULL for none.</returns>
	private static string? _StripParentheses(string? filter)
	{
		string? rval = filter?.Trim();
		if(string.IsNullOrEmpty(rval)) { return null; }
		if(rval.StartsWith('(') && rval.EndsWith(')'))
		{
			int depth = 0;
			for(int i = 0; i < rval.Length; i++)
			{
				if(rval[i] == '(') { depth++; }
				else if((rval[i] == ')') && (--depth == 0) && (i < (rval.Length - 1))) { return rval; }
			}
			rval = rval[1..^1].Trim();
		}
		return rval;
	}


	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return SqlServerDefinitions._Error("index", key, text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement that creates the index.</summary>
	/// <param name="name">Name.</param>
	/// <param name="dropExisting">Determines if the statement replaces the existing index (<c>DROP_EXISTING = ON</c>).</param>
	/// <returns>Returns the statement.</returns>
	private string _GetCreateStatement(string name, bool dropExisting)
	{
		List<string> options = [];
		if(FillFactor is int fill) { options.Add("FILLFACTOR = " + fill.ToString(CultureInfo.InvariantCulture)); }
		if(dropExisting) { options.Add("DROP_EXISTING = ON"); }

		return ("CREATE " + (Unique ? "UNIQUE " : string.Empty) + (Clustered ? "CLUSTERED" : "NONCLUSTERED") + " INDEX " + SqlServerCatalog._Quote(name) + " ON " + QualifiedTable +
				" (" + string.Join(", ", Columns.Select(m => SqlServerCatalog._Quote(m.Name) + (m.Descending ? " DESC" : string.Empty))) + ")" +
				((Included.Count > 0) ? ("\n    INCLUDE (" + string.Join(", ", Included.Select(SqlServerCatalog._Quote)) + ")") : string.Empty) +
				(string.IsNullOrWhiteSpace(Filter) ? string.Empty : ("\n    WHERE " + Filter.Trim())) +
				((options.Count > 0) ? ("\n    WITH (" + string.Join(", ", options) + ")") : string.Empty));
	}


	/// <summary>Gets if the structure of the index differs from another definition: columns, included columns, unique,
	///          clustered or filter.</summary>
	/// <param name="other">Other definition.</param>
	/// <returns>Returns TRUE if the structure differs, otherwise returns FALSE.</returns>
	private bool _StructureDiffers(SqlServerIndexDefinition other)
	{
		return ((!Columns.SequenceEqual(other.Columns)) || (!Included.SequenceEqual(other.Included)) || (Unique != other.Unique) || (Clustered != other.Clustered) ||
				(!string.Equals(Filter?.Trim() ?? string.Empty, other.Filter?.Trim() ?? string.Empty, StringComparison.Ordinal)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition, with copies of the lists of columns.</summary>
	/// <returns>Returns the copy.</returns>
	public SqlServerIndexDefinition Clone()
	{
		SqlServerIndexDefinition rval = (SqlServerIndexDefinition) MemberwiseClone();
		rval.Columns = [.. Columns];
		rval.Included = [.. Included];
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(SqlServerIndexDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!SqlServerDefinitions._IsValidName(Name)) { return _Error("name", "The index needs a name of at most 128 characters."); }
		if(Columns.Count == 0) { return _Error("columns", "The index needs at least one column."); }
		if(Columns.Any(m => string.IsNullOrWhiteSpace(m.Name)) || Included.Any(string.IsNullOrWhiteSpace)) { return _Error("empty", "A column has no name."); }

		HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
		foreach(string i in Columns.Select(m => m.Name).Concat(Included))
		{
			if(!names.Add(i)) { return SqlServerDefinitions._Error("index", "twice", "The column $name is in the index twice.", ("name", i)); }
		}
		if(Clustered && (Included.Count > 0)) { return _Error("clusteredinclude", "A clustered index holds all columns; it has no included columns."); }
		if(Clustered && (!string.IsNullOrWhiteSpace(Filter))) { return _Error("clusteredfilter", "A clustered index cannot have a filter."); }
		if((FillFactor is int fill) && ((fill < 1) || (fill > 100))) { return _Error("fillfactor", "The fill factor is between 1 and 100 percent."); }
		if((original is not null) && original.IsConstraint && _StructureDiffers(original))
		{
			return _Error("constraint", "The columns, uniqueness, clustering and filter of the index of a constraint are changed with the constraint.");
		}
		return null;
	}


	/// <summary>Gets the statements that create the index or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes. In another database than the
	///          database of the connection, the first statement is <c>USE</c>.</returns>
	public IReadOnlyList<string> GetStatements(SqlServerIndexDefinition? original)
	{
		List<string> rval = [];
		if(original is null)
		{
			rval.Add(_GetCreateStatement(Name, false));
			return SqlServerDefinitions._InDatabase(Database, rval);
		}

		if(_StructureDiffers(original))
		{
			if(Clustered != original.Clustered)
			{
				rval.Add("DROP INDEX " + SqlServerCatalog._Quote(original.Name) + " ON " + QualifiedTable);
				rval.Add(_GetCreateStatement(original.Name, false));
			}
			else { rval.Add(_GetCreateStatement(original.Name, true)); }
		}
		else if(FillFactor != original.FillFactor)
		{
			rval.Add("ALTER INDEX " + SqlServerCatalog._Quote(original.Name) + " ON " + QualifiedTable + " REBUILD WITH (FILLFACTOR = " +
					 (FillFactor ?? 0).ToString(CultureInfo.InvariantCulture) + ")");
		}
		if(Name != original.Name)
		{
			rval.Add("EXEC sp_rename " + SqlServerCatalog._Literal(QualifiedTable + "." + SqlServerCatalog._Quote(original.Name)) + ", " + SqlServerCatalog._Literal(Name) + ", N'INDEX'");
		}
		return SqlServerDefinitions._InDatabase(Database, rval);
	}
}
