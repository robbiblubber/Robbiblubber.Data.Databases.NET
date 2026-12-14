namespace Robbiblubber.Data.Databases.PlugIns;

using System.Diagnostics;
using System.Reflection;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class implements the host functions that every application offers to plug-ins.</summary>
/// <remarks>Client commands are registered with <see cref="SqlClientCommands"/>; <see cref="Dispose()"/> removes them again.
///          Menu commands are collected in <see cref="MenuCommands"/>; applications with menus show them. Options are loaded from
///          <see cref="DbOptionsStore"/> and collected in <see cref="Options"/>; rqoon shows them in its settings window.
///          Applications derive from this class to offer more.</remarks>
public class PlugInHost: IPlugInHost, IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registrations of client commands.</summary>
	private readonly List<IDisposable> _Registrations = [];

	/// <summary>Menu commands.</summary>
	private readonly List<PlugInMenuCommand> _MenuCommands = [];

	/// <summary>Menu definitions.</summary>
	private readonly List<PlugInMenuDefinition> _MenuDefinitions = [];

	/// <summary>Options added by plug-ins.</summary>
	private readonly List<PlugInOptions> _Options = [];

	/// <summary>Panels added by plug-ins.</summary>
	private readonly List<PlugInPanel> _Panels = [];

	/// <summary>Entries whose plug-ins have been loaded with this host.</summary>
	private readonly List<PlugInEntry> _Entries = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="applicationName">Name of the application.</param>
	/// <param name="applicationVersion">Version of the application, NULL for the version of the entry assembly.</param>
	/// <param name="configurationDirectory">Directory for settings of plug-ins, NULL for <c>plugins</c> in the user configuration
	///                                      directory of rqoon.</param>
	public PlugInHost(string applicationName, Version? applicationVersion = null, string? configurationDirectory = null)
	{
		ArgumentNullException.ThrowIfNull(applicationName);

		ApplicationName = applicationName;
		ApplicationVersion = (applicationVersion ?? Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0));
		ConfigurationDirectory = Path.GetFullPath(configurationDirectory ?? Path.Combine(PathOp.SystemUserConfigurationPath, "robbiblubber.org", "rqoon", PlugInManager.DIRECTORY_NAME));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler<PlugInWindowEventArgs>? WindowOpened;


	/// <summary>Occurs when a plug-in has caused an error that the application has caught (see <see cref="ReportError"/>).</summary>
	/// <remarks>The error has been written to the error log, and the entry has got a warning. The event can be raised on any thread;
	///          applications show a warning, for example.</remarks>
	public event EventHandler<PlugInErrorEventArgs>? Error;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the commands the plug-ins have added to menus, in the order they have been added.</summary>
	public IReadOnlyList<PlugInMenuCommand> MenuCommands
	{
		get { lock(_MenuCommands) { return _MenuCommands.ToArray(); } }
	}


	/// <summary>Gets the menus the plug-ins have defined, in the order they have been defined.</summary>
	public IReadOnlyList<PlugInMenuDefinition> MenuDefinitions
	{
		get { lock(_MenuCommands) { return _MenuDefinitions.ToArray(); } }
	}


	/// <summary>Gets the options the plug-ins have added, in the order they have been added.</summary>
	public IReadOnlyList<PlugInOptions> Options
	{
		get { lock(_MenuCommands) { return _Options.ToArray(); } }
	}


	/// <summary>Gets the panels the plug-ins have added, in the order they have been added.</summary>
	public IReadOnlyList<PlugInPanel> Panels
	{
		get { lock(_MenuCommands) { return _Panels.ToArray(); } }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the entry whose plug-ins are being initialized, NULL if none.</summary>
	internal PlugInEntry? _Entry
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds an entry whose plug-ins have been loaded with this host.</summary>
	/// <param name="entry">Entry.</param>
	internal void _AddEntry(PlugInEntry entry)
	{
		lock(_Entries) { if(!_Entries.Contains(entry)) { _Entries.Add(entry); } }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IPlugInHost                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string ApplicationName
	{
		get;
	}


	/// <inheritdoc/>
	public Version ApplicationVersion
	{
		get;
	}


	/// <inheritdoc/>
	public string ConfigurationDirectory
	{
		get;
	}


	/// <inheritdoc/>
	/// <remarks>rqoon sets it; the default is FALSE.</remarks>
	public bool HasWindows
	{
		get; init;
	}


	/// <inheritdoc/>
	/// <remarks>The application sets the directory before it loads the plug-ins.</remarks>
	public string? HelpDirectory
	{
		get; set;
	}


	/// <inheritdoc/>
	public virtual void AddClientCommand(Func<string, ISqlClientCommand> factory)
	{
		ArgumentNullException.ThrowIfNull(factory);

		IDisposable registration = SqlClientCommands.Register(factory);
		lock(_Registrations) { _Registrations.Add(registration); }
	}


	/// <inheritdoc/>
	public virtual void AddMenuCommand(PlugInMenu menu, PlugInCommand command)
	{
		AddMenuCommand(PlugInMenuPaths.GetPath(menu), command);
	}


	/// <inheritdoc/>
	public virtual void AddMenuCommand(string path, PlugInCommand command)
	{
		ArgumentNullException.ThrowIfNull(command);
		path = PlugInMenuPaths.Normalize(path);

		lock(_MenuCommands) { _MenuCommands.Add(new PlugInMenuCommand(path, command, _Entry)); }
	}


	/// <inheritdoc/>
	public virtual void DefineMenu(string path, string text, string? symbol = null)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(text);
		path = PlugInMenuPaths.Normalize(path);

		lock(_MenuCommands) { _MenuDefinitions.Add(new PlugInMenuDefinition(path, text, symbol, _Entry)); }
	}


	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when the provider key is empty.</exception>
	public virtual void AddOptions(DbOptions options, string? providerKey = null)
	{
		_AddOptions(options, null, providerKey);
	}


	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when the provider key is empty.</exception>
	public virtual void AddOptions(DbOptions options, Func<object> createEditor, string? providerKey = null)
	{
		ArgumentNullException.ThrowIfNull(createEditor);
		_AddOptions(options, createEditor, providerKey);
	}


	/// <inheritdoc/>
	public virtual void AddPanel(PlugInPanel panel)
	{
		ArgumentNullException.ThrowIfNull(panel);

		lock(_MenuCommands)
		{
			if(_Panels.Any(m => string.Equals(m.Key, panel.Key, StringComparison.OrdinalIgnoreCase))) { throw new ArgumentException($"A panel with the key \"{panel.Key}\" has been added already.", nameof(panel)); }

			panel.Entry = _Entry;
			_Panels.Add(panel);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the entry that an assembly belongs to.</summary>
	/// <param name="assembly">Assembly, NULL for none.</param>
	/// <returns>Returns the entry, NULL if the assembly belongs to no plug-in that has been loaded with this host.</returns>
	public PlugInEntry? FindEntry(Assembly? assembly)
	{
		if(assembly is null) { return null; }
		lock(_Entries) { return _Entries.FirstOrDefault(m => m.Contains(assembly)); }
	}


	/// <summary>Gets the entry of the plug-in that has caused an exception: the first method on the stack of the exception or of one of
	///          its inner exceptions that belongs to a plug-in.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns the entry, NULL if no plug-in is on the stack.</returns>
	/// <remarks>The exception itself is searched first, then its inner exceptions. A plug-in that has only called the application, and
	///          an error in the application that a plug-in has caused with an invalid argument, are found as well; the result is a
	///          hint, not a proof.</remarks>
	public PlugInEntry? FindEntry(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);
		lock(_Entries) { if(_Entries.Count == 0) { return null; } }

		Queue<Exception> queue = new([exception]);
		for(int n = 0; (queue.Count > 0) && (n < 32); n++)
		{
			Exception ex = queue.Dequeue();
			foreach(StackFrame i in new StackTrace(ex, false).GetFrames())
			{
				if(FindEntry(i.GetMethod()?.DeclaringType?.Assembly) is PlugInEntry rval) { return rval; }
			}

			if(ex is AggregateException a) { foreach(Exception i in a.InnerExceptions) { queue.Enqueue(i); } }
			else if(ex.InnerException is not null) { queue.Enqueue(ex.InnerException); }
		}
		return null;
	}


	/// <summary>Gets the entry of the plug-in that has added a delegate, for example an event handler.</summary>
	/// <param name="handler">Delegate.</param>
	/// <returns>Returns the entry, NULL if the delegate belongs to no plug-in.</returns>
	public PlugInEntry? FindEntry(Delegate handler)
	{
		ArgumentNullException.ThrowIfNull(handler);
		return FindEntry(handler.Method.DeclaringType?.Assembly);
	}


	/// <summary>Reports an error of a plug-in that the application has caught: it is written to the error log, the entry gets a warning,
	///          and <see cref="Error"/> is raised.</summary>
	/// <param name="exception">Exception.</param>
	/// <param name="context">Short description of where the exception has occurred, for example the name of an event.</param>
	/// <param name="entry">Entry of the plug-in, NULL to find it with <see cref="FindEntry(Exception)"/>.</param>
	/// <remarks>Exceptions of the handlers of <see cref="Error"/> are written to the error log.</remarks>
	public void ReportError(Exception exception, string context, PlugInEntry? entry = null)
	{
		ArgumentNullException.ThrowIfNull(exception);
		ArgumentNullException.ThrowIfNull(context);

		entry ??= FindEntry(exception);
		ErrorLog.Write(exception, "plug-in " + (entry?.Name ?? "(unknown)") + ": " + context);
		entry?.AddWarning("dbplugins:warning.error".LookUp("Error in $context: $message", ("context", context), ("message", exception.Message)));

		try
		{
			Error?.Invoke(this, new PlugInErrorEventArgs(exception, context, entry));
		}
		catch(Exception ex) { ErrorLog.Write(ex, nameof(PlugInHost) + "." + nameof(Error)); }
	}


	/// <summary>Raises the <see cref="WindowOpened"/> event; the application calls it for every SQL window it opens.</summary>
	/// <param name="window">Window.</param>
	/// <remarks>Exceptions of the handlers are reported with <see cref="ReportError"/>, so that a plug-in cannot keep a window from
	///          opening.</remarks>
	public void OnWindowOpened(IPlugInWindow window)
	{
		ArgumentNullException.ThrowIfNull(window);

		PlugInWindowEventArgs e = new(window);
		foreach(EventHandler<PlugInWindowEventArgs> i in (WindowOpened?.GetInvocationList().Cast<EventHandler<PlugInWindowEventArgs>>() ?? []))
		{
			try
			{
				i(this, e);
			}
			catch(Exception ex) { ReportError(ex, nameof(WindowOpened), FindEntry(i)); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes the registrations of the plug-ins.</summary>
	public void Dispose()
	{
		Dispose(true);
		GC.SuppressFinalize(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes the registrations of the plug-ins.</summary>
	/// <param name="disposing">Determines if the method is called from <see cref="Dispose()"/>.</param>
	protected virtual void Dispose(bool disposing)
	{
		IDisposable[] registrations;
		lock(_Registrations)
		{
			registrations = _Registrations.ToArray();
			_Registrations.Clear();
		}
		foreach(IDisposable i in registrations) { i.Dispose(); }
		lock(_Entries) { _Entries.Clear(); }
		lock(_MenuCommands)
		{
			_MenuCommands.Clear();
			_MenuDefinitions.Clear();
			_Options.Clear();
			_Panels.Clear();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds options of a plug-in.</summary>
	/// <param name="options">Options.</param>
	/// <param name="createEditor">Creates the editor, NULL for the default editor.</param>
	/// <param name="providerKey">Key of the provider type, NULL for all connections.</param>
	/// <exception cref="ArgumentException">Thrown when the provider key is empty.</exception>
	private void _AddOptions(DbOptions options, Func<object>? createEditor, string? providerKey)
	{
		ArgumentNullException.ThrowIfNull(options);
		if((providerKey is not null) && string.IsNullOrWhiteSpace(providerKey)) { throw new ArgumentException("The provider key is empty.", nameof(providerKey)); }

		PlugInOptions rval = new(options, (_Entry?.Name ?? options.GetType().FullName ?? options.GetType().Name), providerKey, _Entry, createEditor);
		DbOptionsStore.Load(options, DbOptionsStore.PLUGINS, rval.Name);

		lock(_MenuCommands) { _Options.Add(rval); }
	}
}
