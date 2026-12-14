namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements a popup that shows a statement with syntax highlighting, like a tool tip, and an optional error
///          message below it.</summary>
/// <remarks>The popup is never activated and does not take the focus; it is owned by the window it is shown for and stays above
///          it. It follows the theme of the application.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _PreviewPopup: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Extended window style: the window is not activated.</summary>
	private const int _WS_EX_NOACTIVATE = 0x08000000;

	/// <summary>Extended window style: tool window without taskbar entry.</summary>
	private const int _WS_EX_TOOLWINDOW = 0x00000080;

	/// <summary>Class style: drop shadow.</summary>
	private const int _CS_DROPSHADOW = 0x00020000;

	/// <summary>Maximum number of lines shown.</summary>
	private const int _MAX_LINES = 30;

	/// <summary>Maximum width, in pixels at 96 dpi.</summary>
	private const int _MAX_WIDTH = 720;

	/// <summary>Minimum width, in pixels at 96 dpi.</summary>
	private const int _MIN_WIDTH = 160;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Inner panel, inside the border.</summary>
	private readonly Panel _Inner = new() { Dock = DockStyle.Fill };

	/// <summary>Error message.</summary>
	private readonly Label _Error = new() { Dock = DockStyle.Bottom, AutoSize = false, Visible = false };

	/// <summary>Theme provider.</summary>
	private readonly ThemeProvider _ThemeProvider = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	internal _PreviewPopup(): base()
	{
		FormBorderStyle = FormBorderStyle.None;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.Manual;
		ControlBox = false;
		Padding = new Padding(1);

		_Editor = new SqlEditor() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, ReadOnly = true, AutoCompletion = false, ParameterHelp = false,
									HighlightCurrentStatement = false, HighlightMatchingBraces = false, DetectUrls = false, WordWrap = false,
									ScrollBars = RichTextBoxScrollBars.None, TabStop = false };
		_Inner.Padding = new Padding(6, 4, 6, 4);
		_Inner.Controls.Add(_Editor);
		_Inner.Controls.Add(_Error);
		Controls.Add(_Inner);

		_ThemeProvider.ContainerControl = this;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the editor that shows the statement.</summary>
	internal SqlEditor _Editor
	{
		get;
	}


	/// <summary>Gets the error message shown, an empty string if none.</summary>
	internal string _ErrorText
	{
		get { return _Error.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Shows a statement.</summary>
	/// <param name="owner">Window that owns the popup.</param>
	/// <param name="location">Preferred position of the upper left corner, in screen coordinates; the popup is kept on the
	///                        screen.</param>
	/// <param name="text">Statement.</param>
	/// <param name="error">Error message, NULL if none.</param>
	internal void _ShowAt(Form? owner, Point location, string text, string? error)
	{
		string[] lines = text.ReplaceLineEndings("\n").Split('\n');
		if(lines.Length > _MAX_LINES) { lines = [.. lines.Take(_MAX_LINES - 1), "…"]; }
		string shown = string.Join('\n', lines);

		if(_Editor.Text != shown) { _Editor.Text = shown; }
		_Editor.Select(0, 0);

		Theme theme = ThemeManager.Theme;
		Color border = theme[ThemeColor.FIELD_BORDER];
		BackColor = (border.IsEmpty ? SystemColors.ControlDark : border);
		_Inner.BackColor = _Editor.BackColor;
		_Error.ForeColor = (theme.IsDark ? Color.LightCoral : Color.Firebrick);
		_Error.Text = (error ?? string.Empty);

		Rectangle screen = Screen.FromPoint(location).WorkingArea;
		int max = Math.Min(LogicalToDeviceUnits(_MAX_WIDTH), screen.Width - 20);
		Size textSize = TextRenderer.MeasureText(shown.Length == 0 ? " " : shown, _Editor.Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.ExpandTabs);
		int width = Math.Clamp(textSize.Width + LogicalToDeviceUnits(24), LogicalToDeviceUnits(_MIN_WIDTH), max);
		int height = textSize.Height + LogicalToDeviceUnits(14);

		_Error.Visible = (error is not null);
		if(error is not null)
		{
			Size errorSize = TextRenderer.MeasureText(error, _Error.Font, new Size(width - LogicalToDeviceUnits(14), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
			_Error.Height = errorSize.Height + LogicalToDeviceUnits(6);
			height += _Error.Height;
		}
		height = Math.Min(height, (screen.Height * 2) / 3);

		int x = Math.Max(screen.Left, Math.Min(location.X, screen.Right - width));
		int y = location.Y;
		if(y + height > screen.Bottom) { y = Math.Max(screen.Top, screen.Bottom - height); }

		Bounds = new Rectangle(x, y, width, height);
		if(Owner != owner) { Owner = owner; }
		if(!Visible) { Show(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	protected override bool ShowWithoutActivation
	{
		get { return true; }
	}


	/// <inheritdoc/>
	/// <remarks>The popup is a tool window that is not activated, with a drop shadow.</remarks>
	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams rval = base.CreateParams;
			rval.ExStyle |= (_WS_EX_NOACTIVATE | _WS_EX_TOOLWINDOW);
			rval.ClassStyle |= _CS_DROPSHADOW;
			return rval;
		}
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { _ThemeProvider.Dispose(); }
		base.Dispose(disposing);
	}
}
