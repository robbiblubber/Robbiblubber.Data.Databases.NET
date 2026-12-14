namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements the question after an apply has failed because rows have been changed or deleted since they have
///          been read (see <see cref="SqlEditRow.IsConflict"/>), for the SQL window and the table editor.</summary>
/// <remarks>Overwrite reads the current values, keeps the changes and applies them again; Reload discards the changes of the rows,
///          shows the current values and applies the other changes again; Cancel keeps everything as it is.</remarks>
[SupportedOSPlatform("windows")]
internal static class _ConflictPrompt
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Largest number of questions for one apply.</summary>
	internal const int _MAX_ROUNDS = 10;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the answer instead of the question, NULL to ask the user: Yes overwrites, No reloads, Cancel cancels.
	///          For tests.</summary>
	internal static DialogResult? _AnswerForTest
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Asks how a conflict is resolved.</summary>
	/// <param name="owner">Owner window.</param>
	/// <param name="changes">Changes.</param>
	/// <returns>Returns Yes to overwrite, No to reload, Cancel to keep everything.</returns>
	internal static DialogResult _Ask(Form owner, SqlTableChanges changes)
	{
		if(_AnswerForTest is DialogResult answer) { return answer; }

		int n = changes.Rows.Count(m => m.IsConflict);
		string text = ((n == 1) ? "rqoon:data.conflict.text1".LookUp("The row has been changed or deleted since it has been read.")
								: "rqoon:data.conflict.text".LookUp("$COUNT rows have been changed or deleted since they have been read.", ("COUNT", n)))
					  + "\n\n" + "rqoon:data.conflict.help".LookUp("Overwrite reads the current values, keeps your changes and applies them again.\nReload discards your changes of these rows and shows the current values.");
		ThemedMessageBoxTexts.Yes = "rqoon:data.conflict.overwrite".LookUp("&Overwrite");
		ThemedMessageBoxTexts.No = "rqoon:data.conflict.reload".LookUp("&Reload");
		try
		{
			return ThemedMessageBox.Show(owner, text, "rqoon:data.conflict.caption".LookUp("Conflict"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
		}
		finally
		{
			ThemedMessageBoxTexts.Yes = null;
			ThemedMessageBoxTexts.No = null;
		}
	}
}
