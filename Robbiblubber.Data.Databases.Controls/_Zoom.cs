namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class provides the zoom factors of the editor, the text output and the tables.</summary>
/// <remarks>Ctrl and the mouse wheel change the factor by <see cref="_STEP"/> per notch, Ctrl+0 resets it to 1.</remarks>
[SupportedOSPlatform("windows")]
internal static class _Zoom
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Smallest zoom factor.</summary>
	internal const float _MIN = .5f;

	/// <summary>Largest zoom factor.</summary>
	internal const float _MAX = 4f;

	/// <summary>Change of the zoom factor per notch of the mouse wheel.</summary>
	internal const float _STEP = .1f;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Limits a zoom factor to <see cref="_MIN"/> to <see cref="_MAX"/> and rounds it to tenths.</summary>
	/// <param name="zoom">Zoom factor.</param>
	/// <returns>Returns the zoom factor, 1 for an invalid value.</returns>
	internal static float _Clamp(float zoom)
	{
		if(float.IsNaN(zoom) || float.IsInfinity(zoom)) { return 1f; }
		return (float) Math.Round(Math.Clamp(zoom, _MIN, _MAX), 1);
	}


	/// <summary>Gets the zoom factor after the mouse wheel has been turned.</summary>
	/// <param name="zoom">Current zoom factor.</param>
	/// <param name="delta">Delta of the mouse wheel.</param>
	/// <returns>Returns the new zoom factor.</returns>
	internal static float _Wheel(float zoom, int delta)
	{
		int notches = (delta / SystemInformation.MouseWheelScrollDelta);
		if(notches == 0) { notches = Math.Sign(delta); }
		return _Clamp(zoom + (notches * _STEP));
	}


	/// <summary>Determines if a key resets the zoom factor: Ctrl+0.</summary>
	/// <param name="keyData">Key data.</param>
	/// <returns>Returns TRUE if the key resets the zoom factor, otherwise returns FALSE.</returns>
	internal static bool _IsReset(Keys keyData)
	{
		return (keyData is (Keys.Control | Keys.D0) or (Keys.Control | Keys.NumPad0));
	}


	/// <summary>Sets the zoom factor of a text box; the text box keeps it also if its own zoom has been reset, for example by a new
	///          font.</summary>
	/// <param name="box">Text box.</param>
	/// <param name="zoom">Zoom factor.</param>
	internal static void _Apply(RichTextBox box, float zoom)
	{
		if(box.IsDisposed) return;

		// the text box ignores a factor it believes to have already
		box.ZoomFactor = ((zoom == 1f) ? 1.5f : 1f);
		box.ZoomFactor = zoom;
	}


	/// <summary>Handles the mouse wheel in a text box: with Ctrl, the zoom factor is changed instead of the text box zooming
	///          itself.</summary>
	/// <param name="e">Event arguments.</param>
	/// <param name="zoom">Current zoom factor.</param>
	/// <returns>Returns the new zoom factor, NULL if Ctrl is not pressed.</returns>
	internal static float? _HandleWheel(MouseEventArgs e, float zoom)
	{
		if((Control.ModifierKeys & Keys.Control) != Keys.Control) { return null; }

		if(e is HandledMouseEventArgs handled) { handled.Handled = true; }
		return _Wheel(zoom, e.Delta);
	}
}
