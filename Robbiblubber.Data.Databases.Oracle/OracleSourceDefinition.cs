namespace Robbiblubber.Data.Databases.Oracle;

using System.Text.RegularExpressions;



/// <summary>This class describes the source of an Oracle PL/SQL unit (function, procedure, package or type), for the source
///          editor.</summary>
/// <remarks><para>The source is edited as <c>CREATE OR REPLACE</c> statement with the qualified name; packages and types have
///          a second statement for their body. The statements must create the unit itself: PL/SQL units cannot be renamed. For a
///          new unit (<see cref="IsNew"/>) the name is taken from the statement, the schema must stay.</para>
///          <para>If only the specification of a package or type changes, its body is compiled again
///          (<c>ALTER … COMPILE BODY</c>), so errors are reported at once. An empty body drops the body.</para>
///          <para>Oracle creates units with compilation errors; the catalog then throws an
///          <see cref="OracleCompilationException"/>. Wrapped units can only be viewed.</para></remarks>
public sealed class OracleSourceDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constants                                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of a terminating line with a slash, as SQL*Plus writes it.</summary>
	private static readonly Regex _Slash = new("(\\r?\\n)\\s*/\\s*$", RegexOptions.CultureInvariant);

	/// <summary>Pattern of a wrapped unit.</summary>
	private static readonly Regex _Wrapped = new("^\\s*CREATE\\s+OR\\s+REPLACE\\s+\\S+(\\s+BODY)?\\s+\\S+\\s+wrapped\\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Statement that creates the unit or the specification.</summary>
	private string _Source;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="objectType">Object type: <c>FUNCTION</c>, <c>PROCEDURE</c>, <c>PACKAGE</c> or <c>TYPE</c>.</param>
	/// <param name="owner">Owner as the data dictionary stores it.</param>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <exception cref="ArgumentException">Thrown when the object type is not supported.</exception>
	/// <remarks>The source is a template for a new unit.</remarks>
	public OracleSourceDefinition(string objectType, string owner, string name)
	{
		if(objectType is not ("FUNCTION" or "PROCEDURE" or "PACKAGE" or "TYPE")) { throw new ArgumentException("The object type is not supported.", nameof(objectType)); }

		ObjectType = objectType;
		Owner = owner;
		Name = name;
		IsNew = true;

		string qualified = QualifiedName;
		_Source = objectType switch
		{
			"FUNCTION" => ("CREATE OR REPLACE FUNCTION " + qualified + "\nRETURN NUMBER\nIS\nBEGIN\n    RETURN NULL;\nEND;"),
			"PROCEDURE" => ("CREATE OR REPLACE PROCEDURE " + qualified + "\nIS\nBEGIN\n    NULL;\nEND;"),
			"PACKAGE" => ("CREATE OR REPLACE PACKAGE " + qualified + "\nIS\nEND;"),
			_ => ("CREATE OR REPLACE TYPE " + qualified + " AS OBJECT\n(\n    ID NUMBER\n);")
		};
		if(objectType == "PACKAGE") { Body = ("CREATE OR REPLACE PACKAGE BODY " + qualified + "\nIS\nEND;"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object type: <c>FUNCTION</c>, <c>PROCEDURE</c>, <c>PACKAGE</c> or <c>TYPE</c>.</summary>
	public string ObjectType
	{
		get;
	}


	/// <summary>Gets the owner.</summary>
	public string Owner
	{
		get;
	}


	/// <summary>Gets the name as the data dictionary stores it; for a new unit it is the name of <see cref="Source"/>.</summary>
	public string Name
	{
		get; private set;
	}


	/// <summary>Gets if the unit is new: it has not been read from the database.</summary>
	public bool IsNew
	{
		get; private set;
	}


	/// <summary>Gets if the unit has a body: it is a package or a type.</summary>
	public bool HasBody
	{
		get { return (ObjectType is "PACKAGE" or "TYPE"); }
	}


	/// <summary>Gets or sets the statement that creates the unit or the specification.</summary>
	public string Source
	{
		get { return _Source; }
		set
		{
			_Source = value;
			if(IsNew && (OracleLanguage.Instance._GetCompiledObject(_Trim(value)) is _CompiledObject obj)) { Name = obj.Name; }
		}
	}


	/// <summary>Gets or sets the statement that creates the body, NULL or empty for none.</summary>
	public string? Body
	{
		get; set;
	}


	/// <summary>Gets why the unit can only be viewed, NULL if it can be changed.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return _OracleDefinitions._Qualify(Owner, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the source of a unit from the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="objectType">Object type: <c>FUNCTION</c>, <c>PROCEDURE</c>, <c>PACKAGE</c> or <c>TYPE</c>.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such unit or no source.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog or the object type is not supported.</exception>
	public static async Task<OracleSourceDefinition?> LoadAsync(ICatalog catalog, string objectType, string owner, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not OracleCatalog c) { throw new ArgumentException("The catalog is no Oracle catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(owner);
		ArgumentNullException.ThrowIfNull(name);

		OracleSourceDefinition rval = new(objectType, owner, name);
		string? source = await c.UseConnectionAsync((m, n) => OracleCatalog._GetSourceAsync(m, objectType, owner, name, n), cancellationToken).ConfigureAwait(false);
		if(source is null) { return null; }

		rval.IsNew = false;
		rval.Source = _Trim(source);
		rval.Body = null;
		if(rval.HasBody)
		{
			string? body = await c.UseConnectionAsync((m, n) => OracleCatalog._GetSourceAsync(m, objectType + " BODY", owner, name, n), cancellationToken).ConfigureAwait(false);
			rval.Body = ((body is null) ? null : _Trim(body));
		}

		if(_Wrapped.IsMatch(rval.Source) || ((rval.Body is not null) && _Wrapped.IsMatch(rval.Body)))
		{
			rval.ReadOnlyReason = _OracleDefinitions._Error("source", "wrapped", "The source is wrapped and cannot be edited.");
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleSourceDefinition Clone()
	{
		return (OracleSourceDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new unit.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(OracleSourceDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!_OracleDefinitions._IsValidName(Name)) { return _OracleDefinitions._Error("source", "name", "The name must have at most 128 bytes, without double quotes."); }

		if(_CheckStatement(_Trim(Source), ObjectType) is string error) { return error; }
		if(HasBody && (!string.IsNullOrWhiteSpace(Body)) && (_CheckStatement(_Trim(Body), ObjectType + " BODY") is string bodyError)) { return bodyError; }
		return null;
	}


	/// <summary>Gets the statements that create the unit or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new unit.</param>
	/// <returns>Returns the statements; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(OracleSourceDefinition? original)
	{
		List<string> rval = [];
		string source = _Trim(Source);
		string? body = (string.IsNullOrWhiteSpace(Body) ? null : _Trim(Body));

		bool sourceChanged = ((original is null) || (source != _Trim(original.Source)));
		bool bodyChanged = ((original is null) ? (body is not null) : (body != ((original.Body is null) ? null : _Trim(original.Body))));

		if(sourceChanged) { rval.Add(source); }
		if(bodyChanged)
		{
			if(body is not null) { rval.Add(body); }
			else if(original?.Body is not null) { rval.Add("DROP " + ObjectType + " BODY " + QualifiedName); }
		}
		else if(sourceChanged && (original?.Body is not null)) { rval.Add("ALTER " + ObjectType + " " + QualifiedName + " COMPILE BODY"); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes a terminating slash and white space from a statement.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the statement.</returns>
	private static string _Trim(string statement)
	{
		return _Slash.Replace(statement.Trim(), string.Empty).Trim();
	}


	/// <summary>Checks if a statement creates this unit.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="type">Expected type as <c>ALL_ERRORS</c> names it, for example <c>PACKAGE BODY</c>.</param>
	/// <returns>Returns the error text, NULL if the statement creates the unit.</returns>
	private string? _CheckStatement(string statement, string type)
	{
		if((OracleLanguage.Instance._GetCompiledObject(statement) is not _CompiledObject obj) || (obj.Offset is null) || (obj.Types[0] != type) ||
		   (obj.Owner != Owner) || (obj.Name != Name))
		{
			if(IsNew && (type == ObjectType))
			{
				return _OracleDefinitions._Error("source", "statementnew", "The statement must create $type in the schema $schema (CREATE OR REPLACE $type $schema.name …).",
												 ("type", type), ("schema", _OracleDefinitions._Quote(Owner)));
			}
			return _OracleDefinitions._Error("source", "statement", "The statement must create $type $name (CREATE OR REPLACE $type $name …).", ("type", type), ("name", QualifiedName));
		}
		return null;
	}
}
