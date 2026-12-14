namespace Robbiblubber.Data.Databases.PlugIns;

using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class defines a panel that a plug-in adds to the SQL windows (see <see cref="IPlugInHost.AddPanel"/>).</summary>
/// <remarks><para>Every SQL window creates its own instance of the panel's control when the panel is shown for the first time, and
///          disposes it when the window is closed. The control is shown either as a tab of the window (docked) or in a window of
///          its own that the SQL window owns. The user moves it between the two with the context menu of the tab and the system
///          menu of the window, and shows or hides it in the View menu.</para>
///          <para><see cref="Position"/> and <see cref="IsDocked"/> apply to all SQL windows; the application saves them, and the
///          plug-in can change them, for example from its options. Whether the panel is shown is decided per window; a new
///          window shows it if it was shown when the user last switched it.</para></remarks>
public sealed partial class PlugInPanel
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of valid keys.</summary>
	[GeneratedRegex(@"^[A-Za-z0-9_.\-]+$", RegexOptions.CultureInvariant)]
	private static partial Regex _KeyPattern();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the control of the panel.</summary>
	private readonly Func<IPlugInWindow, object> _Create;


	/// <summary>Position of the tab.</summary>
	private PlugInPanelPosition _Position = PlugInPanelPosition.AFTER_SCRIPTS;


	/// <summary>Determines if the panel is shown as a tab.</summary>
	private bool _Docked = true;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Key of the panel; letters, digits, '_', '.' and '-'. It identifies the saved state of the panel, so it
	///                   should contain the name of the plug-in, for example <c>acme.notes</c>.</param>
	/// <param name="text">Text of the tab, the window and the View menu item; it can contain an access key (&amp;).</param>
	/// <param name="create">Creates the control of the panel for a SQL window. In rqoon it returns a
	///                      <c>System.Windows.Forms.Control</c>; the window disposes it.</param>
	/// <exception cref="ArgumentException">Thrown when the key is not valid or the text is empty.</exception>
	public PlugInPanel(string key, string text, Func<IPlugInWindow, object> create)
	{
		ArgumentNullException.ThrowIfNull(key);
		ArgumentException.ThrowIfNullOrWhiteSpace(text);
		ArgumentNullException.ThrowIfNull(create);
		if(!_KeyPattern().IsMatch(key)) { throw new ArgumentException($"\"{key}\" is not a valid panel key.", nameof(key)); }

		Key = key;
		DefaultText = text;
		_Create = create;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when <see cref="Position"/> or <see cref="IsDocked"/> has changed.</summary>
	public event EventHandler? Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of the panel.</summary>
	public string Key
	{
		get;
	}


	/// <summary>Gets the text of the panel in English.</summary>
	public string DefaultText
	{
		get;
	}


	/// <summary>Gets the localization symbol of the text, NULL if the text is not localized.</summary>
	public string? Symbol
	{
		get; init;
	}


	/// <summary>Gets the text of the panel in the current language.</summary>
	public string Text
	{
		get { return ((Symbol is null) ? DefaultText : Symbol.LookUp(DefaultText)); }
	}


	/// <summary>Gets the shortcut of the View menu item that shows and hides the panel, for example <c>Ctrl+Shift+J</c>; NULL for
	///          none.</summary>
	/// <remarks>A shortcut that is not valid or used already is ignored, and a warning is added to the plug-in entry.</remarks>
	public string? Shortcut
	{
		get; init;
	}


	/// <summary>Gets if the panel is shown in new windows before the user has shown or hidden it.</summary>
	public bool ShowByDefault
	{
		get; init;
	}


	/// <summary>Gets the entry of the plug-in that has added the panel, NULL if it is not known.</summary>
	public PlugInEntry? Entry
	{
		get; internal set;
	}


	/// <summary>Gets or sets where the tab is shown while the panel is docked.</summary>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not defined.</exception>
	public PlugInPanelPosition Position
	{
		get { return _Position; }
		set
		{
			if(!Enum.IsDefined(value)) { throw new ArgumentOutOfRangeException(nameof(value)); }
			if(_Position == value) return;

			_Position = value;
			_OnChanged();
		}
	}


	/// <summary>Gets or sets if the panel is shown as a tab; otherwise it is shown in a window of its own.</summary>
	public bool IsDocked
	{
		get { return _Docked; }
		set
		{
			if(_Docked == value) return;

			_Docked = value;
			_OnChanged();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the control of the panel for a SQL window.</summary>
	/// <param name="window">Window.</param>
	/// <returns>Returns the control.</returns>
	public object CreateControl(IPlugInWindow window)
	{
		ArgumentNullException.ThrowIfNull(window);
		return (_Create(window) ?? throw new InvalidOperationException($"The panel \"{Key}\" has not created a control."));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Raises the <see cref="Changed"/> event.</summary>
	private void _OnChanged()
	{
		Changed?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Text.Replace("&&", "\0").Replace("&", string.Empty).Replace("\0", "&");
	}
}
