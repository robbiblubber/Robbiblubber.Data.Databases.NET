namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class holds the definition of a PostgreSQL function or procedure for the routine editor and creates the statements
///          that create or change it.</summary>
/// <remarks><para>A routine is changed with <c>CREATE OR REPLACE</c>, which keeps its privileges and the objects that depend on
///          it. PostgreSQL does not replace a routine with other parameter types, modes or names, another result type, or without
///          defaults it had; then the routine is dropped and created again (<see cref="IsRecreated"/>): its privileges are granted
///          again by the editor, and the statement fails if other objects depend on it.</para>
///          <para>Routines in C or internal routines and routines with a body in standard SQL (<c>BEGIN ATOMIC</c>) cannot be
///          changed with the editor (<see cref="ReadOnlyReason"/>); aggregates are no routines here.</para></remarks>
public sealed class PostgreSqlRoutineDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Volatility: the result can change within a statement.</summary>
	public const string VOLATILE = "VOLATILE";

	/// <summary>Volatility: the result does not change within a statement.</summary>
	public const string STABLE = "STABLE";

	/// <summary>Volatility: the result depends only on the arguments.</summary>
	public const string IMMUTABLE = "IMMUTABLE";

	/// <summary>Parallel mode: the routine may run in parallel workers.</summary>
	public const string SAFE = "SAFE";

	/// <summary>Parallel mode: the routine may run in parallel queries, but only in the leader.</summary>
	public const string RESTRICTED = "RESTRICTED";

	/// <summary>Parallel mode: the routine prevents parallel queries.</summary>
	public const string UNSAFE = "UNSAFE";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="isProcedure">Determines if the routine is a procedure.</param>
	public PostgreSqlRoutineDefinition(string schema, string name, bool isProcedure = false)
	{
		Schema = schema;
		Name = name;
		IsProcedure = isProcedure;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Splits a list at the commas that are not in parentheses, quotes or dollar quotes.</summary>
	/// <param name="text">Text, for example the defaults of <c>pg_get_expr(proargdefaults, 0)</c>.</param>
	/// <returns>Returns the parts, trimmed.</returns>
	internal static List<string> _SplitList(string text)
	{
		List<string> rval = [];
		int depth = 0, start = 0;
		for(int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if((c == '\'') || (c == '"'))
			{
				int j = i + 1;
				while(j < text.Length)
				{
					if(text[j] == c)
					{
						if((j + 1 < text.Length) && (text[j + 1] == c)) { j += 2; continue; }
						break;
					}
					j++;
				}
				i = j;
			}
			else if((c == '(') || (c == '[')) { depth++; }
			else if((c == ')') || (c == ']')) { depth--; }
			else if((c == ',') && (depth == 0))
			{
				rval.Add(text[start..i].Trim());
				start = i + 1;
			}
		}
		if(text[start..].Trim().Length > 0) { rval.Add(text[start..].Trim()); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a dollar quote tag that does not occur in a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="name">Preferred name of the tag, for example <c>function</c>.</param>
	/// <returns>Returns the tag, for example <c>$function$</c>.</returns>
	private static string _GetTag(string text, string name)
	{
		string rval = "$" + name + "$";
		for(int i = 1; text.Contains(rval, StringComparison.Ordinal); i++) { rval = "$" + name + i.ToString() + "$"; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a function or procedure.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="oid">Object identifier of the routine.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the routine does not exist or is an aggregate or window function.</returns>
	public static async Task<PostgreSqlRoutineDefinition?> LoadAsync(ICatalog catalog, long oid, CancellationToken cancellationToken = default)
	{
		object?[]? row = (await ((PostgreSqlCatalog) catalog)._QueryAsync("SELECT n.nspname::text, p.proname::text, p.prokind::text, l.lanname::text, p.prosrc, p.provolatile::text, " +
																		  "p.proisstrict, p.proparallel::text, p.prosecdef, pg_get_userbyid(p.proowner)::text, " +
																		  "obj_description(p.oid, 'pg_proc'), p.proargnames, p.proargmodes::text[], " +
																		  "ARRAY(SELECT format_type(u.t, NULL) FROM unnest(COALESCE(p.proallargtypes, p.proargtypes::oid[])) " +
																		  "WITH ORDINALITY u(t, o) ORDER BY u.o), pg_get_expr(p.proargdefaults, 0), " +
																		  "CASE WHEN p.prokind <> 'p' THEN pg_get_function_result(p.oid) END, " +
																		  "(to_jsonb(p) ->> 'prosqlbody') IS NOT NULL, p.oid " +
																		  "FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace JOIN pg_language l ON l.oid = p.prolang " +
																		  "WHERE p.oid = @o::oid AND p.prokind IN ('f', 'p')", cancellationToken, ("o", oid)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		PostgreSqlRoutineDefinition rval = new(PostgreSqlCatalog._String(row[0])!, PostgreSqlCatalog._String(row[1])!, (PostgreSqlCatalog._String(row[2]) == "p"))
		{
			Oid = PostgreSqlCatalog._Long(row[17]),
			Language = (PostgreSqlCatalog._String(row[3]) ?? "sql"),
			Body = (PostgreSqlCatalog._String(row[4]) ?? string.Empty),
			Volatility = (PostgreSqlCatalog._String(row[5]) switch { "i" => IMMUTABLE, "s" => STABLE, _ => VOLATILE }),
			IsStrict = PostgreSqlCatalog._Bool(row[6]),
			Parallel = (PostgreSqlCatalog._String(row[7]) switch { "s" => SAFE, "r" => RESTRICTED, _ => UNSAFE }),
			SecurityDefiner = PostgreSqlCatalog._Bool(row[8]),
			Owner = PostgreSqlCatalog._String(row[9]),
			Comment = PostgreSqlCatalog._String(row[10])
		};

		IReadOnlyList<string> names = PostgreSqlCatalog._Strings(row[11]), modes = PostgreSqlCatalog._Strings(row[12]), types = PostgreSqlCatalog._Strings(row[13]);
		for(int i = 0; i < types.Count; i++)
		{
			string mode = ((i < modes.Count) ? modes[i] : "i");
			if(mode == "t") { continue; }
			rval.Parameters.Add(new((i < names.Count) ? names[i] : string.Empty, types[i],
									mode switch { "o" => PostgreSqlRoutineParameter.OUT, "b" => PostgreSqlRoutineParameter.INOUT, "v" => PostgreSqlRoutineParameter.VARIADIC,
												  _ => PostgreSqlRoutineParameter.IN }));
		}
		if(PostgreSqlCatalog._String(row[14]) is string defaults)
		{
			List<string> values = _SplitList(defaults);
			List<PostgreSqlRoutineParameter> inputs = rval.Parameters.Where(m => m.IsInput).ToList();
			for(int i = 0; i < values.Count; i++) { inputs[inputs.Count - values.Count + i].Default = values[i]; }
		}
		rval.ReturnType = (rval.IsProcedure ? null : PostgreSqlCatalog._String(row[15]));

		if(rval.Language is "c" or "internal")
		{
			rval.ReadOnlyReason = "postgresql:routine.readonly.c".LookUp("Routines in C and internal routines cannot be changed with the editor.");
		}
		else if(PostgreSqlCatalog._Bool(row[16]))
		{
			rval.ReadOnlyReason = "postgresql:routine.readonly.atomic".LookUp("Routines with a body in standard SQL (BEGIN ATOMIC or RETURN) are changed in the SQL window.");
		}
		return rval;
	}


	/// <summary>Reads the definition of a function or procedure by its signature.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="signature">Signature: the qualified name and the types of the input parameters (<see cref="Signature"/>).</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the routine does not exist.</returns>
	public static async Task<PostgreSqlRoutineDefinition?> LoadBySignatureAsync(ICatalog catalog, string signature, CancellationToken cancellationToken = default)
	{
		long oid = PostgreSqlCatalog._Long(await ((PostgreSqlCatalog) catalog)._ScalarAsync("SELECT to_regprocedure(@s)::oid::bigint", cancellationToken,
																							("s", signature)).ConfigureAwait(false));
		return ((oid == 0) ? null : await LoadAsync(catalog, oid, cancellationToken).ConfigureAwait(false));
	}


	/// <summary>Gets the procedural languages of the database.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names, sorted; without <c>c</c> and <c>internal</c>.</returns>
	public static async Task<IReadOnlyList<string>> GetLanguagesAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		return (await ((PostgreSqlCatalog) catalog)._QueryAsync("SELECT lanname::text FROM pg_language WHERE lanname NOT IN ('c', 'internal') ORDER BY 1", cancellationToken)
												   .ConfigureAwait(false)).Select(m => PostgreSqlCatalog._String(m[0])!).ToList();
	}


	/// <summary>Gets the names of the data types for parameters and results: the common built-in types and the types of the user
	///          schemas, qualified.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names: built-in types first, then the user types, sorted.</returns>
	public static async Task<IReadOnlyList<string>> GetTypeNamesAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		List<string> rval = ["integer", "bigint", "smallint", "numeric", "real", "double precision", "boolean", "text", "character varying", "character", "date",
							 "timestamp without time zone", "timestamp with time zone", "time without time zone", "interval", "uuid", "json", "jsonb", "bytea", "void",
							 "trigger", "event_trigger", "record"];
		rval.AddRange((await ((PostgreSqlCatalog) catalog)._QueryAsync("SELECT format_type(t.oid, NULL) FROM pg_type t JOIN pg_namespace n ON n.oid = t.typnamespace " +
																	   "WHERE n.nspname NOT IN ('pg_catalog', 'information_schema') AND n.nspname !~ '^pg_toast' " +
																	   "AND t.typtype IN ('b', 'c', 'd', 'e', 'r', 'm') AND t.typelem = 0 AND (t.typrelid = 0 OR " +
																	   "(SELECT c.relkind FROM pg_class c WHERE c.oid = t.typrelid) = 'c') ORDER BY 1", cancellationToken)
													   .ConfigureAwait(false)).Select(m => PostgreSqlCatalog._String(m[0])!));
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the keyword: <c>FUNCTION</c> or <c>PROCEDURE</c>.</summary>
	private string _Keyword
	{
		get { return (IsProcedure ? "PROCEDURE" : "FUNCTION"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the CREATE statement.</summary>
	/// <param name="replace">Determines if the statement is <c>CREATE OR REPLACE</c>.</param>
	/// <returns>Returns the statement.</returns>
	private string _GetCreate(bool replace)
	{
		StringBuilder rval = new(replace ? "CREATE OR REPLACE " : "CREATE ");
		rval.Append(_Keyword).Append(' ').Append(QualifiedName).Append('(').Append(string.Join(", ", Parameters.Select(m => m.GetSql()))).Append(')');
		if(!IsProcedure) { rval.Append("\n    RETURNS ").Append(ReturnType?.Trim()); }
		rval.Append("\n    LANGUAGE ").Append(PostgreSqlCatalog._Quote(Language.Trim()));

		List<string> options = [];
		if(!IsProcedure)
		{
			if(Volatility != VOLATILE) { options.Add(Volatility); }
			if(IsStrict) { options.Add("STRICT"); }
			if(Parallel != UNSAFE) { options.Add("PARALLEL " + Parallel); }
		}
		if(SecurityDefiner) { options.Add("SECURITY DEFINER"); }
		if(options.Count > 0) { rval.Append("\n    ").Append(string.Join(" ", options)); }

		string body = Body.ReplaceLineEndings("\n").Trim('\n');
		string tag = _GetTag(body, (IsProcedure ? "procedure" : "function"));
		rval.Append("\nAS ").Append(tag).Append('\n').Append(body).Append('\n').Append(tag);
		return rval.ToString();
	}


	/// <summary>Gets the statements that create the routine or change it, without checks.</summary>
	/// <param name="original">Definition of the existing routine, NULL for a new routine.</param>
	/// <returns>Returns the statements.</returns>
	private List<string> _GetStatements(PostgreSqlRoutineDefinition? original)
	{
		List<string> rval = [];
		bool create = ((original is null) || IsRecreated(original));

		if(create)
		{
			if(original is not null) { rval.Add("DROP " + _Keyword + " " + original.Signature); }
			rval.Add(_GetCreate(false));
			if(Owner is not null) { rval.Add("ALTER " + _Keyword + " " + Signature + " OWNER TO " + PostgreSqlCatalog._Quote(Owner)); }
			if(Comment is not null) { rval.Add("COMMENT ON " + _Keyword + " " + Signature + " IS " + PostgreSqlCatalog._Literal(Comment)); }
			return rval;
		}

		if(Name.Trim() != original!.Name) { rval.Add("ALTER " + _Keyword + " " + original.Signature + " RENAME TO " + PostgreSqlCatalog._Quote(Name.Trim())); }
		if(_GetCreate(true) != _WithName(original)._GetCreate(true)) { rval.Add(_GetCreate(true)); }
		if((Owner is not null) && (Owner != original.Owner)) { rval.Add("ALTER " + _Keyword + " " + Signature + " OWNER TO " + PostgreSqlCatalog._Quote(Owner)); }
		if(Comment != original.Comment) { rval.Add("COMMENT ON " + _Keyword + " " + Signature + " IS " + ((Comment is null) ? "NULL" : PostgreSqlCatalog._Literal(Comment))); }
		return rval;
	}


	/// <summary>Gets a copy of a definition with the name of this definition.</summary>
	/// <param name="definition">Definition.</param>
	/// <returns>Returns the copy.</returns>
	private PostgreSqlRoutineDefinition _WithName(PostgreSqlRoutineDefinition definition)
	{
		PostgreSqlRoutineDefinition rval = definition.Clone();
		rval.Name = Name.Trim();
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier, 0 for a new routine.</summary>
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


	/// <summary>Gets if the routine is a procedure.</summary>
	public bool IsProcedure
	{
		get;
	}


	/// <summary>Gets the parameters.</summary>
	public List<PostgreSqlRoutineParameter> Parameters
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the result type of a function, for example <c>integer</c>, <c>SETOF text</c> or <c>TABLE(id integer, name
	///          text)</c>; NULL for procedures.</summary>
	public string? ReturnType
	{
		get; set;
	}


	/// <summary>Gets or sets the language, for example <c>plpgsql</c> or <c>sql</c>.</summary>
	public string Language
	{
		get; set;
	} = "plpgsql";


	/// <summary>Gets or sets the body: the source code between the dollar quotes.</summary>
	public string Body
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the volatility of a function: <see cref="VOLATILE"/>, <see cref="STABLE"/> or
	///          <see cref="IMMUTABLE"/>.</summary>
	public string Volatility
	{
		get; set;
	} = VOLATILE;


	/// <summary>Gets or sets if a function returns NULL without being called when an argument is NULL (<c>STRICT</c>).</summary>
	public bool IsStrict
	{
		get; set;
	}


	/// <summary>Gets or sets the parallel mode of a function: <see cref="SAFE"/>, <see cref="RESTRICTED"/> or
	///          <see cref="UNSAFE"/>.</summary>
	public string Parallel
	{
		get; set;
	} = UNSAFE;


	/// <summary>Gets or sets if the routine runs with the privileges of its owner (<c>SECURITY DEFINER</c>).</summary>
	public bool SecurityDefiner
	{
		get; set;
	}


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


	/// <summary>Gets why the routine cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name.</summary>
	public string QualifiedName
	{
		get { return PostgreSqlCatalog._Qualify(Schema, Name.Trim()); }
	}


	/// <summary>Gets the signature as it is written in DROP, ALTER, COMMENT and GRANT: the qualified name and the types of the
	///          input parameters, for example <c>public.add(integer, integer)</c>.</summary>
	public string Signature
	{
		get { return (QualifiedName + "(" + string.Join(", ", Parameters.Where(m => m.IsInput).Select(m => ((m.Mode == PostgreSqlRoutineParameter.VARIADIC) ? "VARIADIC " : string.Empty) + m.Type.Trim())) + ")"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlRoutineDefinition Clone()
	{
		PostgreSqlRoutineDefinition rval = (PostgreSqlRoutineDefinition) MemberwiseClone();
		rval.Parameters = Parameters.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Determines if the routine has to be dropped and created again, because <c>CREATE OR REPLACE</c> cannot change it.</summary>
	/// <param name="original">Definition of the existing routine.</param>
	/// <returns>Returns TRUE if the parameters (types, modes, names, removed defaults) or the result type change, otherwise returns
	///          FALSE.</returns>
	public bool IsRecreated(PostgreSqlRoutineDefinition original)
	{
		ArgumentNullException.ThrowIfNull(original);

		if(Parameters.Count != original.Parameters.Count) { return true; }
		for(int i = 0; i < Parameters.Count; i++)
		{
			PostgreSqlRoutineParameter a = Parameters[i], b = original.Parameters[i];
			if((a.Mode != b.Mode) || (a.Type.Trim() != b.Type) || (a.Name.Trim() != b.Name)) { return true; }
			if(string.IsNullOrWhiteSpace(a.Default) && (b.Default is not null)) { return true; }
		}
		return (!IsProcedure) && (ReturnType?.Trim() != original.ReturnType);
	}


	/// <summary>Checks the definition.</summary>
	/// <param name="original">Definition of the existing routine, NULL for a new routine.</param>
	/// <returns>Returns the first error, NULL if the definition is valid.</returns>
	public string? GetError(PostgreSqlRoutineDefinition? original = null)
	{
		if(Name.Trim().Length == 0) { return "postgresql:routine.error.name".LookUp("Enter a name."); }
		if(Language.Trim().Length == 0) { return "postgresql:routine.error.language".LookUp("Enter the language."); }
		if((!IsProcedure) && string.IsNullOrWhiteSpace(ReturnType)) { return "postgresql:routine.error.returns".LookUp("Enter the result type."); }
		if(Body.Trim().Length == 0) { return "postgresql:routine.error.body".LookUp("Enter the body."); }

		HashSet<string> names = new(StringComparer.Ordinal);
		bool defaults = false, variadic = false;
		foreach(PostgreSqlRoutineParameter i in Parameters)
		{
			string name = i.Name.Trim();
			if(i.Type.Trim().Length == 0) { return "postgresql:routine.error.type".LookUp("Enter the type of each parameter."); }
			if((name.Length > 0) && !names.Add(name)) { return "postgresql:routine.error.duplicate".LookUp("The parameter $name occurs more than once.", ("name", name)); }
			if(i.Mode is not (PostgreSqlRoutineParameter.IN or PostgreSqlRoutineParameter.OUT or PostgreSqlRoutineParameter.INOUT or PostgreSqlRoutineParameter.VARIADIC))
			{
				return "postgresql:routine.error.mode".LookUp("The mode of a parameter must be IN, OUT, INOUT or VARIADIC.");
			}
			if(!i.IsInput)
			{
				if(!string.IsNullOrWhiteSpace(i.Default)) { return "postgresql:routine.error.outdefault".LookUp("Output parameters have no default."); }
				continue;
			}
			if(variadic) { return "postgresql:routine.error.variadic".LookUp("The VARIADIC parameter must be the last input parameter."); }
			variadic = (i.Mode == PostgreSqlRoutineParameter.VARIADIC);
			if(!string.IsNullOrWhiteSpace(i.Default)) { defaults = true; }
			else if(defaults) { return "postgresql:routine.error.defaults".LookUp("Input parameters after a parameter with a default need a default too."); }
		}
		return null;
	}


	/// <summary>Gets the statements that create the routine or change it.</summary>
	/// <param name="original">Definition of the existing routine, NULL for a new routine.</param>
	/// <returns>Returns the statements; none if nothing has changed.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the definition is not valid or the routine cannot be changed.</exception>
	public IReadOnlyList<string> GetStatements(PostgreSqlRoutineDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { throw new InvalidOperationException(reason); }
		if(GetError(original) is string error) { throw new InvalidOperationException(error); }

		return _GetStatements(original);
	}
}
