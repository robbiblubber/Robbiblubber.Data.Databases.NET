namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Client;



/// <summary>This class tests the connection of rqoon to the error log and the exception handler: the text of a bug report and the
///          directory of the log.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class ErrorHandlingTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The report starts with two empty lines for the description, followed by a separator line and the details with
	///          Windows line ends.</summary>
	[Test]
	public void ReportText_Layout()
	{
		string text = _Program._GetReportText("line 1\nline 2");

		Assert.That(text, Does.StartWith("\r\n\r\n--- "));
		Assert.That(text, Does.EndWith("\r\nline 1\r\nline 2"));
	}


	/// <summary>A long report is cut to the maximum length of the feedback.</summary>
	[Test]
	public void ReportText_Cut()
	{
		string text = _Program._GetReportText(new string('x', _FeedbackWindow._MAX_TEXT * 2));

		Assert.That(text.Length, Is.EqualTo(_FeedbackWindow._MAX_TEXT));
	}


	/// <summary>The log directory is the directory "log" in the user configuration directory.</summary>
	[Test]
	public void LogDirectory_InConfiguration()
	{
		Assert.That(Path.GetFileName(_Program._LogDirectory), Is.EqualTo("log"));
	}
}
