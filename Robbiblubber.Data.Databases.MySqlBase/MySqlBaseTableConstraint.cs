namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class is the base of the constraints of a <see cref="MySqlBaseTableDefinition"/>: UNIQUE keys, CHECK constraints
///          and foreign keys.</summary>
/// <remarks>Constraints that have been read from the database remember their name in the database, so the table editor keeps,
///          renames or changes them instead of creating new ones.</remarks>
public abstract class MySqlBaseTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name, NULL to let the server choose one.</param>
	protected MySqlBaseTableConstraint(string? name)
	{
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets column names as they are written in SQL, separated by commas.</summary>
	/// <param name="names">Names, unquoted.</param>
	/// <param name="quote">Function that quotes names.</param>
	/// <returns>Returns the names.</returns>
	internal static string _Join(IEnumerable<string> names, Func<string, string> quote)
	{
		return string.Join(", ", names.Select(quote));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the constraint without its name.</summary>
	/// <param name="columns">Function that gets the column names, unquoted, as they are after the changes.</param>
	/// <param name="quote">Function that quotes names.</param>
	/// <returns>Returns the SQL.</returns>
	protected internal abstract string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns, Func<string, string> quote);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the constraint as it is written in CREATE TABLE and ADD.</summary>
	/// <param name="quote">Function that quotes names.</param>
	/// <returns>Returns the SQL.</returns>
	internal virtual string _ToSql(Func<string, string> quote)
	{
		string body = _GetBody(m => m, quote);
		return (string.IsNullOrWhiteSpace(Name) ? body : ("CONSTRAINT " + quote(Name.Trim()) + " " + body));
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

	/// <summary>Gets or sets the name, unquoted; NULL to let the server choose one.</summary>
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
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the constraint.</summary>
	/// <returns>Returns the copy; it refers to the same constraint in the database.</returns>
	public abstract MySqlBaseTableConstraint Clone();
}
