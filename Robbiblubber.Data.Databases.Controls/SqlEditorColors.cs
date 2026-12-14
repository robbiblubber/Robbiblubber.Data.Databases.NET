namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the color table of an <see cref="SqlEditor"/>: the syntax colors and the backgrounds of the
///          current statement and of matching parentheses.</summary>
/// <remarks><para>The table consists of a <see cref="ControlColorTable.Theme"/> and optional overrides of single colors. A color
///          that is <see cref="Color.Empty"/> is taken from the theme: plain text uses the text color of the theme, the syntax colors
///          have one set for light and one for dark themes.</para>
///          <para>Overrides can be set for all themes with the color properties, or separately for light and dark themes with
///          <see cref="SetThemeColor"/>. An override for the kind of the effective theme takes precedence over an override for all
///          themes.</para></remarks>
[SupportedOSPlatform("windows")]
public sealed class SqlEditorColors: ControlColorTable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of color slots.</summary>
	private const int _SLOTS = 15;

	/// <summary>Offset of the overrides for light themes.</summary>
	private const int _LIGHT_OFFSET = _SLOTS;

	/// <summary>Offset of the overrides for dark themes.</summary>
	private const int _DARK_OFFSET = (2 * _SLOTS);

	/// <summary>Share of the selection color in the default background color of the current statement.</summary>
	private const double _STATEMENT_SHARE = 0.14;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Colors of the slots in light themes; <see cref="Color.Empty"/> for colors that are derived from the theme.</summary>
	private static readonly Color[] _Light =
	[
		Color.Empty,
		_Rgb(0x0000FF),
		_Rgb(0x2B91AF),
		_Rgb(0x795E26),
		_Rgb(0x001080),
		_Rgb(0xA31515),
		_Rgb(0x098658),
		_Rgb(0x008000),
		_Rgb(0xB34700),
		_Rgb(0x505050),
		_Rgb(0xAF00DB),
		_Rgb(0xE51400),
		Color.Empty,
		_Rgb(0xC6DDF5),
		_Rgb(0xF8C8C8)
	];

	/// <summary>Colors of the slots in dark themes; <see cref="Color.Empty"/> for colors that are derived from the theme.</summary>
	private static readonly Color[] _Dark =
	[
		Color.Empty,
		_Rgb(0x569CD6),
		_Rgb(0x4EC9B0),
		_Rgb(0xDCDCAA),
		_Rgb(0x9CDCFE),
		_Rgb(0xCE9178),
		_Rgb(0xB5CEA8),
		_Rgb(0x6A9955),
		_Rgb(0xD7BA7D),
		_Rgb(0xB4B4B4),
		_Rgb(0xC586C0),
		_Rgb(0xF44747),
		Color.Empty,
		_Rgb(0x2E4A62),
		_Rgb(0x5A1D1D)
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the internal slot of the override for light or dark themes.</summary>
	/// <param name="slot">Color slot.</param>
	/// <param name="dark">Determines if the override for dark themes is returned.</param>
	/// <returns>Returns the internal slot.</returns>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the slot is not defined.</exception>
	private static int _GetThemeSlot(SqlEditorColorSlot slot, bool dark)
	{
		if(((int) slot < 0) || ((int) slot >= _SLOTS)) { throw new ArgumentOutOfRangeException(nameof(slot)); }
		return ((int) slot + (dark ? _DARK_OFFSET : _LIGHT_OFFSET));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public SqlEditorColors(): base(3 * _SLOTS)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override Color _GetThemeColor(Theme theme, int slot)
	{
		if(slot >= _SLOTS) { return Color.Empty; }
		if(slot == (int) SqlEditorColorSlot.TEXT) { return theme[ThemeColor.FIELD_TEXT]; }

		if(slot == (int) SqlEditorColorSlot.CURRENT_STATEMENT)
		{
			Color b = theme[ThemeColor.FIELD_BACK], h = theme[ThemeColor.SELECTION_BACK];
			return Color.FromArgb((int) Math.Round(b.R + ((h.R - b.R) * _STATEMENT_SHARE)),
								  (int) Math.Round(b.G + ((h.G - b.G) * _STATEMENT_SHARE)),
								  (int) Math.Round(b.B + ((h.B - b.B) * _STATEMENT_SHARE)));
		}
		return (theme.IsDark ? _Dark : _Light)[slot];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the effective color of a slot.</summary>
	/// <param name="slot">Color slot.</param>
	/// <returns>Returns the override for the kind of the effective theme if it is set, otherwise the override for all themes if
	///          it is set, otherwise the color of the theme.</returns>
	internal Color _Get(SqlEditorColorSlot slot)
	{
		Color rval = _GetValue(_GetThemeSlot(slot, EffectiveTheme.IsDark));
		return (rval.IsEmpty ? _GetEffective((int) slot) : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the color of plain text: unquoted names that are no keywords, data types or functions.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the text color of the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The color of plain text. Empty uses the text color of the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color TextColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.TEXT); }
		set { _SetValue((int) SqlEditorColorSlot.TEXT, value); }
	}


	/// <summary>Gets or sets the color of keywords.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The color of keywords. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color KeywordColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.KEYWORD); }
		set { _SetValue((int) SqlEditorColorSlot.KEYWORD, value); }
	}


	/// <summary>Gets or sets the color of data types.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The color of data types. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color DataTypeColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.DATA_TYPE); }
		set { _SetValue((int) SqlEditorColorSlot.DATA_TYPE, value); }
	}


	/// <summary>Gets or sets the color of function names.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The color of function names. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color FunctionColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.FUNCTION); }
		set { _SetValue((int) SqlEditorColorSlot.FUNCTION, value); }
	}


	/// <summary>Gets or sets the color of quoted names, for example <c>"Order Items"</c>.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The color of quoted names. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color QuotedIdentifierColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.QUOTED_IDENTIFIER); }
		set { _SetValue((int) SqlEditorColorSlot.QUOTED_IDENTIFIER, value); }
	}


	/// <summary>Gets or sets the color of string literals.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The color of string literals. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color StringColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.STRING); }
		set { _SetValue((int) SqlEditorColorSlot.STRING, value); }
	}


	/// <summary>Gets or sets the color of numeric and binary literals.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The color of numeric and binary literals. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color NumberColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.NUMBER); }
		set { _SetValue((int) SqlEditorColorSlot.NUMBER, value); }
	}


	/// <summary>Gets or sets the color of comments.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The color of comments. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color CommentColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.COMMENT); }
		set { _SetValue((int) SqlEditorColorSlot.COMMENT, value); }
	}


	/// <summary>Gets or sets the color of parameters, for example <c>:name</c> or <c>?</c>.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The color of parameters. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color ParameterColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.PARAMETER); }
		set { _SetValue((int) SqlEditorColorSlot.PARAMETER, value); }
	}


	/// <summary>Gets or sets the color of operators, parentheses and delimiters.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The color of operators, parentheses and delimiters. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color OperatorColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.OPERATOR); }
		set { _SetValue((int) SqlEditorColorSlot.OPERATOR, value); }
	}


	/// <summary>Gets or sets the color of client commands, for example <c>/transactions on</c>.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The color of client commands. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color ClientCommandColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.CLIENT_COMMAND); }
		set { _SetValue((int) SqlEditorColorSlot.CLIENT_COMMAND, value); }
	}


	/// <summary>Gets or sets the color of invalid text, for example an unterminated string.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")]
	[Description("The color of invalid text, for example an unterminated string. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color ErrorColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.ERROR); }
		set { _SetValue((int) SqlEditorColorSlot.ERROR, value); }
	}


	/// <summary>Gets or sets the background color of the current statement.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, a color between the field background and the selection color of the
	///          <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The background color of the current statement. Empty uses a color derived from the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color CurrentStatementColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.CURRENT_STATEMENT); }
		set { _SetValue((int) SqlEditorColorSlot.CURRENT_STATEMENT, value); }
	}


	/// <summary>Gets or sets the background color of a pair of matching parentheses.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The background color of a pair of matching parentheses. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color MatchingBraceColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.MATCHING_BRACE); }
		set { _SetValue((int) SqlEditorColorSlot.MATCHING_BRACE, value); }
	}


	/// <summary>Gets or sets the background color of a parenthesis without a partner.</summary>
	/// <remarks>If the color is <see cref="Color.Empty"/>, the color for the <see cref="ControlColorTable.Theme"/> is used.</remarks>
	[Category("Appearance")][Description("The background color of a parenthesis without a partner. Empty uses the color for the theme.")]
	[DefaultValue(typeof(Color), "")][NotifyParentProperty(true)]
	public Color UnmatchedBraceColor
	{
		get { return _GetValue((int) SqlEditorColorSlot.UNMATCHED_BRACE); }
		set { _SetValue((int) SqlEditorColorSlot.UNMATCHED_BRACE, value); }
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the color override of a slot for light or dark themes.</summary>
	/// <param name="slot">Color slot.</param>
	/// <param name="dark">Determines if the override for dark themes is returned.</param>
	/// <returns>Returns the color override, <see cref="Color.Empty"/> if it is not set.</returns>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the slot is not defined.</exception>
	public Color GetThemeColor(SqlEditorColorSlot slot, bool dark)
	{
		return _GetValue(_GetThemeSlot(slot, dark));
	}


	/// <summary>Sets the color override of a slot for light or dark themes.</summary>
	/// <param name="slot">Color slot.</param>
	/// <param name="dark">Determines if the override for dark themes is set.</param>
	/// <param name="color">Color, <see cref="Color.Empty"/> to remove the override.</param>
	/// <remarks>The override takes precedence over the override for all themes if the effective theme is of the given kind.</remarks>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the slot is not defined.</exception>
	public void SetThemeColor(SqlEditorColorSlot slot, bool dark, Color color)
	{
		_SetValue(_GetThemeSlot(slot, dark), color);
	}


	/// <summary>Gets the color of a slot that is used if no override is set.</summary>
	/// <param name="slot">Color slot.</param>
	/// <param name="theme">Theme.</param>
	/// <returns>Returns the default color of the slot for the theme.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the theme is NULL.</exception>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the slot is not defined.</exception>
	public Color GetDefaultColor(SqlEditorColorSlot slot, Theme theme)
	{
		ArgumentNullException.ThrowIfNull(theme);
		_GetThemeSlot(slot, false);

		return _GetThemeColor(theme, (int) slot);
	}


	/// <summary>Gets the effective color of a slot.</summary>
	/// <param name="slot">Color slot.</param>
	/// <returns>Returns the override for the kind of the effective theme if it is set, otherwise the override for all themes if
	///          it is set, otherwise the color of the theme.</returns>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the slot is not defined.</exception>
	public Color GetColor(SqlEditorColorSlot slot)
	{
		_GetThemeSlot(slot, false);
		return _Get(slot);
	}
}
