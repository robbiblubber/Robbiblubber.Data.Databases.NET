namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class holds the definition of a PostgreSQL composite or enum type for the type editor and creates the statements
///          that create or change it.</summary>
/// <remarks><para>Attributes of a composite type are added at the end, changed, renamed and dropped with <c>ALTER TYPE</c>; their
///          order cannot change. Values of an enum are added and renamed; they cannot be removed or reordered.</para>
///          <para>Base, range and multirange types cannot be changed with the editor (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed class PostgreSqlTypeDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Category: composite type.</summary>
	public const string COMPOSITE = "COMPOSITE";

	/// <summary>Category: enum.</summary>
	public const string ENUM = "ENUM";

	/// <summary>Category: base, range or multirange type, which is read-only.</summary>
	public const string OTHER = "OTHER";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="category">Category: <see cref="COMPOSITE"/> or <see cref="ENUM"/>.</param>
	public PostgreSqlTypeDefinition(string schema, string name, string category = COMPOSITE)
	{
		Schema = schema;
		Name = name;
		Category = category;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a type.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="oid">Object identifier of the type.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the type does not exist or is a domain.</returns>
	public static async Task<PostgreSqlTypeDefinition?> LoadAsync(ICatalog catalog, long oid, CancellationToken cancellationToken = default)
	{
		PostgreSqlCatalog cat = (PostgreSqlCatalog) catalog;
		object?[]? row = (await cat._QueryAsync("SELECT n.nspname::text, t.typname::text, t.typtype::text, pg_get_userbyid(t.typowner)::text, " +
												"obj_description(t.oid, 'pg_type'), t.typrelid::bigint, t.oid::bigint FROM pg_type t " +
												"JOIN pg_namespace n ON n.oid = t.typnamespace WHERE t.oid = @o::oid AND t.typtype <> 'd'", cancellationToken,
												("o", oid)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		string type = (PostgreSqlCatalog._String(row[2]) ?? string.Empty);
		PostgreSqlTypeDefinition rval = new(PostgreSqlCatalog._String(row[0])!, PostgreSqlCatalog._String(row[1])!, type switch { "c" => COMPOSITE, "e" => ENUM, _ => OTHER })
		{
			Oid = PostgreSqlCatalog._Long(row[6]),
			Owner = PostgreSqlCatalog._String(row[3]),
			Comment = PostgreSqlCatalog._String(row[4])
		};

		if(rval.Category == COMPOSITE)
		{
			foreach(object?[] i in await cat._QueryAsync("SELECT attname::text, format_type(atttypid, atttypmod) FROM pg_attribute " +
														 "WHERE attrelid = @r::oid AND attnum > 0 AND NOT attisdropped ORDER BY attnum", cancellationToken,
														 ("r", PostgreSqlCatalog._Long(row[5]))).ConfigureAwait(false))
			{
				string name = PostgreSqlCatalog._String(i[0])!;
				rval.Members.Add(new(name, (PostgreSqlCatalog._String(i[1]) ?? string.Empty), name));
			}
		}
		else if(rval.Category == ENUM)
		{
			foreach(object?[] i in await cat._QueryAsync("SELECT enumlabel::text FROM pg_enum WHERE enumtypid = @o::oid ORDER BY enumsortorder", cancellationToken,
														 ("o", oid)).ConfigureAwait(false))
			{
				string label = PostgreSqlCatalog._String(i[0])!;
				rval.Members.Add(new(label, string.Empty, label));
			}
		}
		else { rval.ReadOnlyReason = "postgresql:type.readonly".LookUp("Base, range and multirange types are changed in the SQL window."); }
		return rval;
	}


	/// <summary>Reads the definition of a type by its name.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="qualifiedName">Qualified name, quoted where needed (<see cref="QualifiedName"/>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the type does not exist.</returns>
	public static async Task<PostgreSqlTypeDefinition?> LoadByNameAsync(ICatalog catalog, string qualifiedName, CancellationToken cancellationToken = default)
	{
		long oid = PostgreSqlCatalog._Long(await ((PostgreSqlCatalog) catalog)._ScalarAsync("SELECT to_regtype(@n)::oid::bigint", cancellationToken,
																							("n", qualifiedName)).ConfigureAwait(false));
		return ((oid == 0) ? null : await LoadAsync(catalog, oid, cancellationToken).ConfigureAwait(false));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statements that change the attributes of a composite type.</summary>
	/// <param name="original">Definition of the existing type.</param>
	/// <param name="name">Qualified name of the type after it has been renamed.</param>
	/// <returns>Returns the statements.</returns>
	private IEnumerable<string> _GetAttributeStatements(PostgreSqlTypeDefinition original, string name)
	{
		HashSet<string> kept = new(Members.Where(m => m.Original is not null).Select(m => m.Original!), StringComparer.Ordinal);
		foreach(PostgreSqlTypeMember i in original.Members.Where(m => !kept.Contains(m.Name)))
		{
			yield return "ALTER TYPE " + name + " DROP ATTRIBUTE " + PostgreSqlCatalog._Quote(i.Name);
		}
		foreach(PostgreSqlTypeMember i in Members)
		{
			string attribute = PostgreSqlCatalog._Quote(i.Name.Trim());
			if(i.Original is null)
			{
				yield return "ALTER TYPE " + name + " ADD ATTRIBUTE " + attribute + " " + i.Value.Trim();
				continue;
			}

			PostgreSqlTypeMember old = original.Members.First(m => m.Name == i.Original);
			if(i.Name.Trim() != old.Name) { yield return "ALTER TYPE " + name + " RENAME ATTRIBUTE " + PostgreSqlCatalog._Quote(old.Name) + " TO " + attribute; }
			if(i.Value.Trim() != old.Value) { yield return "ALTER TYPE " + name + " ALTER ATTRIBUTE " + attribute + " TYPE " + i.Value.Trim(); }
		}
	}


	/// <summary>Gets the statements that change the values of an enum.</summary>
	/// <param name="original">Definition of the existing type.</param>
	/// <param name="name">Qualified name of the type after it has been renamed.</param>
	/// <returns>Returns the statements.</returns>
	private IEnumerable<string> _GetValueStatements(PostgreSqlTypeDefinition original, string name)
	{
		foreach(PostgreSqlTypeMember i in Members.Where(m => (m.Original is not null) && (m.Name != m.Original)))
		{
			yield return "ALTER TYPE " + name + " RENAME VALUE " + PostgreSqlCatalog._Literal(i.Original!) + " TO " + PostgreSqlCatalog._Literal(i.Name);
		}
		for(int i = 0; i < Members.Count; i++)
		{
			if(Members[i].Original is not null) { continue; }

			string position = string.Empty;
			if(i > 0) { position = " AFTER " + PostgreSqlCatalog._Literal(Members[i - 1].Name); }
			else if(Members.FirstOrDefault(m => m.Original is not null) is PostgreSqlTypeMember first) { position = " BEFORE " + PostgreSqlCatalog._Literal(first.Name); }
			yield return "ALTER TYPE " + name + " ADD VALUE " + PostgreSqlCatalog._Literal(Members[i].Name) + position;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier, 0 for a new type.</summary>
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


	/// <summary>Gets or sets the category: <see cref="COMPOSITE"/>, <see cref="ENUM"/> or <see cref="OTHER"/>.</summary>
	public string Category
	{
		get; set;
	}


	/// <summary>Gets or sets the attributes of a composite type or the values of an enum, in their order.</summary>
	public List<PostgreSqlTypeMember> Members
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


	/// <summary>Gets why the type cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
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
	public PostgreSqlTypeDefinition Clone()
	{
		PostgreSqlTypeDefinition rval = (PostgreSqlTypeDefinition) MemberwiseClone();
		rval.Members = Members.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Checks the definition.</summary>
	/// <param name="original">Definition of the existing type, NULL for a new type.</param>
	/// <returns>Returns the first error, NULL if the definition is valid.</returns>
	public string? GetError(PostgreSqlTypeDefinition? original = null)
	{
		if(Name.Trim().Length == 0) { return "postgresql:type.error.name".LookUp("Enter a name."); }
		if(Category is not (COMPOSITE or ENUM)) { return "postgresql:type.error.category".LookUp("Only composite types and enums can be created with the editor."); }
		if((original is not null) && (original.Category != Category)) { return "postgresql:type.error.changecategory".LookUp("The kind of a type cannot be changed."); }

		HashSet<string> names = new(StringComparer.Ordinal);
		foreach(PostgreSqlTypeMember i in Members)
		{
			string name = ((Category == ENUM) ? i.Name : i.Name.Trim());
			if(name.Length == 0)
			{
				return ((Category == ENUM) ? "postgresql:type.error.value".LookUp("Enter each value.") : "postgresql:type.error.attributename".LookUp("Enter the name of each attribute."));
			}
			if(!names.Add(name)) { return "postgresql:type.error.duplicate".LookUp("$name occurs more than once.", ("name", name)); }
			if((Category == ENUM) && (Encoding.UTF8.GetByteCount(name) > 63)) { return "postgresql:type.error.length".LookUp("A value can have at most 63 bytes."); }
			if((Category == COMPOSITE) && (i.Value.Trim().Length == 0)) { return "postgresql:type.error.attributetype".LookUp("Enter the type of each attribute."); }
		}
		if(original is null) { return null; }

		List<string> kept = Members.Where(m => m.Original is not null).Select(m => m.Original!).ToList();
		List<string> before = original.Members.Select(m => m.Name).Where(kept.Contains).ToList();
		if(!kept.SequenceEqual(before)) { return "postgresql:type.error.order".LookUp("The order of the existing attributes or values cannot be changed."); }
		if(Category == ENUM)
		{
			if(kept.Count != original.Members.Count) { return "postgresql:type.error.removevalue".LookUp("Values of an enum cannot be removed."); }
		}
		else
		{
			int n = Members.FindIndex(m => m.Original is null);
			if((n >= 0) && Members.Skip(n).Any(m => m.Original is not null)) { return "postgresql:type.error.append".LookUp("New attributes are added after the existing ones."); }
		}
		return null;
	}


	/// <summary>Gets the statements that create the type or change it.</summary>
	/// <param name="original">Definition of the existing type, NULL for a new type.</param>
	/// <returns>Returns the statements; none if nothing has changed.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the definition is not valid or the type cannot be changed.</exception>
	public IReadOnlyList<string> GetStatements(PostgreSqlTypeDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { throw new InvalidOperationException(reason); }
		if(GetError(original) is string error) { throw new InvalidOperationException(error); }

		List<string> rval = [];
		if(original is null)
		{
			rval.Add((Category == ENUM) ? ("CREATE TYPE " + QualifiedName + " AS ENUM (" + string.Join(", ", Members.Select(m => PostgreSqlCatalog._Literal(m.Name))) + ")")
										: ("CREATE TYPE " + QualifiedName + " AS (" + string.Concat(Members.Select((m, i) => ((i == 0) ? "\n    " : ",\n    ") +
																												PostgreSqlCatalog._Quote(m.Name.Trim()) + " " + m.Value.Trim())) +
										   ((Members.Count == 0) ? ")" : "\n)")));
			if(Owner is not null) { rval.Add("ALTER TYPE " + QualifiedName + " OWNER TO " + PostgreSqlCatalog._Quote(Owner)); }
			if(Comment is not null) { rval.Add("COMMENT ON TYPE " + QualifiedName + " IS " + PostgreSqlCatalog._Literal(Comment)); }
			return rval;
		}

		if(Name.Trim() != original.Name) { rval.Add("ALTER TYPE " + original.QualifiedName + " RENAME TO " + PostgreSqlCatalog._Quote(Name.Trim())); }
		rval.AddRange((Category == ENUM) ? _GetValueStatements(original, QualifiedName) : _GetAttributeStatements(original, QualifiedName));
		if((Owner is not null) && (Owner != original.Owner)) { rval.Add("ALTER TYPE " + QualifiedName + " OWNER TO " + PostgreSqlCatalog._Quote(Owner)); }
		if(Comment != original.Comment) { rval.Add("COMMENT ON TYPE " + QualifiedName + " IS " + ((Comment is null) ? "NULL" : PostgreSqlCatalog._Literal(Comment))); }
		return rval;
	}
}
