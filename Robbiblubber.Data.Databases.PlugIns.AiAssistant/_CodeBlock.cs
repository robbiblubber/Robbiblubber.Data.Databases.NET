namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This control shows a code block of a message in a read-only SQL editor, with links to copy, insert, replace, open and
///          execute the code.</summary>
/// <remarks>The editor has no border of its own: the block draws the frame and the space around the text in the color of the
///          editor, because the editor does not draw the space around its lines reliably when the chat scrolls.
///          <para>The links appear when the block is complete; blocks of other languages than SQL and blocks of the user's own
///          messages only have "Copy".</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _CodeBlock: Panel
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of lines shown without scrolling.</summary>
	private const int _MAX_LINES = 24;

	/// <summary>Space left and right of the editor, inside the frame.</summary>
	private const int _INSET_X = 4;

	/// <summary>Space above and below the editor, inside the frame.</summary>
	private const int _INSET_Y = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Editor.</summary>
	private readonly _Editor _CodeEditor = new()
	{
		ReadOnly = true,
		AutoCompletion = false,
		HighlightCurrentStatement = false,
		HighlightMatchingBraces = false,
		ScrollBars = RichTextBoxScrollBars.None,
		BorderStyle = BorderStyle.None,
		TabStop = false
	};

	/// <summary>Links.</summary>
	private readonly FlowLayoutPanel _Links = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = new Padding(0),
													  Padding = new Padding(0, 3, 0, 6) };

	/// <summary>Determines if the block has all actions.</summary>
	private readonly bool _AllActions;

	/// <summary>Determines if the block is complete.</summary>
	private bool _Complete = false;

	/// <summary>Font of the editor without zoom.</summary>
	private readonly Font _EditorFont;

	/// <summary>Height of the frame around the editor.</summary>
	private int _FrameHeight = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="language">SQL language for the syntax colors, NULL if not connected.</param>
	/// <param name="allActions">Determines if the block has all actions, otherwise only "Copy".</param>
	internal _CodeBlock(ISqlLanguage? language, bool allActions): base()
	{
		_AllActions = allActions;
		Margin = new Padding(0);
		DoubleBuffered = true;
		ResizeRedraw = true;
		_CodeEditor.Language = language;
		_EditorFont = _CodeEditor.Font;

		_AddLink(_CodeAction.COPY, "dbai:code.copy".LookUp("Copy"));
		if(allActions)
		{
			_AddLink(_CodeAction.INSERT, "dbai:code.insert".LookUp("Insert"));
			_AddLink(_CodeAction.REPLACE, "dbai:code.replace".LookUp("Replace Statement"));
			_AddLink(_CodeAction.NEW_TAB, "dbai:code.newtab".LookUp("New Tab"));
			_AddLink(_CodeAction.RUN, "dbai:code.run".LookUp("Execute…"));
		}
		_Links.Visible = false;
		_CodeEditor.BackColorChanged += (s, e) => Invalidate();

		Controls.Add(_CodeEditor);
		Controls.Add(_Links);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when a link has been clicked.</summary>
	internal event EventHandler<_CodeActionEventArgs>? _ActionClicked;


	/// <summary>Occurs when the height has been changed.</summary>
	internal event EventHandler? _HeightChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the code.</summary>
	internal string _Code
	{
		get; private set;
	} = string.Empty;


	/// <summary>Gets if the block has all actions.</summary>
	internal bool _HasAllActions
	{
		get { return _AllActions; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows code.</summary>
	/// <param name="code">Code.</param>
	/// <param name="complete">Determines if the block is complete; then the links are shown.</param>
	internal void _SetCode(string code, bool complete)
	{
		if((code == _Code) && (complete == _Complete)) return;

		if(code != _Code)
		{
			_Code = code;
			_CodeEditor.Text = code;
		}
		_Complete = complete;
		_Links.Visible = complete;
		_Arrange();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a link.</summary>
	/// <param name="action">Action.</param>
	/// <param name="text">Text.</param>
	private void _AddLink(_CodeAction action, string text)
	{
		LinkLabel link = new() { Text = text, AutoSize = true, Margin = new Padding(0, 0, 12, 0), TabStop = true };
		link.LinkClicked += (s, e) => _ActionClicked?.Invoke(this, new _CodeActionEventArgs(action, _Code));
		_Links.Controls.Add(link);
	}


	/// <summary>Places the editor and the links and takes their height.</summary>
	/// <remarks>The editor has a vertical scroll bar only for more than <see cref="_MAX_LINES"/> lines and a horizontal one only
	///          for lines that are wider than the editor; otherwise the mouse wheel scrolls the chat.</remarks>
	private void _Arrange()
	{
		int width = ClientSize.Width;
		string[] lines = _Code.Split('\n');
		bool tall = (lines.Length > _MAX_LINES);
		int inner = Math.Max(10, (width - 2 - (2 * _INSET_X)));
		bool wide = lines.Any(m => (TextRenderer.MeasureText(m.Replace("\t", "    "), _CodeEditor.Font).Width > (inner - 4)));
		// the height of the font is its line spacing, which is at least the height of a line of the editor
		int editor = ((Math.Clamp(lines.Length, 1, _MAX_LINES) * _CodeEditor.Font.Height) + 2 + (wide ? SystemInformation.HorizontalScrollBarHeight : 0));
		int frame = (editor + 2 + (2 * _INSET_Y));

		RichTextBoxScrollBars bars = ((tall, wide) switch
		{
			(true, true) => RichTextBoxScrollBars.Both,
			(true, false) => RichTextBoxScrollBars.Vertical,
			(false, true) => RichTextBoxScrollBars.Horizontal,
			_ => RichTextBoxScrollBars.None
		});
		if(_CodeEditor.ScrollBars != bars) { _CodeEditor.ScrollBars = bars; }
		_CodeEditor._Scrolls = tall;
		Rectangle bounds = new((1 + _INSET_X), (1 + _INSET_Y), inner, editor);
		if(_CodeEditor.Bounds != bounds)
		{
			_CodeEditor.SetBounds(bounds.X, bounds.Y, bounds.Width, bounds.Height);
			_CodeEditor.Invalidate();
		}
		if(_FrameHeight != frame)
		{
			_FrameHeight = frame;
			Invalidate();
		}
		int height = frame;
		if(_Links.Visible)
		{
			_Links.MaximumSize = new Size(width, 0);
			_Links.Location = new Point(0, frame);
			height += _Links.PreferredSize.Height;
		}

		if(Height == height) return;
		Height = height;
		_HeightChanged?.Invoke(this, EventArgs.Empty);
	}



	/// <summary>Gives the editor the font of the zoom factor of the chat.</summary>
	private void _ApplyZoom()
	{
		float zoom = 1F;
		for(Control? i = Parent; i is not null; i = i.Parent)
		{
			if(i is _ChatPanel panel)
			{
				zoom = panel._Zoom;
				break;
			}
		}

		float size = (_EditorFont.Size * zoom);
		if(_CodeEditor.Font.Size == size) return;

		_CodeEditor.Font = ((zoom == 1F) ? _EditorFont : new Font(_EditorFont.FontFamily, size, _EditorFont.Style));
		_Arrange();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Panel                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnFontChanged(EventArgs e)
	{
		base.OnFontChanged(e);
		_ApplyZoom();
	}


	/// <inheritdoc/>
	/// <remarks>Draws the frame and the space around the editor in the color of the editor.</remarks>
	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		if(_FrameHeight <= 0) return;

		Rectangle frame = new(0, 0, ClientSize.Width, _FrameHeight);
		using(SolidBrush back = new(_CodeEditor.BackColor)) { e.Graphics.FillRectangle(back, frame); }
		using Pen border = new(ThemeManager.GetTheme(this)[ThemeColor.FIELD_BORDER]);
		e.Graphics.DrawRectangle(border, 0, 0, (frame.Width - 1), (frame.Height - 1));
	}


	/// <inheritdoc/>
	protected override void OnParentChanged(EventArgs e)
	{
		base.OnParentChanged(e);
		_ApplyZoom();
	}


	/// <inheritdoc/>
	protected override void OnSizeChanged(EventArgs e)
	{
		base.OnSizeChanged(e);
		if(_CodeEditor.Width != Math.Max(10, (ClientSize.Width - 2 - (2 * _INSET_X)))) { _Arrange(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Editor                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class is the read-only editor of a code block; the mouse wheel scrolls the chat unless the code needs
	///          scrolling itself.</summary>
	private sealed class _Editor: SqlEditor
	{
		/// <summary>Gets or sets if the code has more lines than are shown.</summary>
		[System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
		internal bool _Scrolls { get; set; }


		/// <inheritdoc/>
		protected override void WndProc(ref Message m)
		{
			if(((!_Scrolls) || ((ModifierKeys & Keys.Control) == Keys.Control)) && _TextBlock._ForwardWheel(this, ref m)) return;
			base.WndProc(ref m);
		}
	}
}
