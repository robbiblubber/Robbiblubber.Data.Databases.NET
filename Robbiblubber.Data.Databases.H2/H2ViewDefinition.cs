namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class describes an H2 view, for the view editor: name, column names, query and comment.</summary>
/// <remarks><para>A view is renamed with <c>ALTER VIEW … RENAME TO</c> and changed with <c>CREATE OR REPLACE VIEW</c>.</para>
///          <para>H2 keeps the query in its own form, with quoted names; a view read from the database has the column names it
///          reports. Without column names, the view has the names of the query.</para></remarks>
public sealed class H2ViewDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public H2ViewDefinition(string schema, string name)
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


	/// <summary>Gets the column names, unquoted; empty for the names of the query.</summary>
	public List<string> Columns
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets the query.</summary>
	public string Query
	{
		get; set;
	} = string.Empty;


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

	/// <summary>Reads the definition of a view.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the view does not exist.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is not the catalog of an H2 connection.</exception>
	public static async Task<H2ViewDefinition?> LoadAsync(ICatalog catalog, string schema, string name, CancellationToken cancellationToken = default)
	{
		H2Catalog c = _H2Sql._Catalog(catalog);
		string where = "TABLE_SCHEMA = " + H2Catalog._Literal(schema) + " AND TABLE_NAME = " + H2Catalog._Literal(name);

		List<_H2Row> views = await c._QueryAsync("SELECT V.VIEW_DEFINITION, T.REMARKS FROM INFORMATION_SCHEMA.VIEWS V JOIN INFORMATION_SCHEMA.TABLES T " +
												 "ON T.TABLE_SCHEMA = V.TABLE_SCHEMA AND T.TABLE_NAME = V.TABLE_NAME WHERE V.TABLE_SCHEMA = " + H2Catalog._Literal(schema) +
												 " AND V.TABLE_NAME = " + H2Catalog._Literal(name),
												 cancellationToken).ConfigureAwait(false);
		if(views.Count == 0) { return null; }

		List<_H2Row> columns = await c._QueryAsync("SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE " + where + " ORDER BY ORDINAL_POSITION", cancellationToken)
									  .ConfigureAwait(false);
		H2ViewDefinition rval = new(schema, name) { Query = (views[0]._Text("VIEW_DEFINITION") ?? string.Empty), Comment = views[0]._Text("REMARKS") };
		rval.Columns.AddRange(columns.Select(m => m._Text("COLUMN_NAME")).OfType<string>());
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement that creates or replaces the view.</summary>
	/// <param name="replace">Determines if the view is replaced.</param>
	/// <returns>Returns the statement.</returns>
	private string _GetCreateStatement(bool replace)
	{
		string columns = ((Columns.Count == 0) ? string.Empty : ("(" + H2TableConstraint._Join(Columns.Select(m => m.Trim())) + ")"));
		return ("CREATE " + (replace ? "OR REPLACE " : string.Empty) + "VIEW " + QualifiedName + columns + " AS" + Environment.NewLine + Query.Trim().TrimEnd(';'));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public H2ViewDefinition Clone()
	{
		H2ViewDefinition rval = (H2ViewDefinition) MemberwiseClone();
		rval.Columns = Columns.ToList();
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError()
	{
		if(string.IsNullOrWhiteSpace(Name)) { return _H2Sql._Error("view", "name", "The view needs a name."); }
		if(string.IsNullOrWhiteSpace(Query)) { return _H2Sql._Error("view", "query", "The view needs a query."); }
		if(Columns.Any(string.IsNullOrWhiteSpace)) { return _H2Sql._Error("view", "column", "A column name is empty."); }
		if(Columns.GroupBy(m => m.Trim()).FirstOrDefault(m => m.Count() > 1) is IGrouping<string, string> twice)
		{
			return _H2Sql._Error("view", "duplicate", "There are two columns $name.", twice.Key);
		}
		return null;
	}


	/// <summary>Gets the statements that create the view or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new view.</param>
	/// <returns>Returns the statements; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(H2ViewDefinition? original)
	{
		List<string> rval = [];
		if(original is null)
		{
			rval.Add(_GetCreateStatement(false));
		}
		else
		{
			if(Name.Trim() != original.Name) { rval.Add("ALTER VIEW " + original.QualifiedName + " RENAME TO " + _H2Sql._Quote(Name.Trim())); }
			if((!_H2Sql._Same(Query, original.Query)) || (!Columns.Select(m => m.Trim()).SequenceEqual(original.Columns))) { rval.Add(_GetCreateStatement(true)); }
		}
		if(Comment != original?.Comment) { rval.Add("COMMENT ON VIEW " + QualifiedName + " IS " + _H2Sql._Literal(Comment)); }
		return rval;
	}
}
