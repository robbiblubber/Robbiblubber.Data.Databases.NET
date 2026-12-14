namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;



/// <summary>This class represents the errors of a stored object that has been created or compiled with compilation errors.</summary>
/// <remarks>Oracle creates the object anyway, but it is invalid; the server does not report the errors with the statement, the
///          interpreter reads them from <c>ALL_ERRORS</c>. Warnings alone do not raise this exception.</remarks>
public sealed class OracleCompilationException: DbException
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="message">Message.</param>
	/// <param name="owner">Schema of the object.</param>
	/// <param name="name">Name of the object.</param>
	/// <param name="errors">Errors and warnings.</param>
	public OracleCompilationException(string message, string? owner, string name, IReadOnlyList<OracleCompilationError> errors): base(message)
	{
		ArgumentNullException.ThrowIfNull(name);
		ArgumentNullException.ThrowIfNull(errors);

		Owner = owner;
		Name = name;
		Errors = errors;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema of the object.</summary>
	/// <remarks>NULL if the statement has not named the schema: the object is in the current schema.</remarks>
	public string? Owner
	{
		get;
	}


	/// <summary>Gets the name of the object.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the errors and warnings.</summary>
	public IReadOnlyList<OracleCompilationError> Errors
	{
		get;
	}
}
