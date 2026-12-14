namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the dialog that shows the statements that apply the pending changes of a table (Data &gt; Show
///          SQL).</summary>
/// <remarks>The statements are shown with literals instead of parameters, one per line. "Copy to Editor" inserts them into the
///          editor of the script tab and closes the dialog, "Copy" puts them on the clipboard.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ChangesSqlDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Panel with a border around the statements.</summary>
	private readonly Panel _PanelScript = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0) };

	/// <summary>Statements.</summary>
	private readonly SqlEditor _Script = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, AutoCompletion = false, ParameterHelp = false,
												 HighlightCurrentStatement = false, DetectUrls = false, WordWrap = false, ReadOnly = true };

	/// <summary>"Copy to Editor" button.</summary>
	private readonly Button _ButtonEditor = new() { DialogResult = DialogResult.Yes, AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>"Copy" button.</summary>
	private readonly Button _ButtonCopy = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>"Close" button.</summary>
	private readonly Button _ButtonClose = new() { DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="script">Statements.</param>
	/// <param name="language">Language of the connection, NULL if none.</param>
	internal _ChangesSqlDialog(string script, ISqlLanguage? language): base()
	{
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(640, 320);
		MinimumSize = new Size(360, 240);
		FormBorderStyle = FormBorderStyle.Sizable;
		MaximizeBox = false;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		Text = "rqoon:data.sql.title".LookUp("Pending Changes");

		_Script.Language = language;
		_Script.SyntaxHighlighting = _Settings._SyntaxHighlighting;
		_Script.BoldKeywords = _Settings._BoldKeywords;
		_Settings._ApplyColors(_Script.Colors);
		_Script.Text = script.ReplaceLineEndings("\n").TrimEnd();
		_PanelScript.Controls.Add(_Script);

		_ButtonEditor.Text = "rqoon:data.sql.editor".LookUp("Copy to &Editor");
		_ButtonCopy.Text = "rqoon:data.sql.copy".LookUp("&Copy");
		_ButtonClose.Text = "rqoon:data.sql.close".LookUp("Close");
		_ButtonCopy.Click += _ButtonCopy_Click;

		FlowLayoutPanel buttons = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false,
										  Margin = new Padding(0, 12, 0, 0) };
		_ButtonClose.Margin = new Padding(8, 0, 0, 0);
		_ButtonCopy.Margin = new Padding(8, 0, 0, 0);
		_ButtonEditor.Margin = new Padding(0);
		buttons.Controls.Add(_ButtonClose);
		buttons.Controls.Add(_ButtonCopy);
		buttons.Controls.Add(_ButtonEditor);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(_PanelScript, 0, 0);
		layout.Controls.Add(buttons, 0, 1);
		Controls.Add(layout);

		CancelButton = _ButtonClose;
		ActiveControl = _Script;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statements that are shown.</summary>
	internal string _ScriptText
	{
		get { return _Script.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the statements.</summary>
	/// <param name="owner">Owner window.</param>
	/// <param name="script">Statements.</param>
	/// <param name="language">Language of the connection, NULL if none.</param>
	/// <returns>Returns TRUE if the statements are to be inserted into the editor, otherwise returns FALSE.</returns>
	internal static bool _Show(IWin32Window? owner, string script, ISqlLanguage? language)
	{
		using _ChangesSqlDialog dlg = new(script, language);
		return (dlg.ShowDialog(owner) == DialogResult.Yes);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		ThemeManager.Apply(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>"Copy" clicked: the statements are put on the clipboard.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonCopy_Click(object? sender, EventArgs e)
	{
		if(_Script.TextLength > 0) { Clipboard.SetText(_Script.Text.ReplaceLineEndings(Environment.NewLine)); }
	}
}
