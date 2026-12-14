namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class describes an H2 index, for the index editor.</summary>
/// <remarks>If anything but the name and the comment changes, the index is dropped and created again. Indexes that H2 creates for
///          constraints are read-only (<see cref="ReadOnlyReason"/>).</remarks>
public sealed class H2IndexDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="table">Table, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public H2IndexDefinition(string schema, string table, string name)
	{
		Schema = schema;
		Table = table;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema of the index and its table, unquoted.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the table, unquoted.</summary>
	public string Table
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets if the index is unique.</summary>
	public bool IsUnique
	{
		get; set;
	}


	/// <summary>Gets or sets if the index is a hash index, which only finds equal values.</summary>
	public bool IsHash
	{
		get; set;
	}


	/// <summary>Gets the columns.</summary>
	public List<H2IndexColumn> Columns
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets why the index cannot be changed, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name, quoted where needed.</summary>
	public string QualifiedName
	{
		get { return _H2Sql._Qualify(Schema, Name); }
	}


	/// <summary>Gets the qualified name of the table, quoted where needed.</summary>
	public string QualifiedTable
	{
		get { return _H2Sql._Qualify(Schema, Table); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of an index.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the index does not exist.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is not the catalog of an H2 connection.</exception>
	public static async Task<H2IndexDefinition?> LoadAsync(ICatalog catalog, string schema, string name, CancellationToken cancellationToken = default)
	{
		List<_H2Row> rows = await _H2Sql._Catalog(catalog)._QueryAsync("SELECT I.TABLE_NAME, I.INDEX_TYPE_NAME, I.IS_GENERATED, I.REMARKS, C.COLUMN_NAME, " +
																		"C.ORDERING_SPECIFICATION FROM INFORMATION_SCHEMA.INDEXES I " +
																		"LEFT JOIN INFORMATION_SCHEMA.INDEX_COLUMNS C ON C.INDEX_SCHEMA = I.INDEX_SCHEMA AND C.INDEX_NAME = I.INDEX_NAME " +
																		"WHERE I.INDEX_SCHEMA = " + H2Catalog._Literal(schema) + " AND I.INDEX_NAME = " +
																		H2Catalog._Literal(name) + " ORDER BY C.ORDINAL_POSITION", cancellationToken).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		string type = (rows[0]._Text("INDEX_TYPE_NAME") ?? string.Empty);
		H2IndexDefinition rval = new(schema, (rows[0]._Text("TABLE_NAME") ?? string.Empty), name)
		{
			IsUnique = type.StartsWith("UNIQUE", StringComparison.Ordinal),
			IsHash = type.Contains("HASH", StringComparison.Ordinal),
			Comment = rows[0]._Text("REMARKS")
		};
		if(rows[0]._Bool("IS_GENERATED") || (type is not ("INDEX" or "UNIQUE INDEX" or "HASH INDEX" or "UNIQUE HASH INDEX")))
		{
			rval.ReadOnlyReason = _H2Sql._Error("index", "readonly", "The index $name belongs to a constraint and cannot be changed here.", name);
		}
		foreach(_H2Row i in rows)
		{
			if(i._Text("COLUMN_NAME") is string column) { rval.Columns.Add(new H2IndexColumn(column, (i._Text("ORDERING_SPECIFICATION") == "DESC"))); }
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public H2IndexDefinition Clone()
	{
		H2IndexDefinition rval = (H2IndexDefinition) MemberwiseClone();
		rval.Columns = Columns.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Gets the statement that creates the index.</summary>
	/// <returns>Returns the statement.</returns>
	public string GetCreateStatement()
	{
		return ("CREATE " + (IsUnique ? "UNIQUE " : string.Empty) + (IsHash ? "HASH " : string.Empty) + "INDEX " + QualifiedName + " ON " + QualifiedTable +
				" (" + string.Join(", ", Columns.Select(m => m.ToSql())) + ")");
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(H2IndexDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(string.IsNullOrWhiteSpace(Name)) { return _H2Sql._Error("index", "name", "The index needs a name."); }
		if(Columns.Count == 0) { return _H2Sql._Error("index", "columns", "The index needs at least one column."); }
		if(Columns.Any(m => string.IsNullOrWhiteSpace(m.Name))) { return _H2Sql._Error("index", "column", "Every column of the index needs a name."); }
		if(Columns.GroupBy(m => m.Name.Trim()).FirstOrDefault(m => m.Count() > 1) is IGrouping<string, H2IndexColumn> twice)
		{
			return _H2Sql._Error("index", "duplicate", "The column $name is in the index twice.", twice.Key);
		}
		return null;
	}


	/// <summary>Gets the statements that create the index or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns the statements; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(H2IndexDefinition? original)
	{
		List<string> rval = [];
		if(original is null)
		{
			rval.Add(GetCreateStatement());
			if(Comment is not null) { rval.Add("COMMENT ON INDEX " + QualifiedName + " IS " + _H2Sql._Literal(Comment)); }
			return rval;
		}

		bool changed = ((IsUnique != original.IsUnique) || (IsHash != original.IsHash) || (!Columns.Select(m => m.ToSql()).SequenceEqual(original.Columns.Select(m => m.ToSql()))));
		if(changed)
		{
			rval.Add("DROP INDEX " + original.QualifiedName);
			rval.Add(GetCreateStatement());
			if(Comment is not null) { rval.Add("COMMENT ON INDEX " + QualifiedName + " IS " + _H2Sql._Literal(Comment)); }
			return rval;
		}

		if(Name.Trim() != original.Name) { rval.Add("ALTER INDEX " + original.QualifiedName + " RENAME TO " + _H2Sql._Quote(Name.Trim())); }
		if(Comment != original.Comment) { rval.Add("COMMENT ON INDEX " + QualifiedName + " IS " + _H2Sql._Literal(Comment)); }
		return rval;
	}
}
