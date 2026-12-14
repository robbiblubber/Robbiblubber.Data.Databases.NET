namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class describes an H2 schema, for the schema editor: name, owner and comment.</summary>
/// <remarks>The owner is set when the schema is created; H2 cannot change it. <c>INFORMATION_SCHEMA</c> is read-only.</remarks>
public sealed class H2SchemaDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name, unquoted.</param>
	public H2SchemaDefinition(string name)
	{
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the owner, unquoted; NULL or empty for the current user.</summary>
	public string? Owner
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets why the schema cannot be changed, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a schema.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the schema does not exist.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is not the catalog of an H2 connection.</exception>
	public static async Task<H2SchemaDefinition?> LoadAsync(ICatalog catalog, string name, CancellationToken cancellationToken = default)
	{
		List<_H2Row> rows = await _H2Sql._Catalog(catalog)._QueryAsync("SELECT SCHEMA_OWNER, REMARKS FROM INFORMATION_SCHEMA.SCHEMATA WHERE SCHEMA_NAME = " +
																		H2Catalog._Literal(name), cancellationToken).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		return new H2SchemaDefinition(name)
		{
			Owner = rows[0]._Text("SCHEMA_OWNER"),
			Comment = rows[0]._Text("REMARKS"),
			ReadOnlyReason = (H2Catalog._IsSystemSchema(name) ? _H2Sql._Error("schema", "readonly", "The schema $name belongs to H2 and cannot be changed.", name) : null)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public H2SchemaDefinition Clone()
	{
		return (H2SchemaDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new schema.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(H2SchemaDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(string.IsNullOrWhiteSpace(Name)) { return _H2Sql._Error("schema", "name", "The schema needs a name."); }
		if((original is not null) && (!_H2Sql._Same(Owner, original.Owner))) { return _H2Sql._Error("schema", "owner", "H2 cannot change the owner of a schema."); }
		return null;
	}


	/// <summary>Gets the statements that create the schema or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new schema.</param>
	/// <returns>Returns the statements; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(H2SchemaDefinition? original)
	{
		List<string> rval = [];
		string name = _H2Sql._Quote(Name.Trim());
		if(original is null)
		{
			rval.Add("CREATE SCHEMA " + name + (string.IsNullOrWhiteSpace(Owner) ? string.Empty : (" AUTHORIZATION " + _H2Sql._Quote(Owner.Trim()))));
			if(Comment is not null) { rval.Add("COMMENT ON SCHEMA " + name + " IS " + _H2Sql._Literal(Comment)); }
			return rval;
		}

		if(Name.Trim() != original.Name) { rval.Add("ALTER SCHEMA " + _H2Sql._Quote(original.Name) + " RENAME TO " + name); }
		if(Comment != original.Comment) { rval.Add("COMMENT ON SCHEMA " + name + " IS " + _H2Sql._Literal(Comment)); }
		return rval;
	}
}
