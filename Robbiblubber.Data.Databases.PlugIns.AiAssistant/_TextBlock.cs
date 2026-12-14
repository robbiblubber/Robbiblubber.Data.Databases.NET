namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;



/// <summary>This control shows a text block of a message: read-only, wrapped, with bold text, headings and inline code.</summary>
/// <remarks>The control takes the height of its text (<see cref="RichTextBox.ContentsResized"/>) and raises
///          <see cref="_HeightChanged"/>; links to web pages open in the browser.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TextBlock: RichTextBox
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Message EM_REQUESTRESIZE.</summary>
	private const int _EM_REQUESTRESIZE = 0x0441;

	/// <summary>Message WM_SETREDRAW.</summary>
	private const int _WM_SETREDRAW = 0x000B;

	/// <summary>Message WM_MOUSEWHEEL.</summary>
	private const int _WM_MOUSEWHEEL = 0x020A;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Text shown, NULL before a text has been set.</summary>
	private string? _Shown = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	internal _TextBlock(): base()
	{
		BorderStyle = BorderStyle.None;
		ReadOnly = true;
		ScrollBars = RichTextBoxScrollBars.None;
		WordWrap = true;
		DetectUrls = true;
		TabStop = false;
		Margin = new Padding(0);
		Height = 20;

		ContentsResized += _TextBlock_ContentsResized;
		LinkClicked += _TextBlock_LinkClicked;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the height has been changed to fit the text.</summary>
	internal event EventHandler? _HeightChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sends a message to a window.</summary>
	/// <param name="hWnd">Window handle.</param>
	/// <param name="msg">Message.</param>
	/// <param name="wParam">First parameter.</param>
	/// <param name="lParam">Second parameter.</param>
	/// <returns>Returns the result of the message.</returns>
	[DllImport("user32.dll")]
	private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);


	/// <summary>Gets a color without transparency.</summary>
	/// <param name="color">Color.</param>
	/// <returns>Returns the color, the window background if it is transparent.</returns>
	private static Color _Opaque(Color color)
	{
		return ((color.A == 255) ? color : SystemColors.Window);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Passes a turn of the mouse wheel on to the scrolling container of a control, so that the messages scroll wherever
	///          the mouse is.</summary>
	/// <param name="control">Control that has got the message.</param>
	/// <param name="m">Message.</param>
	/// <returns>Returns TRUE if the message has been passed on, FALSE if it is not a turn of the wheel or there is no scrolling
	///          container.</returns>
	internal static bool _ForwardWheel(Control control, ref Message m)
	{
		if(m.Msg != _WM_MOUSEWHEEL) { return false; }

		for(Control? i = control.Parent; i is not null; i = i.Parent)
		{
			if((i is ScrollableControl scrollable) && scrollable.AutoScroll)
			{
				SendMessage(i.Handle, m.Msg, m.WParam, m.LParam);
				return true;
			}
		}
		return false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a text.</summary>
	/// <param name="text">Text of a text block (<see cref="_Markdown._Format"/>).</param>
	internal void _SetText(string text)
	{
		if(text == _Shown) return;
		_Shown = text;

		Font normal = Font;
		using Font bold = new(normal, FontStyle.Bold);
		using Font heading = new(normal.FontFamily, (normal.Size * 1.15F), FontStyle.Bold);
		using Font code = new(FontFamily.GenericMonospace, normal.Size);

		bool redraw = IsHandleCreated;
		if(redraw) { SendMessage(Handle, _WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero); }

		Clear();
		foreach(_Markdown._Run i in _Markdown._Format(text))
		{
			SelectionStart = TextLength;
			SelectionLength = 0;
			SelectionFont = i._Style switch
			{
				_Markdown._RunStyle.BOLD => bold,
				_Markdown._RunStyle.HEADING => heading,
				_Markdown._RunStyle.CODE => code,
				_ => normal
			};
			AppendText(i._Text);
		}
		SelectionStart = 0;
		SelectionLength = 0;

		if(redraw)
		{
			SendMessage(Handle, _WM_SETREDRAW, (IntPtr) 1, IntPtr.Zero);
			Invalidate();
		}
		_RequestResize();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Asks the control for the height of its text.</summary>
	private void _RequestResize()
	{
		if(IsHandleCreated) { SendMessage(Handle, _EM_REQUESTRESIZE, IntPtr.Zero, IntPtr.Zero); }
	}


	/// <summary>Gets the background of the parents: the first one that is not transparent.</summary>
	/// <returns>Returns the color.</returns>
	private Color _GetParentBackColor()
	{
		for(Control? i = Parent; i is not null; i = i.Parent)
		{
			if(i.BackColor.A == 255) { return i.BackColor; }
		}
		return SystemColors.Window;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] RichTextBox                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The text block has the background of its parent, so that the text stands on the background of the chat; the theme
	///          would give it the colors of an input field. A transparent background (for example of a tab page while the panel is
	///          docked again) is not possible for a RichTextBox; then the first opaque background of the parents is taken.</remarks>
	public override Color BackColor
	{
		get { return base.BackColor; }
		set { base.BackColor = ((Parent is null) ? _Opaque(value) : _GetParentBackColor()); }
	}


	/// <inheritdoc/>
	protected override void OnParentBackColorChanged(EventArgs e)
	{
		base.OnParentBackColorChanged(e);
		if(Parent is not null) { base.BackColor = _GetParentBackColor(); }
	}


	/// <inheritdoc/>
	protected override void OnParentChanged(EventArgs e)
	{
		base.OnParentChanged(e);
		if(Parent is not null) { base.BackColor = _GetParentBackColor(); }
	}


	/// <inheritdoc/>
	/// <remarks>The text is formatted again with the new font, for example when the chat is zoomed.</remarks>
	protected override void OnFontChanged(EventArgs e)
	{
		base.OnFontChanged(e);
		if(_Shown is not string text) return;

		_Shown = null;
		_SetText(text);
	}


	/// <inheritdoc/>
	protected override void WndProc(ref Message m)
	{
		if(_ForwardWheel(this, ref m)) return;
		base.WndProc(ref m);
	}


	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		_RequestResize();
	}


	/// <inheritdoc/>
	protected override void OnSizeChanged(EventArgs e)
	{
		base.OnSizeChanged(e);
		_RequestResize();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Takes the height of the text.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TextBlock_ContentsResized(object? sender, ContentsResizedEventArgs e)
	{
		int height = (e.NewRectangle.Height + 2);
		if(height == Height) return;

		Height = height;
		_HeightChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Opens a link to a web page in the browser.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _TextBlock_LinkClicked(object? sender, LinkClickedEventArgs e)
	{
		if(!Uri.TryCreate(e.LinkText, UriKind.Absolute, out Uri? uri) || ((uri.Scheme != Uri.UriSchemeHttp) && (uri.Scheme != Uri.UriSchemeHttps))) return;

		try
		{
			Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true })?.Dispose();
		}
		catch(Exception) {}
	}
}
