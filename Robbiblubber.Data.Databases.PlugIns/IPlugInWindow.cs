namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>The application passes this interface to plug-in panels (see <see cref="PlugInPanel"/>): it represents a SQL window
///          for as long as the window is open.</summary>
/// <remarks>Members are used and events are raised on the thread of the window.</remarks>
public interface IPlugInWindow
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the window has been connected to another connection or the state of its connection has changed.</summary>
	public event EventHandler? ConnectionChanged;


	/// <summary>Occurs when another script tab has been selected.</summary>
	public event EventHandler? ScriptTabChanged;


	/// <summary>Occurs when a script, a statement or an explanation has been executed in a script tab of the window, by the user
	///          or by a plug-in (<see cref="IPlugInContext.RunInScriptTabAsync"/>).</summary>
	public event EventHandler<PlugInRunEventArgs>? RunCompleted;


	/// <summary>Occurs when the window is closed; the panels are disposed afterwards.</summary>
	public event EventHandler? Closed;


	/// <summary>Occurs when the text, the cursor or the selection of the editor of the current script tab has changed.</summary>
	/// <remarks>The event is raised often, for every key; handlers should do little or defer their work. Windows that do not
	///          support it never raise it.</remarks>
	public event EventHandler? EditorChanged
	{
		add {}
		remove {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the window, as owner of windows of the plug-in: in rqoon a <c>System.Windows.Forms.Form</c>.</summary>
	public object Owner { get; }


	/// <summary>Gets the name of the connection of the window, NULL if the window has no connection.</summary>
	public string? ConnectionName { get; }


	/// <summary>Gets the key of the connection: it identifies the connection across sessions, for example for data the plug-in
	///          keeps per connection. NULL if the window has no connection.</summary>
	/// <remarks>The key does not contain the connection string or secrets.</remarks>
	public string? ConnectionKey { get; }


	/// <summary>Gets if the window is connected.</summary>
	public bool IsConnected { get; }


	/// <summary>Gets the SQL language of the connection, NULL if the window has no connection.</summary>
	public ISqlLanguage? Language { get; }


	/// <summary>Gets the display name of the provider type of the connection, for example <c>PostgreSQL</c>; NULL if the window
	///          has no connection.</summary>
	public string? ProviderName { get; }


	/// <summary>Gets if the window has been closed.</summary>
	public bool IsClosed { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a context for the current state of the window, as for a command of the main menu.</summary>
	/// <returns>Returns the context.</returns>
	public IPlugInContext CreateContext();


	/// <summary>Gets if a script tab of the window executes its statements with an interpreter, for example to find the window in
	///          which a client command runs.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <returns>Returns TRUE if the interpreter belongs to the window, otherwise returns FALSE.</returns>
	public bool UsesInterpreter(ISqlInterpreter interpreter);


	/// <summary>Gets if a panel is shown in the window.</summary>
	/// <param name="key">Key of the panel.</param>
	/// <returns>Returns TRUE if the panel is shown, otherwise returns FALSE.</returns>
	public bool IsPanelVisible(string key);


	/// <summary>Shows a panel and selects its tab or activates its window.</summary>
	/// <param name="key">Key of the panel.</param>
	/// <returns>Returns the control of the panel, NULL if there is no panel with the key.</returns>
	public object? ShowPanel(string key);


	/// <summary>Hides a panel.</summary>
	/// <param name="key">Key of the panel.</param>
	public void HidePanel(string key);
}
