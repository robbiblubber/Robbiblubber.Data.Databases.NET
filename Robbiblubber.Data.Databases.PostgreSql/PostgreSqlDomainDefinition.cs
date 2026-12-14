namespace Robbiblubber.Data.Databases.PostgreSql;

using Robbiblubber.Localization;



/// <summary>This class holds the definition of a PostgreSQL domain for the type editor and creates the statements that create or
///          change it.</summary>
/// <remarks>The base type of an existing domain cannot be changed. A check constraint whose expression changes is dropped and added
///          again, so the values of the domain are checked again.</remarks>
public sealed class PostgreSqlDomainDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="baseType">Base type.</param>
	public PostgreSqlDomainDefinition(string schema, string name, string baseType = "integer")
	{
		Schema = schema;
		Name = name;
		BaseType = baseType;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the expression of a check constraint.</summary>
	/// <param name="definition">Definition of <c>pg_get_constraintdef</c>, for example <c>CHECK ((VALUE &gt; 0))</c>.</param>
	/// <returns>Returns the expression without <c>CHECK</c> and the outer parentheses, for example <c>(VALUE &gt; 0)</c>.</returns>
	internal static string _GetExpression(string definition)
	{
		string rval = definition.Trim();
		if(rval.EndsWith(" NOT VALID", StringComparison.Ordinal)) { rval = rval[..^10].TrimEnd(); }
		if(rval.StartsWith("CHECK (", StringComparison.Ordinal) && rval.EndsWith(')')) { rval = rval[7..^1]; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a domain.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="oid">Object identifier of the domain.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the domain does not exist.</returns>
	public static async Task<PostgreSqlDomainDefinition?> LoadAsync(ICatalog catalog, long oid, CancellationToken cancellationToken = default)
	{
		PostgreSqlCatalog cat = (PostgreSqlCatalog) catalog;
		object?[]? row = (await cat._QueryAsync("SELECT n.nspname::text, t.typname::text, format_type(t.typbasetype, t.typtypmod), t.typdefault, t.typnotnull, " +
												"pg_get_userbyid(t.typowner)::text, obj_description(t.oid, 'pg_type'), t.oid::bigint FROM pg_type t " +
												"JOIN pg_namespace n ON n.oid = t.typnamespace WHERE t.oid = @o::oid AND t.typtype = 'd'", cancellationToken,
												("o", oid)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		PostgreSqlDomainDefinition rval = new(PostgreSqlCatalog._String(row[0])!, PostgreSqlCatalog._String(row[1])!, (PostgreSqlCatalog._String(row[2]) ?? string.Empty))
		{
			Oid = PostgreSqlCatalog._Long(row[7]),
			Default = PostgreSqlCatalog._String(row[3]),
			NotNull = PostgreSqlCatalog._Bool(row[4]),
			Owner = PostgreSqlCatalog._String(row[5]),
			Comment = PostgreSqlCatalog._String(row[6])
		};
		foreach(object?[] i in await cat._QueryAsync("SELECT conname::text, pg_get_constraintdef(oid) FROM pg_constraint WHERE contypid = @o::oid AND contype = 'c' " +
													 "ORDER BY conname", cancellationToken, ("o", oid)).ConfigureAwait(false))
		{
			string name = PostgreSqlCatalog._String(i[0])!;
			rval.Checks.Add(new(name, _GetExpression(PostgreSqlCatalog._String(i[1]) ?? string.Empty), name));
		}
		return rval;
	}


	/// <summary>Reads the definition of a domain by its name.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="qualifiedName">Qualified name, quoted where needed (<see cref="QualifiedName"/>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the domain does not exist.</returns>
	public static async Task<PostgreSqlDomainDefinition?> LoadByNameAsync(ICatalog catalog, string qualifiedName, CancellationToken cancellationToken = default)
	{
		long oid = PostgreSqlCatalog._Long(await ((PostgreSqlCatalog) catalog)._ScalarAsync("SELECT to_regtype(@n)::oid::bigint", cancellationToken,
																							("n", qualifiedName)).ConfigureAwait(false));
		return ((oid == 0) ? null : await LoadAsync(catalog, oid, cancellationToken).ConfigureAwait(false));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of a check constraint as it is written after ADD.</summary>
	/// <param name="check">Check constraint.</param>
	/// <returns>Returns the text, for example <c>CONSTRAINT positive CHECK (VALUE &gt; 0)</c>.</returns>
	private static string _GetCheck(PostgreSqlTypeMember check)
	{
		return (((check.Name.Trim().Length == 0) ? string.Empty : ("CONSTRAINT " + PostgreSqlCatalog._Quote(check.Name.Trim()) + " ")) + "CHECK (" + check.Value.Trim() + ")");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier, 0 for a new domain.</summary>
	public long Oid
	{
		get; private set;
	}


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


	/// <summary>Gets or sets if NULL is not allowed.</summary>
	public bool NotNull
	{
		get; set;
	}


	/// <summary>Gets or sets the check constraints: <see cref="PostgreSqlTypeMember.Name"/> is the name of the constraint, empty for a
	///          generated name, and <see cref="PostgreSqlTypeMember.Value"/> is the expression.</summary>
	public List<PostgreSqlTypeMember> Checks
	{
		get; set;
	} = [];


	/// <summary>Gets or sets the owner, NULL for the current user.</summary>
	public string? Owner
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets the qualified name.</summary>
	public string QualifiedName
	{
		get { return PostgreSqlCatalog._Qualify(Schema, Name.Trim()); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlDomainDefinition Clone()
	{
		PostgreSqlDomainDefinition rval = (PostgreSqlDomainDefinition) MemberwiseClone();
		rval.Checks = Checks.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Checks the definition.</summary>
	/// <param name="original">Definition of the existing domain, NULL for a new domain.</param>
	/// <returns>Returns the first error, NULL if the definition is valid.</returns>
	public string? GetError(PostgreSqlDomainDefinition? original = null)
	{
		if(Name.Trim().Length == 0) { return "postgresql:domain.error.name".LookUp("Enter a name."); }
		if(BaseType.Trim().Length == 0) { return "postgresql:domain.error.basetype".LookUp("Enter the base type."); }
		if((original is not null) && (BaseType.Trim() != original.BaseType)) { return "postgresql:domain.error.changebasetype".LookUp("The base type of a domain cannot be changed."); }

		HashSet<string> names = new(StringComparer.Ordinal);
		foreach(PostgreSqlTypeMember i in Checks)
		{
			if(i.Value.Trim().Length == 0) { return "postgresql:domain.error.expression".LookUp("Enter the expression of each check constraint."); }
			if((i.Name.Trim().Length > 0) && !names.Add(i.Name.Trim())) { return "postgresql:domain.error.duplicate".LookUp("The constraint $name occurs more than once.", ("name", i.Name.Trim())); }
		}
		return null;
	}


	/// <summary>Gets the statements that create the domain or change it.</summary>
	/// <param name="original">Definition of the existing domain, NULL for a new domain.</param>
	/// <returns>Returns the statements; none if nothing has changed.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the definition is not valid.</exception>
	public IReadOnlyList<string> GetStatements(PostgreSqlDomainDefinition? original)
	{
		if(GetError(original) is string error) { throw new InvalidOperationException(error); }

		List<string> rval = [];
		string? def = (string.IsNullOrWhiteSpace(Default) ? null : Default.Trim());
		if(original is null)
		{
			rval.Add("CREATE DOMAIN " + QualifiedName + " AS " + BaseType.Trim() + ((def is null) ? string.Empty : ("\n    DEFAULT " + def)) +
					 (NotNull ? "\n    NOT NULL" : string.Empty) + string.Concat(Checks.Select(m => "\n    " + _GetCheck(m))));
			if(Owner is not null) { rval.Add("ALTER DOMAIN " + QualifiedName + " OWNER TO " + PostgreSqlCatalog._Quote(Owner)); }
			if(Comment is not null) { rval.Add("COMMENT ON DOMAIN " + QualifiedName + " IS " + PostgreSqlCatalog._Literal(Comment)); }
			return rval;
		}

		string name = QualifiedName;
		if(Name.Trim() != original.Name) { rval.Add("ALTER DOMAIN " + original.QualifiedName + " RENAME TO " + PostgreSqlCatalog._Quote(Name.Trim())); }
		if(def != original.Default) { rval.Add("ALTER DOMAIN " + name + ((def is null) ? " DROP DEFAULT" : (" SET DEFAULT " + def))); }
		if(NotNull != original.NotNull) { rval.Add("ALTER DOMAIN " + name + (NotNull ? " SET NOT NULL" : " DROP NOT NULL")); }

		List<string> renames = [], adds = [];
		HashSet<string> kept = [];
		foreach(PostgreSqlTypeMember i in Checks)
		{
			PostgreSqlTypeMember? old = original.Checks.FirstOrDefault(m => m.Name == i.Original);
			if((old is not null) && (i.Value.Trim() == old.Value))
			{
				kept.Add(old.Name);
				if((i.Name.Trim().Length > 0) && (i.Name.Trim() != old.Name))
				{
					renames.Add("ALTER DOMAIN " + name + " RENAME CONSTRAINT " + PostgreSqlCatalog._Quote(old.Name) + " TO " + PostgreSqlCatalog._Quote(i.Name.Trim()));
				}
				continue;
			}
			adds.Add("ALTER DOMAIN " + name + " ADD " + _GetCheck(i));
		}
		rval.AddRange(original.Checks.Where(m => !kept.Contains(m.Name)).Select(m => "ALTER DOMAIN " + name + " DROP CONSTRAINT " + PostgreSqlCatalog._Quote(m.Name)));
		rval.AddRange(renames);
		rval.AddRange(adds);

		if((Owner is not null) && (Owner != original.Owner)) { rval.Add("ALTER DOMAIN " + name + " OWNER TO " + PostgreSqlCatalog._Quote(Owner)); }
		if(Comment != original.Comment) { rval.Add("COMMENT ON DOMAIN " + name + " IS " + ((Comment is null) ? "NULL" : PostgreSqlCatalog._Literal(Comment))); }
		return rval;
	}
}
