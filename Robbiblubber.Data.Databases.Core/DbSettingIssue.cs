namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a problem with the settings of a provider, as found by <see cref="IDbProvider.ValidateSettings"/>.</summary>
public sealed class DbSettingIssue
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="setting">Name of the setting the issue belongs to, NULL if it concerns the settings as a whole.</param>
	/// <param name="message">Message, in the current locale.</param>
	/// <param name="severity">Severity.</param>
	public DbSettingIssue(string? setting, string message, DbSettingIssueSeverity severity = DbSettingIssueSeverity.ERROR)
	{
		ArgumentNullException.ThrowIfNull(message);

		Setting = setting;
		Message = message;
		Severity = severity;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the setting the issue belongs to.</summary>
	/// <remarks>NULL if the issue concerns the settings as a whole.</remarks>
	public string? Setting
	{
		get;
	}


	/// <summary>Gets the message.</summary>
	public string Message
	{
		get;
	}


	/// <summary>Gets the severity.</summary>
	public DbSettingIssueSeverity Severity
	{
		get;
	}


	/// <summary>Gets if the issue is an error.</summary>
	public bool IsError
	{
		get { return (Severity == DbSettingIssueSeverity.ERROR); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return ((Setting is null) ? Message : (Setting + ": " + Message));
	}
}
