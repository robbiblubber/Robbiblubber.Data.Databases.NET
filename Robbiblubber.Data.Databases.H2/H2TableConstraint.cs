namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class is the base of the constraints of an H2 table that the table editor edits: UNIQUE and CHECK constraints
///          and foreign keys.</summary>
public abstract class H2TableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name, NULL to let H2 choose one.</param>
	protected H2TableConstraint(string? name)
	{
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name of the constraint in the database, NULL for a new constraint.</summary>
	internal string? _OriginalName
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name, NULL or empty to let H2 choose one.</summary>
	public string? Name
	{
		get; set;
	}


	/// <summary>Gets if the constraint exists in the database.</summary>
	public bool IsExisting
	{
		get { return (_OriginalName is not null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the constraint without its name, for example <c>UNIQUE (A, B)</c>.</summary>
	/// <param name="columns">Function that maps the column names, for example renamed columns.</param>
	/// <returns>Returns the SQL.</returns>
	protected internal abstract string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the constraint.</summary>
	/// <returns>Returns the copy; it refers to the same constraint in the database.</returns>
	public abstract H2TableConstraint Clone();


	/// <summary>Gets the constraint as SQL, as in <c>CREATE TABLE</c> or <c>ADD</c>.</summary>
	/// <returns>Returns the SQL, for example <c>CONSTRAINT U_NAME UNIQUE (NAME)</c>.</returns>
	public string ToSql()
	{
		string body = _GetBody(m => m);
		return (string.IsNullOrWhiteSpace(Name) ? body : ("CONSTRAINT " + H2Language.Instance.QuoteIdentifier(Name.Trim()) + " " + body));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Joins column names for SQL.</summary>
	/// <param name="names">Names, unquoted.</param>
	/// <returns>Returns the names, quoted where needed and separated by commas.</returns>
	internal static string _Join(IEnumerable<string> names)
	{
		return string.Join(", ", names.Select(m => H2Language.Instance.QuoteIdentifier(m)));
	}
}
