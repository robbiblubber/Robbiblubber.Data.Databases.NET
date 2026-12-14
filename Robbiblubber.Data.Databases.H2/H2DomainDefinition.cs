namespace Robbiblubber.Data.Databases.H2;

using System.Text;



/// <summary>This class describes an H2 domain, for the domain editor: base type, default, ON UPDATE expression, CHECK constraints
///          and comment.</summary>
/// <remarks>The base type of an existing domain cannot be changed. A CHECK constraint whose condition changes is dropped and added
///          again; the condition refers to the value as <c>VALUE</c>.</remarks>
public sealed class H2DomainDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="baseType">Base type, a data type or another domain.</param>
	public H2DomainDefinition(string schema, string name, string baseType = "INTEGER")
	{
		Schema = schema;
		Name = name;
		BaseType = baseType;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema, unquoted.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the base type.</summary>
	public string BaseType
	{
		get; set;
	}


	/// <summary>Gets or sets the default expression, NULL for none.</summary>
	public string? Default
	{
		get; set;
	}


	/// <summary>Gets or sets the expression set on updates without a value, NULL for none.</summary>
	public string? OnUpdate
	{
		get; set;
	}


	/// <summary>Gets the CHECK constraints.</summary>
	public List<H2CheckConstraint> Checks
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets the qualified name, quoted where needed.</summary>
	public string QualifiedName
	{
		get { return _H2Sql._Qualify(Schema, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a domain.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the domain does not exist.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is not the catalog of an H2 connection.</exception>
	public static async Task<H2DomainDefinition?> LoadAsync(ICatalog catalog, string schema, string name, CancellationToken cancellationToken = default)
	{
		H2Catalog c = _H2Sql._Catalog(catalog);
		string where = "DOMAIN_SCHEMA = " + H2Catalog._Literal(schema) + " AND DOMAIN_NAME = " + H2Catalog._Literal(name);

		List<_H2Row> rows = await c._QueryAsync("SELECT DATA_TYPE_SQL(DOMAIN_SCHEMA, DOMAIN_NAME, 'DOMAIN', DTD_IDENTIFIER) AS TYPE_SQL, PARENT_DOMAIN_SCHEMA, " +
												"PARENT_DOMAIN_NAME, DOMAIN_DEFAULT, DOMAIN_ON_UPDATE, REMARKS FROM INFORMATION_SCHEMA.DOMAINS WHERE " + where,
												cancellationToken).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		_H2Row r = rows[0];
		string? parent = r._Text("PARENT_DOMAIN_NAME");
		string? parentSchema = r._Text("PARENT_DOMAIN_SCHEMA");
		string type = ((parent is null) ? (r._Text("TYPE_SQL") ?? string.Empty)
										: ((parentSchema is null) || (parentSchema == schema)) ? _H2Sql._Quote(parent) : _H2Sql._Qualify(parentSchema, parent));
		H2DomainDefinition rval = new(schema, name, type) { Default = r._Text("DOMAIN_DEFAULT"), OnUpdate = r._Text("DOMAIN_ON_UPDATE"), Comment = r._Text("REMARKS") };

		List<_H2Row> checks = await c._QueryAsync("SELECT DC.CONSTRAINT_NAME, CC.CHECK_CLAUSE FROM INFORMATION_SCHEMA.DOMAIN_CONSTRAINTS DC " +
												  "JOIN INFORMATION_SCHEMA.CHECK_CONSTRAINTS CC ON CC.CONSTRAINT_SCHEMA = DC.CONSTRAINT_SCHEMA " +
												  "AND CC.CONSTRAINT_NAME = DC.CONSTRAINT_NAME WHERE DC.DOMAIN_SCHEMA = " + H2Catalog._Literal(schema) +
												  " AND DC.DOMAIN_NAME = " + H2Catalog._Literal(name) +
												  " ORDER BY DC.CONSTRAINT_NAME", cancellationToken).ConfigureAwait(false);
		foreach(_H2Row i in checks)
		{
			string checkName = (i._Text("CONSTRAINT_NAME") ?? string.Empty);
			rval.Checks.Add(new H2CheckConstraint((i._Text("CHECK_CLAUSE") ?? string.Empty), checkName) { _OriginalName = checkName });
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public H2DomainDefinition Clone()
	{
		H2DomainDefinition rval = (H2DomainDefinition) MemberwiseClone();
		rval.Checks = Checks.Select(m => (H2CheckConstraint) m.Clone()).ToList();
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new domain.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(H2DomainDefinition? original)
	{
		if(string.IsNullOrWhiteSpace(Name)) { return _H2Sql._Error("domain", "name", "The domain needs a name."); }
		if(string.IsNullOrWhiteSpace(BaseType)) { return _H2Sql._Error("domain", "type", "The domain needs a base type."); }
		if((original is not null) && (!_H2Sql._Same(BaseType, original.BaseType))) { return _H2Sql._Error("domain", "basetype", "H2 cannot change the base type of a domain."); }
		if(Checks.Any(m => string.IsNullOrWhiteSpace(m.Expression))) { return _H2Sql._Error("domain", "check", "A CHECK constraint needs a condition."); }

		HashSet<string> names = [];
		foreach(string i in Checks.Select(m => m.Name).OfType<string>().Where(m => !string.IsNullOrWhiteSpace(m)))
		{
			if(!names.Add(i.Trim())) { return _H2Sql._Error("domain", "constraintname", "There are two constraints $name.", i.Trim()); }
		}
		return null;
	}


	/// <summary>Gets the statements that create the domain or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new domain.</param>
	/// <returns>Returns the statements; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(H2DomainDefinition? original)
	{
		List<string> rval = [];
		if(original is null)
		{
			StringBuilder create = new("CREATE DOMAIN " + QualifiedName + " AS " + BaseType.Trim());
			if(Default is not null) { create.Append(" DEFAULT " + Default.Trim()); }
			if(OnUpdate is not null) { create.Append(" ON UPDATE " + OnUpdate.Trim()); }
			foreach(H2CheckConstraint i in Checks) { create.Append(" " + i.ToSql()); }
			rval.Add(create.ToString());
			if(Comment is not null) { rval.Add("COMMENT ON DOMAIN " + QualifiedName + " IS " + _H2Sql._Literal(Comment)); }
			return rval;
		}

		if(Name.Trim() != original.Name) { rval.Add("ALTER DOMAIN " + original.QualifiedName + " RENAME TO " + _H2Sql._Quote(Name.Trim())); }
		string head = ("ALTER DOMAIN " + QualifiedName + " ");
		if(!_H2Sql._Same(Default, original.Default)) { rval.Add(head + ((Default is null) ? "DROP DEFAULT" : ("SET DEFAULT " + Default.Trim()))); }
		if(!_H2Sql._Same(OnUpdate, original.OnUpdate)) { rval.Add(head + ((OnUpdate is null) ? "DROP ON UPDATE" : ("SET ON UPDATE " + OnUpdate.Trim()))); }

		Dictionary<string, H2CheckConstraint> current = Checks.Where(m => m.IsExisting).ToDictionary(m => m._OriginalName!);
		List<H2CheckConstraint> add = Checks.Where(m => !m.IsExisting).ToList();
		foreach(H2CheckConstraint i in original.Checks)
		{
			string name = i._OriginalName!;
			if(current.TryGetValue(name, out H2CheckConstraint? c) && _H2Sql._Same(c.Expression, i.Expression))
			{
				if((!string.IsNullOrWhiteSpace(c.Name)) && (c.Name.Trim() != name)) { rval.Add(head + "RENAME CONSTRAINT " + _H2Sql._Quote(name) + " TO " + _H2Sql._Quote(c.Name.Trim())); }
				continue;
			}
			rval.Add(head + "DROP CONSTRAINT " + _H2Sql._Quote(name));
			if(c is not null) { add.Add(c); }
		}
		foreach(H2CheckConstraint i in add) { rval.Add(head + "ADD " + i.ToSql()); }

		if(Comment != original.Comment) { rval.Add("COMMENT ON DOMAIN " + QualifiedName + " IS " + _H2Sql._Literal(Comment)); }
		return rval;
	}
}
