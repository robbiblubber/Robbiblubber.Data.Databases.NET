namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.PlugIns;



/// <summary>This class represents a SQL window for plug-ins (<see cref="IPlugInWindow"/>) for as long as the window is open.</summary>
/// <remarks>The window raises the events through the internal methods of this class.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _PlugInWindow: IPlugInWindow
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Window.</summary>
	private readonly _SqlWindow _Window;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="window">Window.</param>
	internal _PlugInWindow(_SqlWindow window)
	{
		_Window = window;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Raises the <see cref="ConnectionChanged"/> event.</summary>
	internal void _OnConnectionChanged()
	{
		if(IsClosed) return;
		_Raise(ConnectionChanged, EventArgs.Empty, nameof(ConnectionChanged));
	}


	/// <summary>Raises the <see cref="ScriptTabChanged"/> event.</summary>
	internal void _OnScriptTabChanged()
	{
		if(IsClosed) return;
		_Raise(ScriptTabChanged, EventArgs.Empty, nameof(ScriptTabChanged));
	}


	/// <summary>Raises the <see cref="EditorChanged"/> event.</summary>
	internal void _OnEditorChanged()
	{
		if(IsClosed) return;
		_Raise(EditorChanged, EventArgs.Empty, nameof(EditorChanged));
	}


	/// <summary>Raises the <see cref="RunCompleted"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	internal void _OnRunCompleted(PlugInRunEventArgs e)
	{
		if(IsClosed) return;

		foreach(EventHandler<PlugInRunEventArgs> i in (RunCompleted?.GetInvocationList().Cast<EventHandler<PlugInRunEventArgs>>() ?? []))
		{
			try
			{
				i(this, e);
			}
			catch(Exception ex) { _Program._Host?.ReportError(ex, nameof(RunCompleted), _Program._Host.FindEntry(i)); }
		}
	}


	/// <summary>Raises the <see cref="Closed"/> event; afterwards no events are raised.</summary>
	internal void _OnClosed()
	{
		if(IsClosed) return;

		IsClosed = true;
		_Raise(Closed, EventArgs.Empty, nameof(Closed));
		ConnectionChanged = null;
		ScriptTabChanged = null;
		EditorChanged = null;
		RunCompleted = null;
		Closed = null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Raises an event; exceptions of the handlers of plug-ins are reported (see <see cref="PlugInHost.ReportError"/>), so that
	///          one plug-in cannot stop the others.</summary>
	/// <param name="handler">Handler.</param>
	/// <param name="e">Event arguments.</param>
	/// <param name="name">Name of the event.</param>
	private void _Raise(EventHandler? handler, EventArgs e, string name)
	{
		foreach(EventHandler i in (handler?.GetInvocationList().Cast<EventHandler>() ?? []))
		{
			try
			{
				i(this, e);
			}
			catch(Exception ex) { _Program._Host?.ReportError(ex, name, _Program._Host.FindEntry(i)); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IPlugInWindow                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? ConnectionChanged;


	/// <inheritdoc/>
	public event EventHandler? ScriptTabChanged;


	/// <inheritdoc/>
	public event EventHandler<PlugInRunEventArgs>? RunCompleted;


	/// <inheritdoc/>
	public event EventHandler? Closed;


	/// <inheritdoc/>
	public event EventHandler? EditorChanged;


	/// <inheritdoc/>
	public object Owner
	{
		get { return _Window; }
	}


	/// <inheritdoc/>
	public string? ConnectionName
	{
		get { return _Window._Connection?.Name; }
	}


	/// <inheritdoc/>
	public string? ConnectionKey
	{
		get { return _Window._Connection?.Id; }
	}


	/// <inheritdoc/>
	public bool IsConnected
	{
		get { return (_Window._Provider?.State == DbProviderState.OPEN); }
	}


	/// <inheritdoc/>
	public ISqlLanguage? Language
	{
		get { return _Window._Connection?.Language; }
	}


	/// <inheritdoc/>
	public string? ProviderName
	{
		get { return _Window._Connection?.Descriptor.DisplayName; }
	}


	/// <inheritdoc/>
	public bool IsClosed
	{
		get; private set;
	}


	/// <inheritdoc/>
	public IPlugInContext CreateContext()
	{
		return new _PlugInContext(_Window);
	}


	/// <inheritdoc/>
	/// <remarks>The script tabs are read on the thread of the window.</remarks>
	public bool UsesInterpreter(ISqlInterpreter interpreter)
	{
		ArgumentNullException.ThrowIfNull(interpreter);
		if(IsClosed || _Window.IsDisposed) { return false; }
		if(_Window.InvokeRequired) { return (bool) _Window.Invoke(() => UsesInterpreter(interpreter)); }

		return _Window._Pages.Any(m => ReferenceEquals(m._Interpreter, interpreter));
	}


	/// <inheritdoc/>
	public bool IsPanelVisible(string key)
	{
		ArgumentNullException.ThrowIfNull(key);
		return (_Window._PlugInPanels?._IsVisible(key) ?? false);
	}


	/// <inheritdoc/>
	public object? ShowPanel(string key)
	{
		ArgumentNullException.ThrowIfNull(key);
		return (IsClosed ? null : _Window._PlugInPanels?._Show(key, true, true));
	}


	/// <inheritdoc/>
	public void HidePanel(string key)
	{
		ArgumentNullException.ThrowIfNull(key);
		if(!IsClosed) { _Window._PlugInPanels?._Hide(key, true); }
	}
}
