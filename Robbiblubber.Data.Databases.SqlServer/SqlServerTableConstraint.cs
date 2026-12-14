namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class is the base of the constraints of a <see cref="SqlServerTableDefinition"/>: UNIQUE, CHECK and foreign
///          keys.</summary>
/// <remarks>Constraints that have been read from the database remember their name in the database, so the table editor keeps,
///          renames or replaces them instead of creating new ones.</remarks>
public abstract class SqlServerTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name, NULL to let SQL Server choose one.</param>
	protected SqlServerTableConstraint(string? name)
	{
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if SQL Server has chosen the name in the database.</summary>
	internal bool _IsSystemNamed
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name, unquoted; NULL to let SQL Server choose one.</summary>
	public string? Name
	{
		get; set;
	}


	/// <summary>Gets the name in the database, NULL for a new constraint.</summary>
	public string? OriginalName
	{
		get; internal set;
	}


	/// <summary>Gets if the constraint has been read from the database.</summary>
	public bool IsExisting
	{
		get { return (OriginalName is not null); }
	}


	/// <summary>Gets if the constraint is disabled or not trusted in the database; a constraint that is created again is enabled
	///          and checks the existing rows.</summary>
	public bool IsDisabled
	{
		get; internal set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets column names as they are written in SQL, separated by commas.</summary>
	/// <param name="names">Names, unquoted.</param>
	/// <returns>Returns the names.</returns>
	internal static string _Join(IEnumerable<string> names)
	{
		return string.Join(", ", names.Select(m => SqlServerCatalog._Quote(m.Trim())));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name that is written when the constraint is created.</summary>
	/// <returns>Returns the name, NULL to let SQL Server choose one: also when the name is still the one that SQL Server chose.</returns>
	internal string? _GetWrittenName()
	{
		string? rval = (string.IsNullOrWhiteSpace(Name) ? null : Name.Trim());
		return ((_IsSystemNamed && (rval == OriginalName)) ? null : rval);
	}


	/// <summary>Gets the constraint without its name, as it is written after <c>CONSTRAINT name</c>.</summary>
	/// <param name="columns">Function that maps the column names, for example to the new names of renamed columns.</param>
	/// <returns>Returns the SQL.</returns>
	internal abstract string _GetBody(Func<string, string> columns);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the constraint.</summary>
	/// <returns>Returns the copy; it refers to the same constraint in the database.</returns>
	public abstract SqlServerTableConstraint Clone();


	/// <summary>Gets the constraint as it is written in <c>CREATE TABLE</c> and <c>ALTER TABLE … ADD</c>.</summary>
	/// <returns>Returns the SQL.</returns>
	public string ToSql()
	{
		string body = _GetBody(m => m);
		return ((_GetWrittenName() is string name) ? ("CONSTRAINT " + SqlServerCatalog._Quote(name) + " " + body) : body);
	}
}
