namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Runtime.Versioning;



/// <summary>This class implements a rating with five stars.</summary>
/// <remarks><para>A click on a star sets the rating, a click on the star of the current rating removes it (0). The keyboard works
///          too: Left and Right (or Down and Up) change the rating by one star, the digits 0 to 5 set it, Home and Delete remove it,
///          End sets five stars.</para>
///          <para>While the mouse is over the control the stars up to the mouse are shown filled.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _StarRating: Control
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of stars.</summary>
	internal const int _MAX = 5;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Color of filled stars.</summary>
	private static readonly Color _FilledColor = Color.FromArgb(240, 170, 0);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Rating.</summary>
	private int _Value;

	/// <summary>Star under the mouse (1 to 5), 0 if the mouse is not over a star.</summary>
	private int _Hover;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	internal _StarRating(): base()
	{
		SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint |
				 ControlStyles.Selectable | ControlStyles.StandardClick, true);
		TabStop = true;
		Cursor = Cursors.Hand;
		AccessibleRole = AccessibleRole.Slider;
		Size = GetPreferredSize(Size.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the rating has changed.</summary>
	internal event EventHandler? _ValueChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the rating: 1 to 5 stars, 0 if there is none.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal int _Rating
	{
		get { return _Value; }
		set
		{
			value = Math.Clamp(value, 0, _MAX);
			if(value == _Value) { return; }

			_Value = value;
			AccessibleDescription = value.ToString();
			Invalidate();
			_ValueChanged?.Invoke(this, EventArgs.Empty);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the width of a star.</summary>
	/// <returns>Returns the width in pixels.</returns>
	private int _GetCellWidth()
	{
		return Math.Max(16, (int) Math.Round(Font.Height * 1.6));
	}


	/// <summary>Gets the star at a point.</summary>
	/// <param name="location">Point in client coordinates.</param>
	/// <returns>Returns the star (1 to 5), 0 if there is none at the point.</returns>
	private int _GetStar(Point location)
	{
		if((location.X < 0) || (location.Y < 0) || (location.Y >= Height)) { return 0; }

		int rval = ((location.X / _GetCellWidth()) + 1);
		return ((rval > _MAX) ? 0 : rval);
	}


	/// <summary>Sets the star under the mouse.</summary>
	/// <param name="star">Star, 0 for none.</param>
	private void _SetHover(int star)
	{
		if(star == _Hover) { return; }

		_Hover = star;
		Invalidate();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Changes the rating with a key.</summary>
	/// <param name="keyData">Key with modifiers.</param>
	/// <returns>Returns TRUE if the key changes the rating (even if it stays the same), FALSE for other keys.</returns>
	internal bool _ProcessKey(Keys keyData)
	{
		int? value = keyData switch
		{
			Keys.Left or Keys.Down => (_Value - 1),
			Keys.Right or Keys.Up => (_Value + 1),
			Keys.Home or Keys.Delete or Keys.Back => 0,
			Keys.End => _MAX,
			>= Keys.D0 and <= Keys.D5 => (keyData - Keys.D0),
			>= Keys.NumPad0 and <= Keys.NumPad5 => (keyData - Keys.NumPad0),
			_ => null
		};
		if(value is not int v) { return false; }

		_Rating = v;
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Control                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Size GetPreferredSize(Size proposedSize)
	{
		int cell = _GetCellWidth();
		return new Size((cell * _MAX) + 2, cell + 2);
	}


	/// <inheritdoc/>
	protected override void OnFontChanged(EventArgs e)
	{
		base.OnFontChanged(e);
		Size = GetPreferredSize(Size.Empty);
	}


	/// <inheritdoc/>
	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);

		int cell = _GetCellWidth();
		int shown = ((_Hover > 0) ? _Hover : _Value);
		using Font font = new("Segoe UI Symbol", (cell * 0.62F), FontStyle.Regular, GraphicsUnit.Pixel);
		for(int i = 1; i <= _MAX; i++)
		{
			Rectangle r = new(((i - 1) * cell) + 1, 1, cell, cell);
			TextRenderer.DrawText(e.Graphics, ((i <= shown) ? "★" : "☆"), font, r, ((i <= shown) ? _FilledColor : (Enabled ? ForeColor : SystemColors.GrayText)),
								  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
		}
		if(Focused && ShowFocusCues)
		{
			ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(0, 0, ((cell * Math.Max(1, _Value)) + 2), (cell + 2)), ForeColor, BackColor);
		}
	}


	/// <inheritdoc/>
	protected override void OnMouseMove(MouseEventArgs e)
	{
		base.OnMouseMove(e);
		_SetHover(_GetStar(e.Location));
	}


	/// <inheritdoc/>
	protected override void OnMouseLeave(EventArgs e)
	{
		base.OnMouseLeave(e);
		_SetHover(0);
	}


	/// <inheritdoc/>
	protected override void OnMouseDown(MouseEventArgs e)
	{
		base.OnMouseDown(e);
		if(e.Button != MouseButtons.Left) { return; }

		Focus();
		int star = _GetStar(e.Location);
		if(star > 0) { _Rating = ((star == _Value) ? 0 : star); }
	}


	/// <inheritdoc/>
	protected override bool IsInputKey(Keys keyData)
	{
		return ((keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down) || base.IsInputKey(keyData));
	}


	/// <inheritdoc/>
	protected override void OnKeyDown(KeyEventArgs e)
	{
		base.OnKeyDown(e);
		if(_ProcessKey(e.KeyData)) { e.Handled = true; }
	}


	/// <inheritdoc/>
	protected override void OnGotFocus(EventArgs e)
	{
		base.OnGotFocus(e);
		Invalidate();
	}


	/// <inheritdoc/>
	protected override void OnLostFocus(EventArgs e)
	{
		base.OnLostFocus(e);
		Invalidate();
	}


	/// <inheritdoc/>
	protected override void OnEnabledChanged(EventArgs e)
	{
		base.OnEnabledChanged(e);
		Invalidate();
	}
}
