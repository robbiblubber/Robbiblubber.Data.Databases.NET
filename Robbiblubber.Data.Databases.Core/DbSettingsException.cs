namespace Robbiblubber.Data.Databases;



/// <summary>This class implements the exception that is thrown when a provider is opened with settings that contain errors.</summary>
/// <remarks>The message is the message of the first error.</remarks>
public sealed class DbSettingsException: InvalidOperationException
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="issues">Issues; at least one of them is an error.</param>
	public DbSettingsException(IReadOnlyList<DbSettingIssue> issues): base(issues.FirstOrDefault(m => m.IsError)?.Message ?? issues.FirstOrDefault()?.Message)
	{
		Issues = issues;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the issues.</summary>
	public IReadOnlyList<DbSettingIssue> Issues
	{
		get;
	}
}
