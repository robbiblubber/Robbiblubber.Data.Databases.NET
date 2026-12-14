namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This control shows a table of a message, with a bold header, lines between the cells and wrapped cell texts.</summary>
/// <remarks>The columns get the width of their longest text if the table fits. Otherwise a column is narrowed to at most
///          <see cref="_WRAP_CHARS"/> characters, where its texts wrap, and the rest of the width is shared by how much more the
///          columns would need; a table that is still too wide gets a horizontal scroll bar (Shift+wheel scrolls it). The
///          control takes the height of its rows and raises <see cref="_HeightChanged"/>.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TableBlock: Control
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Space left and right of the text of a cell.</summary>
	private const int _PADDING_X = 6;

	/// <summary>Space above and below the text of a cell.</summary>
	private const int _PADDING_Y = 3;

	/// <summary>Width in characters that a column is narrowed to when the table does not fit.</summary>
	private const int _WRAP_CHARS = 24;

	/// <summary>Message WM_MOUSEWHEEL.</summary>
	private const int _WM_MOUSEWHEEL = 0x020A;

	/// <summary>Flags for measuring and drawing the text of a cell.</summary>
	private const TextFormatFlags _FLAGS = (TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl |
											TextFormatFlags.NoPrefix);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Text shown, NULL before a text has been set.</summary>
	private string? _Shown = null;

	/// <summary>Header.</summary>
	private string[] _Header = [];

	/// <summary>Rows.</summary>
	private string[][] _Rows = [];

	/// <summary>Widths of the columns, with the space around the text.</summary>
	private int[] _Widths = [];

	/// <summary>Heights of the header and the rows, with the space around the text.</summary>
	private int[] _Heights = [];

	/// <summary>Bold font of the header.</summary>
	private Font _HeaderFont;

	/// <summary>Scroll bar of a table that is wider than the control.</summary>
	private readonly HScrollBar _ScrollBar = new() { Visible = false, TabStop = false };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	internal _TableBlock(): base()
	{
		SetStyle((ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint), true);
		SetStyle(ControlStyles.Selectable, false);
		TabStop = false;
		Margin = new Padding(0);
		Height = 20;
		_HeaderFont = new Font(Font, FontStyle.Bold);
		_ScrollBar.ValueChanged += (s, e) => Invalidate();
		Controls.Add(_ScrollBar);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Occurs when the height has been changed to fit the table.</summary>
	internal event EventHandler? _HeightChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the table as text with tabs between the cells, for example for a spreadsheet.</summary>
	internal string _TabText
	{
		get
		{
			StringBuilder rval = new();
			foreach(string[] i in new[] { _Header }.Concat(_Rows)) { rval.Append(string.Join('\t', i.Select(m => m.Replace('\t', ' ')))).Append(Environment.NewLine); }
			return rval.ToString();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Shows a table.</summary>
	/// <param name="text">Text of a table block (<see cref="_Markdown._GetTable"/>).</param>
	internal void _SetText(string text)
	{
		if(text == _Shown) return;
		_Shown = text;

		(_Header, _Rows) = _Markdown._GetTable(text);
		Text = _TabText.TrimEnd();
		_Measure();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the width of a text in one line.</summary>
	/// <param name="text">Text.</param>
	/// <param name="font">Font.</param>
	/// <returns>Returns the width.</returns>
	private static int _GetWidth(string text, Font font)
	{
		return ((text.Length == 0) ? 0 : TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), (_FLAGS & (~TextFormatFlags.WordBreak))).Width);
	}


	/// <summary>Gets the font of a row.</summary>
	/// <param name="row">Row, -1 for the header.</param>
	/// <returns>Returns the font.</returns>
	private Font _GetFont(int row)
	{
		return ((row < 0) ? _HeaderFont : Font);
	}


	/// <summary>Gets the cells of a row.</summary>
	/// <param name="row">Row, -1 for the header.</param>
	/// <returns>Returns the cells.</returns>
	private string[] _GetCells(int row)
	{
		return ((row < 0) ? _Header : _Rows[row]);
	}


	/// <summary>Takes the widths of the columns and the heights of the rows for the current width and takes the height of the
	///          table.</summary>
	private void _Measure()
	{
		int count = _Header.Length;
		int[] natural = new int[count];
		for(int row = -1; row < _Rows.Length; row++)
		{
			Font font = _GetFont(row);
			string[] cells = _GetCells(row);
			for(int i = 0; i < count; i++) { natural[i] = Math.Max(natural[i], _GetWidth(cells[i], font)); }
		}

		int available = (Math.Max(10, ClientSize.Width - 1) - (count * 2 * _PADDING_X));
		int wrap = _GetWidth(new string('n', _WRAP_CHARS), Font);
		int[] widths = natural.Select(m => Math.Min(m, wrap)).ToArray();
		if(natural.Sum() <= available)
		{
			natural.CopyTo(widths, 0);
		}
		else if(widths.Sum() < available)
		{
			int rest = (available - widths.Sum());
			int wanted = Math.Max(1, (natural.Sum() - widths.Sum()));
			for(int i = 0; i < count; i++) { widths[i] += (int) ((long) rest * (natural[i] - widths[i]) / wanted); }
		}
		_Widths = widths.Select(m => (Math.Max(m, 4) + (2 * _PADDING_X))).ToArray();

		_Heights = new int[_Rows.Length + 1];
		for(int row = -1; row < _Rows.Length; row++)
		{
			Font font = _GetFont(row);
			string[] cells = _GetCells(row);
			int height = font.Height;
			for(int i = 0; i < count; i++)
			{
				if(cells[i].Length == 0) continue;
				height = Math.Max(height, TextRenderer.MeasureText(cells[i], font, new Size((_Widths[i] - (2 * _PADDING_X)), int.MaxValue), _FLAGS).Height);
			}
			_Heights[row + 1] = (height + (2 * _PADDING_Y) + 1);
		}

		int width = (_Widths.Sum() + 1);
		bool scroll = (width > ClientSize.Width);
		int total = (_Heights.Sum() + 1);
		if(scroll)
		{
			_ScrollBar.SetBounds(0, total, ClientSize.Width, SystemInformation.HorizontalScrollBarHeight);
			_ScrollBar.Maximum = (width - 1);
			_ScrollBar.LargeChange = Math.Max(1, ClientSize.Width);
			_ScrollBar.SmallChange = Math.Max(1, (Font.Height * 2));
			_ScrollBar.Value = Math.Min(_ScrollBar.Value, Math.Max(0, (width - ClientSize.Width)));
			total += _ScrollBar.Height;
		}
		else { _ScrollBar.Value = 0; }
		_ScrollBar.Visible = scroll;

		Invalidate();
		if(Height == total) return;

		Height = total;
		_HeightChanged?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Control                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);

		Theme theme = ThemeManager.GetTheme(this);
		Color border = theme[ThemeColor.FIELD_BORDER];
		using Pen line = new(border);
		using SolidBrush header = new(Color.FromArgb(40, border));

		// TextRenderer ignores transformations of the graphics, so the scroll position is subtracted from every position
		int offset = (_ScrollBar.Visible ? _ScrollBar.Value : 0);
		int width = (_Widths.Sum() + 1);
		int y = 0;
		for(int row = -1; row < _Rows.Length; row++)
		{
			int height = _Heights[row + 1];
			if(row < 0) { e.Graphics.FillRectangle(header, -offset, 0, width, height); }

			Font font = _GetFont(row);
			string[] cells = _GetCells(row);
			int x = -offset;
			for(int i = 0; i < cells.Length; i++)
			{
				Rectangle text = new((x + _PADDING_X), (y + _PADDING_Y + 1), (_Widths[i] - (2 * _PADDING_X)), (height - (2 * _PADDING_Y) - 1));
				TextRenderer.DrawText(e.Graphics, cells[i], font, text, ForeColor, _FLAGS);
				x += _Widths[i];
			}
			e.Graphics.DrawLine(line, -offset, y, (width - 1 - offset), y);
			y += height;
		}
		e.Graphics.DrawLine(line, -offset, y, (width - 1 - offset), y);

		int left = -offset;
		e.Graphics.DrawLine(line, left, 0, left, y);
		foreach(int i in _Widths)
		{
			left += i;
			e.Graphics.DrawLine(line, left, 0, left, y);
		}
	}


	/// <inheritdoc/>
	/// <remarks>The wheel scrolls the chat; with Shift it scrolls a wide table.</remarks>
	protected override void WndProc(ref Message m)
	{
		if((m.Msg == _WM_MOUSEWHEEL) && _ScrollBar.Visible && ((ModifierKeys & Keys.Shift) == Keys.Shift))
		{
			int delta = (short) ((long) m.WParam >> 16);
			int value = (_ScrollBar.Value - (Math.Sign(delta) * _ScrollBar.SmallChange * 3));
			_ScrollBar.Value = Math.Clamp(value, 0, Math.Max(0, (_ScrollBar.Maximum - _ScrollBar.LargeChange + 1)));
			return;
		}
		if(_TextBlock._ForwardWheel(this, ref m)) return;
		base.WndProc(ref m);
	}


	/// <inheritdoc/>
	protected override void OnSizeChanged(EventArgs e)
	{
		base.OnSizeChanged(e);
		if(_Shown is not null) { _Measure(); }
	}


	/// <inheritdoc/>
	/// <remarks>The table is measured again with the new font, for example when the chat is zoomed.</remarks>
	protected override void OnFontChanged(EventArgs e)
	{
		base.OnFontChanged(e);

		Font old = _HeaderFont;
		_HeaderFont = new Font(Font, FontStyle.Bold);
		old.Dispose();
		if(_Shown is not null) { _Measure(); }
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { _HeaderFont.Dispose(); }
		base.Dispose(disposing);
	}
}
