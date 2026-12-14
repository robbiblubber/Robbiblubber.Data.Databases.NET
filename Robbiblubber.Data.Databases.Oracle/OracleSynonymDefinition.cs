namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes an Oracle synonym, private or public, for the synonym editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new synonym. A changed target
///          is set with <c>CREATE OR REPLACE SYNONYM</c>; a new name creates the synonym under that name and drops the old one,
///          because <c>RENAME</c> only works for private synonyms of the session user.</para>
///          <para>Public synonyms have the owner <c>PUBLIC</c> (<see cref="OracleSchemaItem.PUBLIC"/>); creating them needs the
///          privilege <c>CREATE PUBLIC SYNONYM</c>.</para></remarks>
public sealed class OracleSynonymDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">Owner as the data dictionary stores it; <c>PUBLIC</c> for a public synonym.</param>
	/// <param name="name">Name as the data dictionary stores it.</param>
	public OracleSynonymDefinition(string owner, string name)
	{
		Owner = owner;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the owner; <c>PUBLIC</c> for a public synonym.</summary>
	public string Owner
	{
		get;
	}


	/// <summary>Gets if the synonym is public.</summary>
	public bool IsPublic
	{
		get { return (Owner == OracleSchemaItem.PUBLIC); }
	}


	/// <summary>Gets or sets the name as the data dictionary stores it.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the owner of the target as the data dictionary stores it, NULL for the schema of the synonym (or of
	///          the user, for public synonyms).</summary>
	public string? TargetOwner
	{
		get; set;
	}


	/// <summary>Gets or sets the target as the data dictionary stores it.</summary>
	public string TargetName
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the database link of the target, NULL for a local target.</summary>
	public string? Link
	{
		get; set;
	}


	/// <summary>Gets the name of the synonym as it is written in SQL: qualified for private synonyms, unqualified for public
	///          ones.</summary>
	public string SqlName
	{
		get { return (IsPublic ? _OracleDefinitions._Quote(Name) : _OracleDefinitions._Qualify(Owner, Name)); }
	}


	/// <summary>Gets the target as it is written in SQL, for example <c>HR.EMP@REMOTE</c>.</summary>
	public string SqlTarget
	{
		get
		{
			string rval = ((TargetOwner is null) ? _OracleDefinitions._Quote(TargetName) : _OracleDefinitions._Qualify(TargetOwner, TargetName));
			return ((Link is null) ? rval : (rval + "@" + Link));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a synonym from the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="owner">Owner; <c>PUBLIC</c> for a public synonym.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such synonym.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<OracleSynonymDefinition?> LoadAsync(ICatalog catalog, string owner, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not OracleCatalog c) { throw new ArgumentException("The catalog is no Oracle catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(owner);
		ArgumentNullException.ThrowIfNull(name);

		List<object?[]> rows = await c._QueryAsync("SELECT table_owner, table_name, db_link FROM all_synonyms WHERE owner = :o AND synonym_name = :n",
												   cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		return new(owner, name) { TargetOwner = OracleCatalog._String(rows[0][0]), TargetName = (OracleCatalog._String(rows[0][1]) ?? string.Empty),
								  Link = OracleCatalog._String(rows[0][2]) };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleSynonymDefinition Clone()
	{
		return (OracleSynonymDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new synonym.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(OracleSynonymDefinition? original)
	{
		if(!_OracleDefinitions._IsValidName(Name)) { return _OracleDefinitions._Error("synonym", "name", "The synonym needs a name of at most 128 bytes, without double quotes."); }
		if(!_OracleDefinitions._IsValidName(TargetName)) { return _OracleDefinitions._Error("synonym", "target", "The synonym needs a target."); }
		if((TargetOwner is not null) && (!_OracleDefinitions._IsValidName(TargetOwner))) { return _OracleDefinitions._Error("synonym", "targetowner", "The schema of the target is not valid."); }
		if((Link is not null) && (Link.Trim().Length == 0)) { return _OracleDefinitions._Error("synonym", "link", "The database link is empty."); }
		return null;
	}


	/// <summary>Gets the statements that create the synonym or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new synonym.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(OracleSynonymDefinition? original)
	{
		string create = ("SYNONYM " + SqlName + " FOR " + SqlTarget);
		string kind = (IsPublic ? "PUBLIC " : string.Empty);

		if(original is null) { return ["CREATE " + kind + create]; }
		if(Name != original.Name) { return ["CREATE " + kind + create, "DROP " + kind + "SYNONYM " + original.SqlName]; }
		if(SqlTarget != original.SqlTarget) { return ["CREATE OR REPLACE " + kind + create]; }
		return [];
	}
}
