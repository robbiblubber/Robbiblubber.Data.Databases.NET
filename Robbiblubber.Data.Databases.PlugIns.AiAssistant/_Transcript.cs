namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Runtime.Versioning;



/// <summary>This control holds the messages of the chat below each other; the mouse wheel scrolls them, Ctrl and the mouse wheel
///          zoom them.</summary>
/// <remarks><para>The blocks of the messages pass the mouse wheel on to this control (<see cref="_TextBlock._ForwardWheel"/>), so
///          that scrolling and zooming work wherever the mouse is.</para>
///          <para>The control does not scroll when a message gets the focus (<see cref="ScrollToControl"/>): a click in a long
///          message, a link, a notice that is removed or the panel getting the focus again would otherwise scroll to the top of a
///          message or to the beginning of the chat. The chat scrolls only when the user scrolls or the panel scrolls to the
///          end.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _Transcript: FlowLayoutPanel
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	internal _Transcript(): base()
	{
		DoubleBuffered = true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the mouse wheel has been turned with Ctrl; the argument is the number of notches, positive to zoom
	///          in.</summary>
	internal event EventHandler<int>? _Zoom;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] FlowLayoutPanel                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnMouseWheel(MouseEventArgs e)
	{
		if((ModifierKeys & Keys.Control) == Keys.Control)
		{
			if(e is HandledMouseEventArgs handled) { handled.Handled = true; }
			int notches = (e.Delta / SystemInformation.MouseWheelScrollDelta);
			if(notches == 0) { notches = Math.Sign(e.Delta); }
			_Zoom?.Invoke(this, notches);
			return;
		}
		base.OnMouseWheel(e);
	}


	/// <inheritdoc/>
	/// <remarks>Keeps the scroll position: the focused message stays where it is.</remarks>
	protected override Point ScrollToControl(Control activeControl)
	{
		return AutoScrollPosition;
	}
}
