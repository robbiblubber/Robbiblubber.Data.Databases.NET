namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>The application that loads plug-ins implements this interface; plug-ins use it to register what they offer.</summary>
/// <remarks>Further members are added in later versions of the plug-in interface; plug-ins built against a newer version are
///          not loaded (see <see cref="PlugInManager.IsCompatible"/>).</remarks>
public interface IPlugInHost
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when a SQL window has been opened, before it is shown.</summary>
	/// <remarks>A plug-in can subscribe to the events of the window here, for example to follow the runs of a window
	///          (<see cref="IPlugInWindow.RunCompleted"/>) before its panel has been shown. The event is raised on the thread of the
	///          window. The shell has no windows and never raises it.</remarks>
	public event EventHandler<PlugInWindowEventArgs>? WindowOpened;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the application: <c>rqoon</c> or <c>rqsh</c>.</summary>
	public string ApplicationName { get; }


	/// <summary>Gets the version of the application.</summary>
	public Version ApplicationVersion { get; }


	/// <summary>Gets the directory for settings of plug-ins: <c>plugins</c> in the user configuration directory of rqoon.</summary>
	/// <remarks>The directory is shared by rqoon and the shell and by all plug-ins; it may not exist yet. Every plug-in uses a file
	///          name of its own.</remarks>
	public string ConfigurationDirectory { get; }


	/// <summary>Gets if the application has windows: TRUE in rqoon, FALSE in the shell.</summary>
	/// <remarks>Only hosts with windows load the extensions of plug-ins (<see cref="PlugInExtensionAttribute"/>). The default
	///          implementation returns FALSE.</remarks>
	public bool HasWindows
	{
		get { return false; }
	}


	/// <summary>Gets the directory of the help of the application, NULL if it has none (the shell).</summary>
	/// <remarks>A plug-in can read the help, for example to answer questions about the application.</remarks>
	public string? HelpDirectory { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a client command that every interpreter offers, for example <c>/guid</c>.</summary>
	/// <param name="factory">Factory that creates the command for the client command prefix of a language, for example
	///                       <c>/</c>.</param>
	/// <remarks>Interpreters created later offer the command. A command whose name the interpreter already has is ignored.</remarks>
	public void AddClientCommand(Func<string, ISqlClientCommand> factory);


	/// <summary>Adds a command to a menu of the main menu.</summary>
	/// <param name="menu">Menu.</param>
	/// <param name="command">Command.</param>
	/// <remarks>The shell has no menus and ignores the command.</remarks>
	public void AddMenuCommand(PlugInMenu menu, PlugInCommand command);


	/// <summary>Adds options of the plug-in, which rqoon shows on a tab of its settings window.</summary>
	/// <param name="options">Options; the host loads their saved values before the method returns.</param>
	/// <param name="providerKey">Key of a provider type, for options that apply only to connections of that type: the tab is
	///                           shown only in windows of such connections. NULL for options that apply to all connections; the
	///                           tab is always shown.</param>
	/// <remarks><para>The options are saved in <see cref="DbOptionsStore"/> under the name of the plug-in (section
	///          <see cref="DbOptionsStore.PLUGINS"/>); a plug-in adds options once. The tab shows the settings of the options (see
	///          <see cref="DbOptions.Settings"/>) and is titled with <see cref="DbOptions.Text"/> or the name of the plug-in.</para>
	///          <para>The plug-in keeps the instance and reads it when it needs the values; rqoon changes it when the settings are
	///          confirmed. The shell loads the options, but does not show them.</para></remarks>
	public void AddOptions(DbOptions options, string? providerKey = null);


	/// <summary>Adds options of the plug-in with an editor of its own, which rqoon shows on a tab of its settings window.</summary>
	/// <param name="options">Options; the host loads their saved values before the method returns.</param>
	/// <param name="createEditor">Creates the editor each time the settings window is opened. In rqoon it returns a
	///                            <c>Robbiblubber.Data.Databases.Controls.IOptionsEditor</c>; the settings window disposes it. If
	///                            it fails or returns something else, the settings are shown as by
	///                            <see cref="AddOptions(DbOptions, string?)"/> and a warning is added to the plug-in.</param>
	/// <param name="providerKey">Key of a provider type, NULL for options that apply to all connections.</param>
	/// <remarks>See <see cref="AddOptions(DbOptions, string?)"/>.</remarks>
	public void AddOptions(DbOptions options, Func<object> createEditor, string? providerKey = null);


	/// <summary>Adds a panel to the SQL windows, for example a chat.</summary>
	/// <param name="panel">Panel.</param>
	/// <remarks>rqoon sets the saved position of the panel (<see cref="PlugInPanel.Position"/>, <see cref="PlugInPanel.IsDocked"/>)
	///          when the plug-ins have been loaded, and saves it when it changes. The View menu of every SQL window gets an item
	///          that shows and hides the panel. The shell has no windows and ignores the panel.</remarks>
	/// <exception cref="ArgumentException">Thrown when a panel with the key has been added already.</exception>
	public void AddPanel(PlugInPanel panel);


	/// <summary>Adds a command to a menu.</summary>
	/// <param name="path">Path of the menu, for example <c>data/export</c> (see <see cref="PlugInMenuPaths"/>).</param>
	/// <param name="command">Command.</param>
	/// <remarks><para>Menus are shared: the commands of all plug-ins for a path are in the same menu, separated by plug-in.</para>
	///          <para>Menus that neither the application nor a plug-in defines (<see cref="DefineMenu"/>) are shown with the last
	///          segment of their path as text, and the plug-in list shows a warning. The shell has no menus and ignores the
	///          command.</para></remarks>
	/// <exception cref="ArgumentException">Thrown when the path is not valid.</exception>
	public void AddMenuCommand(string path, PlugInCommand command);


	/// <summary>Defines a menu, so that commands can be added to it.</summary>
	/// <param name="path">Path of the menu, for example <c>data/export/xml</c> for a submenu of Data &gt; Export or <c>mytool</c>
	///                    for a menu in the main menu (see <see cref="PlugInMenuPaths"/>).</param>
	/// <param name="text">Menu text, with <c>&amp;</c> before the mnemonic; the default text if a symbol is given.</param>
	/// <param name="symbol">Localization symbol of the menu text, NULL to use the text.</param>
	/// <remarks>A menu that the application or another plug-in has defined already keeps its text; the plug-ins share it. Parent
	///          menus that are not defined are defined with the last segment of their path as text.</remarks>
	/// <exception cref="ArgumentException">Thrown when the path is not valid.</exception>
	public void DefineMenu(string path, string text, string? symbol = null);
}
