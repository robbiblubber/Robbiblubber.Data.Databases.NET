namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class describes an H2 user-defined function or procedure (<c>CREATE ALIAS</c>), for the routine editor.</summary>
/// <remarks><para>The routine is either a static Java method on the class path of the host (<see cref="JavaMethod"/>, for example
///          <c>java.lang.Math.floorMod</c>) or Java source that H2 compiles (<see cref="Source"/>). Whether it is a function or a
///          procedure follows from the Java code: methods without a result are procedures.</para>
///          <para>H2 cannot change or rename an alias: any change but the comment drops it and creates it again. Aggregates are
///          read-only (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed class H2RoutineDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public H2RoutineDefinition(string schema, string name)
	{
		Schema = schema;
		Name = name;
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


	/// <summary>Gets or sets the Java method, NULL if <see cref="Source"/> is used.</summary>
	public string? JavaMethod
	{
		get; set;
	}


	/// <summary>Gets or sets the Java source, NULL if <see cref="JavaMethod"/> is used.</summary>
	public string? Source
	{
		get; set;
	}


	/// <summary>Gets or sets if the routine always returns the same result for the same arguments.</summary>
	public bool IsDeterministic
	{
		get; set;
	}


	/// <summary>Gets if the routine is a procedure, as H2 reports it; FALSE for a new routine.</summary>
	public bool IsProcedure
	{
		get; private set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets why the routine cannot be changed, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name, quoted where needed.</summary>
	public string QualifiedName
	{
		get { return _H2Sql._Qualify(Schema, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a routine.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the routine does not exist.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is not the catalog of an H2 connection.</exception>
	public static async Task<H2RoutineDefinition?> LoadAsync(ICatalog catalog, string schema, string name, CancellationToken cancellationToken = default)
	{
		List<_H2Row> rows = await _H2Sql._Catalog(catalog)._QueryAsync("SELECT ROUTINE_TYPE, EXTERNAL_NAME, ROUTINE_DEFINITION, IS_DETERMINISTIC, REMARKS " +
																		"FROM INFORMATION_SCHEMA.ROUTINES WHERE ROUTINE_SCHEMA = " + H2Catalog._Literal(schema) +
																		" AND ROUTINE_NAME = " + H2Catalog._Literal(name), cancellationToken).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		_H2Row r = rows[0];
		string type = (r._Text("ROUTINE_TYPE") ?? string.Empty);
		string? method = r._Text("EXTERNAL_NAME");
		return new H2RoutineDefinition(schema, name)
		{
			JavaMethod = method,
			Source = ((method is null) ? r._Text("ROUTINE_DEFINITION") : null),
			IsDeterministic = (r._Text("IS_DETERMINISTIC") == "YES"),
			IsProcedure = (type == "PROCEDURE"),
			Comment = r._Text("REMARKS"),
			ReadOnlyReason = ((type == "AGGREGATE") ? _H2Sql._Error("routine", "aggregate", "The aggregate $name cannot be changed here.", name) : null)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public H2RoutineDefinition Clone()
	{
		return (H2RoutineDefinition) MemberwiseClone();
	}


	/// <summary>Gets the statement that creates the routine.</summary>
	/// <returns>Returns the statement.</returns>
	public string GetCreateStatement()
	{
		return ("CREATE ALIAS " + QualifiedName + (IsDeterministic ? " DETERMINISTIC" : string.Empty) +
				(string.IsNullOrWhiteSpace(JavaMethod) ? (" AS " + H2Catalog._Literal(Source ?? string.Empty)) : (" FOR " + H2Catalog._Literal(JavaMethod.Trim()))));
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new routine.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(H2RoutineDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(string.IsNullOrWhiteSpace(Name)) { return _H2Sql._Error("routine", "name", "The routine needs a name."); }
		if(string.IsNullOrWhiteSpace(JavaMethod) && string.IsNullOrWhiteSpace(Source)) { return _H2Sql._Error("routine", "code", "The routine needs a Java method or Java source."); }
		if((!string.IsNullOrWhiteSpace(JavaMethod)) && (!string.IsNullOrWhiteSpace(Source))) { return _H2Sql._Error("routine", "both", "Enter either a Java method or Java source, not both."); }
		if((!string.IsNullOrWhiteSpace(JavaMethod)) && (!JavaMethod.Trim().Contains('.')))
		{
			return _H2Sql._Error("routine", "method", "The Java method needs its class, for example java.lang.Math.cbrt.");
		}
		return null;
	}


	/// <summary>Gets the statements that create the routine or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new routine.</param>
	/// <returns>Returns the statements; empty if nothing changes.</returns>
	/// <remarks>If anything but the comment changes, the alias is dropped and created again.</remarks>
	public IReadOnlyList<string> GetStatements(H2RoutineDefinition? original)
	{
		List<string> rval = [];
		bool recreate = ((original is null) || (GetCreateStatement() != original.GetCreateStatement()));
		if(recreate)
		{
			if(original is not null) { rval.Add("DROP ALIAS " + original.QualifiedName); }
			rval.Add(GetCreateStatement());
		}
		if((recreate && (Comment is not null)) || ((!recreate) && (Comment != original!.Comment)))
		{
			rval.Add("COMMENT ON ALIAS " + QualifiedName + " IS " + _H2Sql._Literal(Comment));
		}
		return rval;
	}
}
