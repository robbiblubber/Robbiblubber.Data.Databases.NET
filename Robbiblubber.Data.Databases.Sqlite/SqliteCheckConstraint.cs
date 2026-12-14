namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class describes a CHECK constraint of an SQLite table.</summary>
public sealed class SqliteCheckConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="expression">Condition as SQL, without the parentheses.</param>
	public SqliteCheckConstraint(string expression)
	{
		ArgumentNullException.ThrowIfNull(expression);
		Expression = expression;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name of the constraint, NULL for none.</summary>
	public string? Name
	{
		get; set;
	}


	/// <summary>Gets or sets the condition as SQL, without the parentheses.</summary>
	public string Expression
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the constraint as it is written in CREATE TABLE.</summary>
	/// <returns>Returns the SQL.</returns>
	public string ToSql()
	{
		return (SqliteTableDefinition._ConstraintName(Name) + "CHECK (" + Expression.Trim() + ")");
	}


	/// <summary>Creates a copy of the constraint.</summary>
	/// <returns>Returns the copy.</returns>
	public SqliteCheckConstraint Clone()
	{
		return (SqliteCheckConstraint) MemberwiseClone();
	}
}
