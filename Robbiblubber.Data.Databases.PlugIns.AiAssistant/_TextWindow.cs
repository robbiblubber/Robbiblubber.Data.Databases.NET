namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This window edits the notes of a connection or shows what has been sent to the model.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _TextWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Explanation.</summary>
	private readonly Label _LabelInfo = new() { AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 6) };

	/// <summary>Text.</summary>
	private readonly TextBox _TextValue = new() { Multiline = true, AcceptsReturn = true, AcceptsTab = false, ScrollBars = ScrollBars.Both,
												  WordWrap = true, Dock = DockStyle.Fill };

	/// <summary>OK button.</summary>
	private readonly Button _ButtonOK = new() { DialogResult = DialogResult.OK, Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Cancel button.</summary>
	private readonly Button _ButtonCancel = new() { DialogResult = DialogResult.Cancel, Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0) };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="title">Title.</param>
	/// <param name="info">Explanation above the text.</param>
	/// <param name="text">Text.</param>
	/// <param name="editable">Determines if the text can be edited; otherwise the window only has "Close".</param>
	internal _TextWindow(string title, string info, string text, bool editable): base()
	{
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(620, 420);
		MinimumSize = new Size(360, 260);
		ShowIcon = false;
		ShowInTaskbar = false;
		MinimizeBox = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		Text = title;

		_LabelInfo.Text = info;
		_LabelInfo.MaximumSize = new Size(590, 0);
		_TextValue.Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
		_TextValue.ReadOnly = !editable;
		if(!editable) { _TextValue.Font = new Font(FontFamily.GenericMonospace, Font.Size); }

		_ButtonOK.Text = "dbai:window.ok".LookUp("OK");
		_ButtonCancel.Text = (editable ? "dbai:window.cancel".LookUp("Cancel") : "dbai:window.close".LookUp("Close"));
		_ButtonOK.Visible = editable;

		FlowLayoutPanel buttons = new() { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Dock = DockStyle.Bottom,
										  Padding = new Padding(0, 8, 0, 0) };
		buttons.Controls.AddRange([_ButtonCancel, _ButtonOK]);

		Controls.Add(_TextValue);
		Controls.Add(_LabelInfo);
		Controls.Add(buttons);

		AcceptButton = (editable ? null : _ButtonCancel);
		CancelButton = _ButtonCancel;
		ThemeManager.Apply(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text.</summary>
	internal string _Value
	{
		get { return _TextValue.Text.Replace("\r\n", "\n"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		_TextValue.SelectionStart = _TextValue.TextLength;
		_TextValue.SelectionLength = 0;
		if(_TextValue.ReadOnly) { _TextValue.SelectionStart = 0; }
	}
}
