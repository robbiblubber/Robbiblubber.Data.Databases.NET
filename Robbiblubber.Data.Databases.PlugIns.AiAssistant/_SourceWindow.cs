namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This window edits a source of a connection: the file or folder, the filter of a folder and the description.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _SourceWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Path.</summary>
	private readonly TextBox _TextPath = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 6, 8) };

	/// <summary>Button that browses for a folder.</summary>
	private readonly Button _ButtonBrowse = new() { Text = "…", Size = new Size(32, 25), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 8) };

	/// <summary>Filter.</summary>
	private readonly TextBox _TextFilter = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 2) };

	/// <summary>Explanation of the filter.</summary>
	private readonly Label _LabelFilterInfo = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 8) };

	/// <summary>Description.</summary>
	private readonly TextBox _TextDescription = new() { Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical,
														WordWrap = true, Margin = new Padding(0) };

	/// <summary>OK button.</summary>
	private readonly Button _ButtonOK = new() { DialogResult = DialogResult.OK, Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Cancel button.</summary>
	private readonly Button _ButtonCancel = new() { DialogResult = DialogResult.Cancel, Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0) };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="source">Source; it is not changed.</param>
	internal _SourceWindow(_Source source): base()
	{
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(560, 320);
		MinimumSize = new Size(420, 300);
		ShowIcon = false;
		ShowInTaskbar = false;
		MinimizeBox = false;
		MaximizeBox = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		Text = "dbai:sources.edittitle".LookUp("Source");

		_TextPath.Text = source._Path;
		_TextFilter.Text = source._Filter;
		_TextDescription.Text = source._Description.Replace("\r\n", "\n").Replace("\n", "\r\n");
		_LabelFilterInfo.Text = "dbai:sources.filterinfo".LookUp("For example *.cs; *.sql – empty for all files. Folders such as .git, bin and obj are left out.");
		_ButtonOK.Text = "dbai:window.ok".LookUp("OK");
		_ButtonCancel.Text = "dbai:window.cancel".LookUp("Cancel");

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 5, Margin = new Padding(0) };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

		layout.Controls.Add(_CreateLabel("dbai:sources.path".LookUp("&File or folder:")), 0, 0);
		layout.Controls.Add(_TextPath, 1, 0);
		layout.Controls.Add(_ButtonBrowse, 2, 0);
		layout.Controls.Add(_CreateLabel("dbai:sources.filter".LookUp("F&iles:")), 0, 1);
		layout.Controls.Add(_TextFilter, 1, 1);
		layout.SetColumnSpan(_TextFilter, 2);
		layout.Controls.Add(_LabelFilterInfo, 1, 2);
		layout.SetColumnSpan(_LabelFilterInfo, 2);
		layout.Controls.Add(_CreateLabel("dbai:sources.description".LookUp("&Description:")), 0, 3);
		layout.Controls.Add(_TextDescription, 1, 3);
		layout.SetColumnSpan(_TextDescription, 2);

		FlowLayoutPanel buttons = new() { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Dock = DockStyle.Bottom,
										  Padding = new Padding(0, 8, 0, 0) };
		buttons.Controls.AddRange([_ButtonCancel, _ButtonOK]);

		Controls.Add(layout);
		Controls.Add(buttons);
		CancelButton = _ButtonCancel;

		_TextPath.TextChanged += (s, e) => _UpdateControls();
		_ButtonBrowse.Click += _ButtonBrowse_Click;
		_UpdateControls();
		ThemeManager.Apply(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lets the user edit a source.</summary>
	/// <param name="owner">Owner window.</param>
	/// <param name="source">Source; it is changed if the user confirms.</param>
	/// <returns>Returns TRUE if the user has confirmed, otherwise returns FALSE.</returns>
	internal static bool _Edit(IWin32Window? owner, _Source source)
	{
		using _SourceWindow window = new(source);
		if(window.ShowDialog(owner) != DialogResult.OK) { return false; }

		window._Apply(source);
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a label of the first column.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the label.</returns>
	private static Label _CreateLabel(string text)
	{
		return new() { Text = text, AutoSize = true, Anchor = (AnchorStyles.Left | AnchorStyles.Top), Margin = new Padding(0, 4, 8, 0) };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Enables the controls: OK needs an existing file or folder, the filter a folder.</summary>
	private void _UpdateControls()
	{
		string path = _TextPath.Text.Trim();
		_ButtonOK.Enabled = (File.Exists(path) || Directory.Exists(path));
		_TextFilter.Enabled = (!File.Exists(path));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Copies the values of the window to a source.</summary>
	/// <param name="source">Source.</param>
	internal void _Apply(_Source source)
	{
		source._Path = _TextPath.Text.Trim();
		source._Filter = (File.Exists(source._Path) ? string.Empty : _TextFilter.Text.Trim());
		source._Description = _TextDescription.Text.Replace("\r\n", "\n").Trim();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the Click event of the button "…": the user chooses a folder.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		using FolderBrowserDialog dialog = new() { UseDescriptionForTitle = true, Description = "dbai:sources.choosefolder".LookUp("Choose a folder") };
		if(Directory.Exists(_TextPath.Text.Trim())) { dialog.InitialDirectory = _TextPath.Text.Trim(); }
		if(dialog.ShowDialog(this) == DialogResult.OK) { _TextPath.Text = dialog.SelectedPath; }
	}
}
