namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class is the base of the constraints of a <see cref="PostgreSqlTableDefinition"/>: UNIQUE, CHECK and foreign
///          keys.</summary>
/// <remarks>Constraints that have been read from the database remember their name in the database, so the table editor changes
///          or renames them instead of creating new ones.</remarks>
public abstract class PostgreSqlTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name, NULL to let PostgreSQL choose one.</param>
	protected PostgreSqlTableConstraint(string? name)
	{
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name in the database, NULL for a new constraint.</summary>
	internal string? _OriginalName
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name, unquoted; NULL to let PostgreSQL choose one.</summary>
	public string? Name
	{
		get; set;
	}


	/// <summary>Gets if the constraint has been read from the database.</summary>
	public bool IsExisting
	{
		get { return (_OriginalName is not null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the constraint without its name, as it is written after <c>CONSTRAINT name</c>.</summary>
	/// <param name="columns">Function that gets the column names as they are written in SQL.</param>
	/// <returns>Returns the SQL.</returns>
	protected internal abstract string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the constraint.</summary>
	/// <returns>Returns the copy; it refers to the same constraint in the database.</returns>
	public abstract PostgreSqlTableConstraint Clone();


	/// <summary>Gets the constraint as it is written in CREATE TABLE and ADD CONSTRAINT.</summary>
	/// <returns>Returns the SQL.</returns>
	public string ToSql()
	{
		string body = _GetBody(m => m);
		return (string.IsNullOrWhiteSpace(Name) ? body : ("CONSTRAINT " + PostgreSqlCatalog._Quote(Name.Trim()) + " " + body));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets column names as they are written in SQL, separated by commas.</summary>
	/// <param name="names">Names, unquoted.</param>
	/// <returns>Returns the names.</returns>
	internal static string _Join(IEnumerable<string> names)
	{
		return string.Join(", ", names.Select(PostgreSqlCatalog._Quote));
	}
}
