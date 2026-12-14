namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes a limit of a profile, for example <c>FAILED_LOGIN_ATTEMPTS 5</c>.</summary>
public sealed class OracleProfileLimit
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Value that takes the limit of the profile <c>DEFAULT</c>.</summary>
	public const string DEFAULT = "DEFAULT";

	/// <summary>Value without limit.</summary>
	public const string UNLIMITED = "UNLIMITED";

	/// <summary>Resource of the function that checks new passwords.</summary>
	public const string PASSWORD_VERIFY_FUNCTION = "PASSWORD_VERIFY_FUNCTION";

	/// <summary>Resource of the private memory of shared server sessions, a size.</summary>
	public const string PRIVATE_SGA = "PRIVATE_SGA";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="resource">Resource, for example <c>SESSIONS_PER_USER</c>.</param>
	/// <param name="isPassword">Determines if the resource is a password parameter; otherwise it is a kernel resource.</param>
	/// <param name="value">Value: <c>DEFAULT</c>, <c>UNLIMITED</c>, a number or an expression such as <c>1/24</c>; for
	///                     <c>PASSWORD_VERIFY_FUNCTION</c> the function or <c>NULL</c>.</param>
	public OracleProfileLimit(string resource, bool isPassword, string value)
	{
		ArgumentNullException.ThrowIfNull(resource);
		ArgumentNullException.ThrowIfNull(value);

		Resource = resource;
		IsPassword = isPassword;
		Value = value;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the resource, for example <c>SESSIONS_PER_USER</c>.</summary>
	public string Resource
	{
		get;
	}


	/// <summary>Gets if the resource is a password parameter; otherwise it is a kernel resource.</summary>
	public bool IsPassword
	{
		get;
	}


	/// <summary>Gets or sets the value: <c>DEFAULT</c>, <c>UNLIMITED</c>, a number or an expression such as <c>1/24</c>; for
	///          <c>PASSWORD_VERIFY_FUNCTION</c> the function or <c>NULL</c>; for <c>PRIVATE_SGA</c> a size such as <c>64K</c>.</summary>
	public string Value
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the limit.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleProfileLimit Clone()
	{
		return (OracleProfileLimit) MemberwiseClone();
	}
}
