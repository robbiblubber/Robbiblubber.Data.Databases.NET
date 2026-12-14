namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

using Robbiblubber.Data.Databases.History;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the popup list that recalls favorites and statements of the history in a SQL editor.</summary>
/// <remarks><para>The popup is never activated and does not take the focus, so the editor keeps it while the user types and
///          navigates the list with the keys that <see cref="_Recall"/> passes on. The list is drawn by the popup itself.</para>
///          <para>A favorite shows a star, its name in bold and its statement; a statement of the history shows a clock, the
///          statement and when it was executed last. Statements that have failed are shown in the color of errors. Each
///          statement is shown on one line, with its whitespace collapsed.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed partial class _RecallPopup: Form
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

	/// <summary>Window message: a mouse click activates a window.</summary>
	private const int _WM_MOUSEACTIVATE = 0x0021;

	/// <summary>Result of <see cref="_WM_MOUSEACTIVATE"/>: the window is not activated.</summary>
	private const int _MA_NOACTIVATE = 3;

	/// <summary>Number of rows shown at most.</summary>
	internal const int _VISIBLE_ROWS = 10;

	/// <summary>Width, in pixels at 96 dpi.</summary>
	private const int _WIDTH = 600;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Entries.</summary>
	private IReadOnlyList<SqlRecallEntry> _EntriesValue = [];

	/// <summary>Index of the selected entry, -1 if none.</summary>
	private int _SelectedIndexValue = -1;

	/// <summary>Index of the first row shown.</summary>
	private int _TopIndex = 0;

	/// <summary>Text shown when there are no entries.</summary>
	private string _EmptyTextValue = string.Empty;

	/// <summary>Font of the names of favorites.</summary>
	private Font? _BoldFont = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	internal _RecallPopup(): base()
	{
		FormBorderStyle = FormBorderStyle.None;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.Manual;
		ControlBox = false;
		DoubleBuffered = true;
		SetStyle(ControlStyles.Selectable, false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Occurs when the selected entry has changed.</summary>
	internal event EventHandler? _SelectionChanged;

	/// <summary>Occurs when an entry has been double-clicked.</summary>
	internal event EventHandler? _EntryActivated;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the entries shown.</summary>
	internal IReadOnlyList<SqlRecallEntry> _Entries
	{
		get { return _EntriesValue; }
	}


	/// <summary>Gets or sets the index of the selected entry, -1 if none.</summary>
	/// <remarks>The index is limited to the entries; the selected entry is scrolled into view.</remarks>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal int _SelectedIndex
	{
		get { return _SelectedIndexValue; }
		set
		{
			int n = _EntriesValue.Count;
			value = ((n == 0) ? -1 : Math.Clamp(value, 0, n - 1));
			if(value == _SelectedIndexValue) return;

			_SelectedIndexValue = value;
			if(value >= 0)
			{
				if(value < _TopIndex) { _TopIndex = value; }
				else if(value >= (_TopIndex + _VISIBLE_ROWS)) { _TopIndex = (value - _VISIBLE_ROWS + 1); }
			}
			Invalidate();
			_SelectionChanged?.Invoke(this, EventArgs.Empty);
		}
	}


	/// <summary>Gets the selected entry, NULL if none.</summary>
	internal SqlRecallEntry? _SelectedEntry
	{
		get { return ((_SelectedIndexValue >= 0) ? _EntriesValue[_SelectedIndexValue] : null); }
	}


	/// <summary>Gets the bounds of the selected row in screen coordinates, an empty rectangle if no entry is selected.</summary>
	internal Rectangle _SelectedBounds
	{
		get
		{
			if(_SelectedIndexValue < 0) { return Rectangle.Empty; }

			return RectangleToScreen(_GetRowBounds(_SelectedIndexValue - _TopIndex));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the height of a row.</summary>
	private int _RowHeight
	{
		get { return (Font.Height + LogicalToDeviceUnits(6)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Sets the entries shown and selects the first one.</summary>
	/// <param name="entries">Entries.</param>
	/// <param name="emptyText">Text shown when there are no entries.</param>
	internal void _SetEntries(IReadOnlyList<SqlRecallEntry> entries, string emptyText)
	{
		_EntriesValue = entries;
		_EmptyTextValue = emptyText;
		_TopIndex = 0;
		_SelectedIndexValue = -1;
		_SelectedIndex = 0;
		if(entries.Count == 0) { _SelectionChanged?.Invoke(this, EventArgs.Empty); }

		if(IsHandleCreated) { ClientSize = _GetSize(); }
		Invalidate();
	}


	/// <summary>Moves the selection.</summary>
	/// <param name="rows">Number of rows, negative to move up.</param>
	/// <remarks>Moving down from the last entry selects the first one and vice versa, if the selection is moved by one row.</remarks>
	internal void _Move(int rows)
	{
		int n = _EntriesValue.Count;
		if(n == 0) return;

		int index = (_SelectedIndexValue + rows);
		if(Math.Abs(rows) == 1)
		{
			index = ((index + n) % n);
		}
		_SelectedIndex = index;
	}


	/// <summary>Shows the popup.</summary>
	/// <param name="owner">Window that owns the popup.</param>
	/// <param name="font">Font of the editor.</param>
	/// <param name="caret">Bounds of the line the popup is shown for, in screen coordinates; the popup is shown below it, or
	///                     above it if there is not enough space below.</param>
	internal void _ShowAt(Form owner, Font font, Rectangle caret)
	{
		if(!Equals(Font, font))
		{
			Font = font;
			_BoldFont?.Dispose();
			_BoldFont = null;
		}

		Size size = _GetSize();
		Rectangle screen = Screen.FromPoint(caret.Location).WorkingArea;
		int x = Math.Max(screen.Left, Math.Min(caret.Left, screen.Right - size.Width));
		int y = caret.Bottom + LogicalToDeviceUnits(2);
		if(((y + size.Height) > screen.Bottom) && ((caret.Top - size.Height - LogicalToDeviceUnits(2)) >= screen.Top))
		{
			y = (caret.Top - size.Height - LogicalToDeviceUnits(2));
		}

		Bounds = new Rectangle(x, y, size.Width, size.Height);
		if(Owner != owner) { Owner = owner; }
		if(!Visible) { Show(); }
		Invalidate();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the size of the popup for the entries.</summary>
	/// <returns>Returns the size.</returns>
	private Size _GetSize()
	{
		int rows = Math.Clamp(_EntriesValue.Count, 1, _VISIBLE_ROWS);
		return new Size(LogicalToDeviceUnits(_WIDTH), (rows * _RowHeight) + 2);
	}


	/// <summary>Gets the bounds of a row.</summary>
	/// <param name="row">Row, counted from the first row shown.</param>
	/// <returns>Returns the bounds in client coordinates.</returns>
	private Rectangle _GetRowBounds(int row)
	{
		return new Rectangle(1, 1 + (row * _RowHeight), ClientSize.Width - 2, _RowHeight);
	}


	/// <summary>Gets the index of the entry at a point.</summary>
	/// <param name="point">Point in client coordinates.</param>
	/// <returns>Returns the index, -1 if there is no entry at the point.</returns>
	private int _IndexAt(Point point)
	{
		if(point.Y < 1) { return -1; }

		int index = (_TopIndex + ((point.Y - 1) / _RowHeight));
		return ((index < _EntriesValue.Count) ? index : -1);
	}


	/// <summary>Draws a star.</summary>
	/// <param name="g">Graphics.</param>
	/// <param name="bounds">Bounds.</param>
	/// <param name="color">Color.</param>
	private static void _DrawStar(Graphics g, RectangleF bounds, Color color)
	{
		PointF[] points = new PointF[10];
		float cx = (bounds.X + (bounds.Width / 2)), cy = (bounds.Y + (bounds.Height / 2) + (bounds.Height * 0.04F));
		float outer = (bounds.Width / 2), inner = (outer * 0.45F);
		for(int i = 0; i < 10; i++)
		{
			double a = ((Math.PI / 5) * i) - (Math.PI / 2);
			float r = (((i % 2) == 0) ? outer : inner);
			points[i] = new PointF(cx + (r * (float) Math.Cos(a)), cy + (r * (float) Math.Sin(a)));
		}

		using SolidBrush brush = new(color);
		g.FillPolygon(brush, points);
	}


	/// <summary>Draws a clock.</summary>
	/// <param name="g">Graphics.</param>
	/// <param name="bounds">Bounds.</param>
	/// <param name="color">Color.</param>
	private static void _DrawClock(Graphics g, RectangleF bounds, Color color)
	{
		float w = Math.Max(1F, bounds.Width / 10F);
		RectangleF circle = RectangleF.Inflate(bounds, -w / 2, -w / 2);
		PointF center = new(bounds.X + (bounds.Width / 2), bounds.Y + (bounds.Height / 2));

		using Pen pen = new(color, w) { StartCap = LineCap.Round, EndCap = LineCap.Round };
		g.DrawEllipse(pen, circle);
		g.DrawLine(pen, center, new PointF(center.X, circle.Top + (circle.Height * 0.22F)));
		g.DrawLine(pen, center, new PointF(circle.Right - (circle.Width * 0.27F), center.Y));
	}


	/// <summary>Gets a color of the theme.</summary>
	/// <param name="color">Color slot.</param>
	/// <param name="fallback">Color used if the theme does not set one.</param>
	/// <returns>Returns the color.</returns>
	private static Color _GetColor(ThemeColor color, Color fallback)
	{
		Color rval = ThemeManager.Theme[color];
		return (rval.IsEmpty ? fallback : rval);
	}


	/// <summary>Gets a text on one line, with its whitespace collapsed.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text.</returns>
	internal static string _OneLine(string text)
	{
		return _Whitespace().Replace(text.Trim(), " ");
	}


	/// <summary>Gets the time an entry of the history was executed, as it is shown.</summary>
	/// <param name="time">Time.</param>
	/// <returns>Returns the time of day for today, otherwise the date.</returns>
	private static string _FormatTime(DateTimeOffset time)
	{
		DateTime local = time.LocalDateTime;
		return local.ToString(((local.Date == DateTime.Today) ? "t" : "d"), CultureInfo.CurrentCulture);
	}


	/// <summary>Gets the regular expression for whitespace.</summary>
	/// <returns>Returns the regular expression.</returns>
	[GeneratedRegex(@"\s+")]
	private static partial Regex _Whitespace();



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
	/// <remarks>Clicks do not activate the popup, so the editor keeps the focus.</remarks>
	protected override void WndProc(ref Message m)
	{
		if(m.Msg == _WM_MOUSEACTIVATE)
		{
			m.Result = _MA_NOACTIVATE;
			return;
		}
		base.WndProc(ref m);
	}


	/// <inheritdoc/>
	protected override void OnPaint(PaintEventArgs e)
	{
		Theme theme = ThemeManager.Theme;
		Color back = _GetColor(ThemeColor.POPUP_BACK, SystemColors.Window);
		Color fore = _GetColor(ThemeColor.POPUP_TEXT, SystemColors.WindowText);
		Color gray = _GetColor(ThemeColor.GRAY_TEXT, SystemColors.GrayText);
		Color border = _GetColor(ThemeColor.POPUP_BORDER, SystemColors.ControlDark);
		Color selBack = _GetColor(ThemeColor.SELECTION_BACK, SystemColors.Highlight);
		Color selFore = _GetColor(ThemeColor.SELECTION_TEXT, SystemColors.HighlightText);
		Color error = (theme.IsDark ? Color.LightCoral : Color.Firebrick);
		Color star = (theme.IsDark ? Color.FromArgb(240, 200, 80) : Color.FromArgb(214, 160, 0));

		Graphics g = e.Graphics;
		g.Clear(back);
		using(Pen pen = new(border)) { g.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1); }

		_BoldFont ??= new Font(Font, FontStyle.Bold);
		int pad = LogicalToDeviceUnits(6);
		int icon = Math.Min(LogicalToDeviceUnits(14), _RowHeight - LogicalToDeviceUnits(4));
		TextFormatFlags flags = (TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

		if(_EntriesValue.Count == 0)
		{
			Rectangle r = _GetRowBounds(0);
			TextRenderer.DrawText(g, _EmptyTextValue, Font, Rectangle.FromLTRB(r.Left + pad, r.Top, r.Right - pad, r.Bottom), gray, flags);
			return;
		}

		g.SmoothingMode = SmoothingMode.AntiAlias;
		int last = Math.Min(_EntriesValue.Count, _TopIndex + _VISIBLE_ROWS);
		for(int i = _TopIndex; i < last; i++)
		{
			SqlRecallEntry entry = _EntriesValue[i];
			Rectangle r = _GetRowBounds(i - _TopIndex);
			bool selected = (i == _SelectedIndexValue);
			if(selected) { using SolidBrush brush = new(selBack); g.FillRectangle(brush, r); }

			Color text = (selected ? selFore : ((entry.Error is not null) ? error : fore));
			Color detail = (selected ? selFore : gray);

			RectangleF iconBounds = new(r.Left + pad, r.Top + ((r.Height - icon) / 2F), icon, icon);
			if(entry.Kind == SqlRecallKind.FAVORITE)
			{
				_DrawStar(g, iconBounds, (selected ? selFore : star));
			}
			else { _DrawClock(g, iconBounds, detail); }

			int left = (r.Left + pad + icon + pad);
			int right = (r.Right - pad - ((_EntriesValue.Count > _VISIBLE_ROWS) ? LogicalToDeviceUnits(4) : 0));

			if(entry.Kind == SqlRecallKind.HISTORY)
			{
				string time = _FormatTime(entry.Time);
				TextFormatFlags timeFlags = (TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
				int w = (TextRenderer.MeasureText(g, time, Font, new Size(int.MaxValue, r.Height), timeFlags).Width + LogicalToDeviceUnits(4));
				TextRenderer.DrawText(g, time, Font, Rectangle.FromLTRB(right - w, r.Top, right, r.Bottom), detail, timeFlags);
				right -= (w + pad);
			}

			if(entry.Name is string name)
			{
				int w = Math.Min(TextRenderer.MeasureText(g, name, _BoldFont, Size.Empty, flags).Width, (right - left) / 2);
				TextRenderer.DrawText(g, name, _BoldFont, Rectangle.FromLTRB(left, r.Top, left + w, r.Bottom), text, flags);
				left += (w + pad);
				text = detail;
			}
			if(right > left) { TextRenderer.DrawText(g, _OneLine(entry.Text), Font, Rectangle.FromLTRB(left, r.Top, right, r.Bottom), text, flags); }
		}

		if(_EntriesValue.Count > _VISIBLE_ROWS)
		{
			int track = (ClientSize.Height - 4);
			int thumb = Math.Max(LogicalToDeviceUnits(12), (track * _VISIBLE_ROWS) / _EntriesValue.Count);
			int top = (2 + (((track - thumb) * _TopIndex) / (_EntriesValue.Count - _VISIBLE_ROWS)));
			using SolidBrush brush = new(gray);
			g.FillRectangle(brush, ClientSize.Width - LogicalToDeviceUnits(4), top, LogicalToDeviceUnits(2), thumb);
		}
	}


	/// <inheritdoc/>
	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);

		int index = _IndexAt(e.Location);
		if(index >= 0) { _SelectedIndex = index; }
	}


	/// <inheritdoc/>
	protected override void OnMouseDoubleClick(MouseEventArgs e)
	{
		base.OnMouseDoubleClick(e);

		if((e.Button == MouseButtons.Left) && (_IndexAt(e.Location) >= 0)) { _EntryActivated?.Invoke(this, EventArgs.Empty); }
	}


	/// <inheritdoc/>
	protected override void OnMouseWheel(MouseEventArgs e)
	{
		base.OnMouseWheel(e);

		int max = Math.Max(0, _EntriesValue.Count - _VISIBLE_ROWS);
		int top = Math.Clamp(_TopIndex - Math.Sign(e.Delta) * 3, 0, max);
		if(top == _TopIndex) return;

		_TopIndex = top;
		Invalidate();
		_SelectionChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { _BoldFont?.Dispose(); }
		base.Dispose(disposing);
	}
}
