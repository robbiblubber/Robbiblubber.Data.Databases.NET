namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the dialog that edits the optional name and the statement of a favorite.</summary>
/// <remarks>The dialog is used to add a favorite and to edit one. An empty name is allowed; the favorite is then shown with the
///          first line of its statement. "OK" is enabled while the statement is not empty.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _FavoriteDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Label of the name.</summary>
	private readonly Label _LabelName = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new() { Dock = DockStyle.Fill, Margin = new Padding(0) };

	/// <summary>Label of the statement.</summary>
	private readonly Label _LabelStatement = new() { AutoSize = true, Margin = new Padding(0, 10, 0, 4) };

	/// <summary>Panel with a border around the statement.</summary>
	private readonly Panel _PanelStatement = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0) };

	/// <summary>Statement.</summary>
	private readonly SqlEditor _Statement = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, AutoCompletion = false,
													ParameterHelp = false, HighlightCurrentStatement = false, DetectUrls = false,
													WordWrap = false };

	/// <summary>OK button.</summary>
	private readonly Button _ButtonOK = new() { DialogResult = DialogResult.OK, Size = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>Cancel button.</summary>
	private readonly Button _ButtonCancel = new() { DialogResult = DialogResult.Cancel, Size = new Size(84, 27), UseVisualStyleBackColor = true };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="title">Title of the dialog.</param>
	/// <param name="text">Statement text.</param>
	/// <param name="name">Name, NULL for none.</param>
	/// <param name="language">Language of the connection, NULL if none.</param>
	internal _FavoriteDialog(string title, string text, string? name, ISqlLanguage? language): base()
	{
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(560, 300);
		MinimumSize = new Size(360, 240);
		FormBorderStyle = FormBorderStyle.Sizable;
		MaximizeBox = false;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		Text = title;

		_Statement.Language = language;
		_Statement.SyntaxHighlighting = _Settings._SyntaxHighlighting;
		_Statement.BoldKeywords = _Settings._BoldKeywords;
		_Settings._ApplyColors(_Statement.Colors);
		_Statement.Text = text.ReplaceLineEndings("\n");
		_Statement.TextChanged += _Statement_TextChanged;
		_PanelStatement.Controls.Add(_Statement);

		_TextName.Text = (name ?? string.Empty);
		_LabelName.Text = "rqoon:favorites.dialog.name".LookUp("&Name (optional):");
		_LabelStatement.Text = "rqoon:favorites.dialog.statement".LookUp("&Statement:");
		_ButtonOK.Text = "dbclient:button.ok".LookUp("OK");
		_ButtonCancel.Text = "dbclient:button.cancel".LookUp("Cancel");

		FlowLayoutPanel buttons = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false,
										  Margin = new Padding(0, 12, 0, 0) };
		_ButtonCancel.Margin = new Padding(8, 0, 0, 0);
		_ButtonOK.Margin = new Padding(0);
		buttons.Controls.Add(_ButtonCancel);
		buttons.Controls.Add(_ButtonOK);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(_LabelName, 0, 0);
		layout.Controls.Add(_TextName, 1, 0);
		layout.Controls.Add(_LabelStatement, 0, 1);
		layout.SetColumnSpan(_LabelStatement, 2);
		layout.Controls.Add(_PanelStatement, 0, 2);
		layout.SetColumnSpan(_PanelStatement, 2);
		layout.Controls.Add(buttons, 0, 3);
		layout.SetColumnSpan(buttons, 2);
		Controls.Add(layout);

		AcceptButton = _ButtonOK;
		CancelButton = _ButtonCancel;
		ActiveControl = _TextName;
		_UpdateState();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets or sets the name entered, NULL if it is empty.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string? _FavoriteName
	{
		get { return (string.IsNullOrWhiteSpace(_TextName.Text) ? null : _TextName.Text.Trim()); }
		set { _TextName.Text = (value ?? string.Empty); }
	}


	/// <summary>Gets or sets the statement entered, trimmed.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string _FavoriteText
	{
		get { return _Statement.Text.Trim(); }
		set { _Statement.Text = value.ReplaceLineEndings("\n"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Enables "OK" while the statement is not empty.</summary>
	private void _UpdateState()
	{
		_ButtonOK.Enabled = (!string.IsNullOrWhiteSpace(_Statement.Text));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Asks for the name and the statement of a favorite.</summary>
	/// <param name="owner">Owner window.</param>
	/// <param name="title">Title of the dialog.</param>
	/// <param name="text">Statement text; returns the statement entered, trimmed.</param>
	/// <param name="name">Current name, NULL for none; returns the name entered, NULL if it is empty.</param>
	/// <param name="language">Language of the connection, NULL if none.</param>
	/// <returns>Returns TRUE if the user has confirmed, FALSE if the user has cancelled.</returns>
	internal static bool _Ask(IWin32Window? owner, string title, ref string text, ref string? name, ISqlLanguage? language)
	{
		using _FavoriteDialog dlg = new(title, text, name, language);
		if(dlg.ShowDialog(owner) != DialogResult.OK) { return false; }

		text = dlg._FavoriteText;
		name = dlg._FavoriteName;
		return true;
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


	/// <inheritdoc/>
	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		_TextName.SelectAll();
		_TextName.Focus();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Statement changed.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Statement_TextChanged(object? sender, EventArgs e)
	{
		_UpdateState();
	}
}
