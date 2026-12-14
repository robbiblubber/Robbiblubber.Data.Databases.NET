namespace Robbiblubber.Data.Databases.Oracle;

using Robbiblubber.Localization;



/// <summary>This class describes an Oracle index, for the index editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new index on a table. The
///          name, the visibility, the tablespace and the compression are changed with <c>ALTER INDEX</c> (the last two with
///          <c>REBUILD</c>); changed columns, uniqueness, <c>BITMAP</c> or <c>REVERSE</c> need a new index, which is dropped and
///          created again (<see cref="NeedsRebuild"/>).</para>
///          <para>The columns of indexes of constraints (primary keys, unique keys) cannot be changed here; they are changed with
///          the constraint. Partitioned, domain, LOB and index-organized indexes are read-only
///          (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed class OracleIndexDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">Owner as the data dictionary stores it.</param>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <param name="tableOwner">Owner of the table.</param>
	/// <param name="table">Table.</param>
	public OracleIndexDefinition(string owner, string name, string tableOwner, string table)
	{
		Owner = owner;
		Name = name;
		TableOwner = tableOwner;
		Table = table;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the owner.</summary>
	public string Owner
	{
		get;
	}


	/// <summary>Gets or sets the name as the data dictionary stores it.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets the owner of the table.</summary>
	public string TableOwner
	{
		get;
	}


	/// <summary>Gets the table.</summary>
	public string Table
	{
		get;
	}


	/// <summary>Gets or sets the columns: column names as they are written in SQL (quoted where needed) or expressions.</summary>
	public List<OracleIndexColumn> Columns
	{
		get; set;
	} = [];


	/// <summary>Gets or sets if the index is unique.</summary>
	public bool Unique
	{
		get; set;
	}


	/// <summary>Gets or sets if the index is a bitmap index.</summary>
	public bool Bitmap
	{
		get; set;
	}


	/// <summary>Gets or sets if the bytes of the keys are stored in reverse order (<c>REVERSE</c>).</summary>
	public bool Reverse
	{
		get; set;
	}


	/// <summary>Gets or sets if repeated key prefixes are compressed (<c>COMPRESS</c>).</summary>
	public bool Compress
	{
		get; set;
	}


	/// <summary>Gets or sets if the optimizer uses the index (not <c>INVISIBLE</c>).</summary>
	public bool Visible
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the tablespace, NULL for the default tablespace of the owner.</summary>
	public string? Tablespace
	{
		get; set;
	}


	/// <summary>Gets the constraint the index belongs to, NULL for none.</summary>
	public string? Constraint
	{
		get; private set;
	}


	/// <summary>Gets why the index cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return _OracleDefinitions._Qualify(Owner, Name); }
	}


	/// <summary>Gets the qualified name of the table as it is written in SQL.</summary>
	public string QualifiedTable
	{
		get { return _OracleDefinitions._Qualify(TableOwner, Table); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of an index from the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such index.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<OracleIndexDefinition?> LoadAsync(ICatalog catalog, string owner, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not OracleCatalog c) { throw new ArgumentException("The catalog is no Oracle catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(owner);
		ArgumentNullException.ThrowIfNull(name);

		List<object?[]> rows = await c._QueryAsync("SELECT i.table_owner, i.table_name, i.index_type, i.uniqueness, i.compression, i.visibility, i.tablespace_name, i.partitioned, " +
												   "(SELECT MAX(k.constraint_name) FROM all_constraints k WHERE k.index_owner = i.owner AND k.index_name = i.index_name " +
												   "AND k.constraint_type IN ('P', 'U')) FROM all_indexes i WHERE i.owner = :o AND i.index_name = :n",
												   cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		object?[] row = rows[0];
		string type = (OracleCatalog._String(row[2]) ?? string.Empty);
		OracleIndexDefinition rval = new(owner, name, OracleCatalog._String(row[0])!, OracleCatalog._String(row[1])!)
		{
			Unique = (OracleCatalog._String(row[3]) == "UNIQUE"),
			Bitmap = type.Contains("BITMAP", StringComparison.Ordinal),
			Reverse = type.EndsWith("/REV", StringComparison.Ordinal),
			Compress = (OracleCatalog._String(row[4]) is string compression && compression.StartsWith("ENABLED", StringComparison.Ordinal)),
			Visible = (OracleCatalog._String(row[5]) != "INVISIBLE"),
			Tablespace = OracleCatalog._String(row[6]),
			Constraint = OracleCatalog._String(row[8])
		};
		if(OracleCatalog._Bool(row[7]))
		{
			rval.ReadOnlyReason = "oracle:index.readonly.partitioned".LookUp("The index is partitioned; change it in the SQL window.");
		}
		else if(type is not ("NORMAL" or "NORMAL/REV" or "BITMAP" or "FUNCTION-BASED NORMAL" or "FUNCTION-BASED BITMAP"))
		{
			rval.ReadOnlyReason = "oracle:index.readonly.type".LookUp("Indexes of the type $type cannot be changed here.", ("type", type));
		}

		List<object?[]> columns = await c._QueryAsync("SELECT c.column_name, c.descend, e.column_expression FROM all_ind_columns c LEFT JOIN all_ind_expressions e " +
													  "ON e.index_owner = c.index_owner AND e.index_name = c.index_name AND e.column_position = c.column_position " +
													  "WHERE c.index_owner = :o AND c.index_name = :n ORDER BY c.column_position", cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false);
		foreach(object?[] i in columns)
		{
			string expression = ((OracleCatalog._String(i[2]) is string e) ? e.Trim() : _OracleDefinitions._Quote(OracleCatalog._String(i[0]) ?? string.Empty));
			if((expression.Length > 2) && (expression[0] == '"') && (expression[^1] == '"') && (expression.IndexOf('"', 1) == (expression.Length - 1)))
			{
				expression = _OracleDefinitions._Quote(expression[1..^1]);
			}
			rval.Columns.Add(new(expression, (OracleCatalog._String(i[1]) == "DESC")));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleIndexDefinition Clone()
	{
		OracleIndexDefinition rval = (OracleIndexDefinition) MemberwiseClone();
		rval.Columns = [.. Columns];
		return rval;
	}


	/// <summary>Gets if the changes need a new index: the columns, the uniqueness, <c>BITMAP</c> or <c>REVERSE</c> have changed.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns TRUE if the index is dropped and created again, otherwise returns FALSE.</returns>
	public bool NeedsRebuild(OracleIndexDefinition? original)
	{
		return ((original is not null) && ((Unique != original.Unique) || (Bitmap != original.Bitmap) || (Reverse != original.Reverse) || (!Columns.SequenceEqual(original.Columns))));
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(OracleIndexDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!_OracleDefinitions._IsValidName(Name)) { return _OracleDefinitions._Error("index", "name", "The index needs a name of at most 128 bytes, without double quotes."); }
		if(Columns.Count == 0) { return _OracleDefinitions._Error("index", "columns", "The index needs at least one column."); }
		if(Columns.Any(m => m.Expression.Trim().Length == 0)) { return _OracleDefinitions._Error("index", "column", "A column of the index is empty."); }
		if(Columns.Count > 32) { return _OracleDefinitions._Error("index", "count", "An index has at most 32 columns."); }
		if(Bitmap && Unique) { return _OracleDefinitions._Error("index", "bitmapunique", "A bitmap index cannot be unique."); }
		if(Bitmap && Reverse) { return _OracleDefinitions._Error("index", "bitmapreverse", "A bitmap index cannot be reversed."); }
		if(Bitmap && Compress) { return _OracleDefinitions._Error("index", "bitmapcompress", "A bitmap index cannot use key compression."); }
		if(Unique && Compress && (Columns.Count < 2)) { return _OracleDefinitions._Error("index", "uniquecompress", "A unique index needs at least two columns for key compression."); }
		if((Tablespace is not null) && (!_OracleDefinitions._IsValidName(Tablespace))) { return _OracleDefinitions._Error("index", "tablespace", "The tablespace is not valid."); }
		if((original?.Constraint is string constraint) && NeedsRebuild(original))
		{
			return _OracleDefinitions._Error("index", "constraint", "The index belongs to the constraint $name; change its columns with the constraint.", ("name", constraint));
		}
		return null;
	}


	/// <summary>Gets the statements that create the index or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new index.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks>An index that is not rebuilt is renamed last, so a failing change leaves its name as it was.</remarks>
	public IReadOnlyList<string> GetStatements(OracleIndexDefinition? original)
	{
		List<string> rval = [];

		if((original is null) || NeedsRebuild(original))
		{
			if(original is not null) { rval.Add("DROP INDEX " + original.QualifiedName); }
			rval.Add("CREATE " + (Unique ? "UNIQUE " : (Bitmap ? "BITMAP " : string.Empty)) + "INDEX " + QualifiedName + " ON " + QualifiedTable + " (" +
					 string.Join(", ", Columns.Select(m => m.Expression.Trim() + (m.Descending ? " DESC" : string.Empty))) + ")" +
					 ((Tablespace is null) ? string.Empty : ("\nTABLESPACE " + _OracleDefinitions._Quote(Tablespace))) +
					 (Compress ? "\nCOMPRESS" : string.Empty) + (Reverse ? "\nREVERSE" : string.Empty) + (Visible ? string.Empty : "\nINVISIBLE"));
			return rval;
		}

		if((!string.Equals(Tablespace, original.Tablespace, StringComparison.Ordinal)) || (Compress != original.Compress))
		{
			rval.Add("ALTER INDEX " + original.QualifiedName + " REBUILD" + ((Tablespace is null) ? string.Empty : (" TABLESPACE " + _OracleDefinitions._Quote(Tablespace))) +
					 ((Compress != original.Compress) ? (Compress ? " COMPRESS" : " NOCOMPRESS") : string.Empty));
		}
		if(Visible != original.Visible) { rval.Add("ALTER INDEX " + original.QualifiedName + (Visible ? " VISIBLE" : " INVISIBLE")); }
		if(Name != original.Name) { rval.Add("ALTER INDEX " + original.QualifiedName + " RENAME TO " + _OracleDefinitions._Quote(Name)); }
		return rval;
	}
}



/// <summary>This record describes a column of an index.</summary>
/// <param name="Expression">Column name as it is written in SQL, quoted where needed, or an expression, for example
///                          <c>UPPER(NAME)</c>.</param>
/// <param name="Descending">Determines if the column is sorted in descending order.</param>
public sealed record class OracleIndexColumn(string Expression, bool Descending);
