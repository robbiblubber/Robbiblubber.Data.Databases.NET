namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements Data &gt; Load Value from File and Save Value to File for the SQL window and the table
///          editor.</summary>
/// <remarks>The file is chosen in a file dialog; errors are shown in a message box. Binary values are read and written as bytes,
///          other values as text in UTF-8.</remarks>
[SupportedOSPlatform("windows")]
internal static class _ValueFiles
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the function that chooses the file instead of the file dialog, NULL to show the dialog; it gets TRUE
	///          for saving and returns NULL to cancel. For tests.</summary>
	internal static Func<bool, string?>? _FileForTest
	{
		get; set;
	}


	/// <summary>Gets or sets the action that gets errors instead of the message box, NULL to show the message box; for
	///          tests.</summary>
	internal static Action<string>? _ErrorForTest
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the value of the current cell of the selected table to the content of a file the user chooses.</summary>
	/// <param name="owner">Owner window.</param>
	/// <param name="results">Results.</param>
	/// <param name="message">Action that shows a message in the status bar.</param>
	/// <returns>Returns TRUE if the value has changed, otherwise returns FALSE.</returns>
	internal static bool _Load(Form owner, SqlResultView results, Action<string> message)
	{
		if(!results.CanChangeValueSelected) { return false; }
		if(_Choose(owner, false) is not string path) { return false; }

		try
		{
			bool rval = results.LoadValueSelected(path);
			message("rqoon:data.value.loaded".LookUp("Loaded $FILE.", ("FILE", Path.GetFileName(path))));
			return rval;
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or InvalidOperationException)
		{
			_ShowError(owner, "rqoon:data.value.loaderror".LookUp("The file $FILE could not be loaded.", ("FILE", Path.GetFileName(path))) + "\n\n" + ex.Message);
			return false;
		}
	}


	/// <summary>Saves the value of the current cell of the selected table to a file the user chooses.</summary>
	/// <param name="owner">Owner window.</param>
	/// <param name="results">Results.</param>
	/// <param name="message">Action that shows a message in the status bar.</param>
	/// <returns>Returns TRUE if the value has been saved, otherwise returns FALSE.</returns>
	internal static bool _Save(Form owner, SqlResultView results, Action<string> message)
	{
		if(!results.HasValueSelected) { return false; }
		if(_Choose(owner, true) is not string path) { return false; }

		try
		{
			bool rval = results.SaveValueSelected(path);
			if(rval) { message("rqoon:data.value.saved".LookUp("Saved $FILE.", ("FILE", Path.GetFileName(path)))); }
			return rval;
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			_ShowError(owner, "rqoon:data.value.saveerror".LookUp("The file $FILE could not be saved.", ("FILE", Path.GetFileName(path))) + "\n\n" + ex.Message);
			return false;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lets the user choose a file.</summary>
	/// <param name="owner">Owner window.</param>
	/// <param name="save">Determines if the file is written.</param>
	/// <returns>Returns the path, NULL if the user has cancelled.</returns>
	private static string? _Choose(Form owner, bool save)
	{
		if(_FileForTest is not null) { return _FileForTest(save); }

		string filter = "rqoon:data.value.filter".LookUp("All files (*.*)|*.*");
		using FileDialog d = (save ? new SaveFileDialog() { Filter = filter, OverwritePrompt = true } : new OpenFileDialog() { Filter = filter, CheckFileExists = true });
		return ((d.ShowDialog(owner) == DialogResult.OK) ? d.FileName : null);
	}


	/// <summary>Shows an error.</summary>
	/// <param name="owner">Owner window.</param>
	/// <param name="text">Text.</param>
	private static void _ShowError(Form owner, string text)
	{
		if(_ErrorForTest is not null)
		{
			_ErrorForTest(text);
			return;
		}
		ThemedMessageBox.Show(owner, text, "rqoon:data.value.caption".LookUp("Value"), MessageBoxButtons.OK, MessageBoxIcon.Error);
	}
}
