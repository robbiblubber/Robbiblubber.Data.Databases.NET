namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Runtime.Versioning;



/// <summary>This class implements the plug-in AI Assistant: Joey, a chat in the SQL windows of rqoon that answers questions about
///          SQL, rqoon and the database.</summary>
/// <remarks><para>The plug-in adds the panel "Joey" (View &gt; Joey, Ctrl+J), the tab "Joey (AI)" of the settings and the
///          commands Explain, Improve, Complete and Analyze Plan for the statement at the cursor and Explain Last Error: Query
///          &gt; Joey and the context menu of the editor. The context menu of the run log has Joey commands for the entry that has
///          been clicked. The commands are hidden while AI support is disabled.</para>
///          <para>The plug-in follows the runs of every window (<see cref="IPlugInHost.WindowOpened"/>), so that the last error
///          can be explained even if the panel has not been shown yet.</para>
///          <para>The model is one of those of <c>Robbiblubber.Util.LanguageModels</c>: Ollama, an OpenAI compatible API or
///          GitHub Copilot. The plug-in brings these libraries along.</para>
///          <para>The menu images are embedded resources (<c>Resources\*.png</c>, each with a variant <c>*_dark.png</c> for dark
///          themes).</para>
///          <para>The plug-in only works in rqoon; other applications that load plug-ins (rqsh) get nothing from it.</para></remarks>
[PlugIn("AI Assistant", "robbiblubber.org", Description = "Joey answers questions about SQL, rqoon and the database, explains, improves and completes statements, explains errors and analyzes execution plans: View > Joey, Query > Joey.",
			HelpPage = "joey")]
[SupportedOSPlatform("windows")]
public sealed class AiAssistantPlugIn: IPlugIn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the application the plug-in works in.</summary>
	internal const string _APPLICATION = "rqoon";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Image data by resource name.</summary>
	private static readonly Dictionary<string, byte[]> _Images = new(StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the shared state, NULL before the plug-in has been initialized or in another application.</summary>
	internal _AiState? _State
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the panel of a window and asks Joey about the statement at the cursor.</summary>
	/// <param name="action">Action.</param>
	/// <param name="context">Context.</param>
	internal static void _Execute(_ChatAction action, IPlugInContext context)
	{
		IPlugInWindow? window = context.Window;
		if(window is null) return;

		if(window.ShowPanel(_AiState._PANEL_KEY) is _ChatPanel panel) { panel._RunAction(action, context); }
	}


	/// <summary>Shows the panel of a window and asks Joey about the last error of the window.</summary>
	/// <param name="state">Shared state.</param>
	/// <param name="context">Context.</param>
	internal static void _ExplainError(_AiState state, IPlugInContext context)
	{
		IPlugInWindow? window = context.Window;
		if(window is null) return;

		if(window.ShowPanel(_AiState._PANEL_KEY) is _ChatPanel panel) { panel._ExplainError(state._GetLastError(window), context); }
	}


	/// <summary>Shows the panel of a window and asks Joey about the entry of the run log that has been clicked.</summary>
	/// <param name="action">Action.</param>
	/// <param name="context">Context.</param>
	/// <returns>Returns a task that completes when the question has been sent; the answer arrives later.</returns>
	internal static Task _ExecuteLogAsync(_LogAction action, IPlugInContext context)
	{
		IPlugInWindow? window = context.Window;
		PlugInLogEntry? entry = context.LogEntry;
		if((window is null) || (entry is null)) { return Task.CompletedTask; }

		return ((window.ShowPanel(_AiState._PANEL_KEY) is _ChatPanel panel) ? panel._RunLogActionAsync(action, entry, context) : Task.CompletedTask);
	}


	/// <summary>Shows the panel of a window and asks Joey about the table or view of the explorer.</summary>
	/// <param name="action">Action.</param>
	/// <param name="context">Context.</param>
	internal static void _ExecuteCatalog(_CatalogAction action, IPlugInContext context)
	{
		IPlugInWindow? window = context.Window;
		ICatalogItem? item = context.CatalogItem;
		if((window is null) || (item is null)) return;

		if(window.ShowPanel(_AiState._PANEL_KEY) is _ChatPanel panel) { panel._RunCatalogAction(action, item); }
	}


	/// <summary>Opens the window that writes the documentation of the tables and views of a schema or database.</summary>
	/// <param name="state">Shared state.</param>
	/// <param name="context">Context; its catalog item is the schema or database.</param>
	internal static void _DocumentTables(_AiState state, IPlugInContext context)
	{
		if(context.CatalogItem is not ICatalogItem container) return;

		_DocumentWindow window = new(state, context, container);
		window.FormClosed += (s, e) => window.Dispose();
		if(context.Window?.Owner is Form owner)
		{
			window.StartPosition = FormStartPosition.Manual;
			window.Location = new Point((owner.Left + ((owner.Width - window.Width) / 2)), (owner.Top + ((owner.Height - window.Height) / 2)));
			window.Show(owner);
		}
		else { window.Show(); }
	}


	/// <summary>Shows the panel of a window and asks Joey to explain the result table.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns a task that completes when the question has been sent; the answer arrives later.</returns>
	internal static Task _ExplainResultAsync(IPlugInContext context)
	{
		IPlugInWindow? window = context.Window;
		SqlTable? table = context.Table;
		if((window is null) || (table is null)) { return Task.CompletedTask; }

		return ((window.ShowPanel(_AiState._PANEL_KEY) is _ChatPanel panel) ? panel._ExplainResultAsync(table) : Task.CompletedTask);
	}


	/// <summary>Shows the panel of a window and asks Joey to analyze the execution plan of the statement at the cursor.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns a task that completes when the plan has been determined and the question has been sent; the answer
	///          arrives later.</returns>
	internal static Task _AnalyzePlanAsync(IPlugInContext context)
	{
		IPlugInWindow? window = context.Window;
		if(window is null) { return Task.CompletedTask; }

		return ((window.ShowPanel(_AiState._PANEL_KEY) is _ChatPanel panel) ? panel._AnalyzePlanAsync(context) : Task.CompletedTask);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the data of a menu image.</summary>
	/// <param name="name">Name of the image without extension, for example <c>explain</c> or <c>explain_dark</c>.</param>
	/// <returns>Returns the image data; the same array for the same name.</returns>
	private static byte[] _Image(string name)
	{
		lock(_Images)
		{
			if(!_Images.TryGetValue(name, out byte[]? rval))
			{
				rval = PlugInCommand.LoadImage(typeof(AiAssistantPlugIn).Assembly, "Resources." + name + ".png");
				_Images.Add(name, rval);
			}
			return rval;
		}
	}


	/// <summary>Creates the submenu "Joey".</summary>
	/// <param name="options">Options.</param>
	/// <param name="items">Commands of the submenu.</param>
	/// <returns>Returns the command.</returns>
	private static PlugInCommand _CreateMenu(_AiOptions options, params PlugInCommand[] items)
	{
		return new PlugInCommand("&Joey", items)
		{
			Symbol = "dbai:menu.joey",
			Visible = (m => options.Enabled),
			Image = _Image("joey"),
			DarkImage = _Image("joey_dark")
		};
	}


	/// <summary>Creates the commands Explain, Improve, Complete, Analyze Plan and Explain Last Error.</summary>
	/// <param name="state">Shared state.</param>
	/// <param name="shortcuts">Determines if the commands have shortcuts.</param>
	/// <returns>Returns the commands.</returns>
	private static PlugInCommand[] _CreateCommands(_AiState state, bool shortcuts)
	{
		_AiOptions options = state._Options;

		PlugInCommand create(_ChatAction action, string text, string symbol, string shortcut, string image)
		{
			return new PlugInCommand(text, m => _Execute(action, m))
			{
				Symbol = symbol,
				Shortcut = (shortcuts ? shortcut : null),
				Visible = (m => options.Enabled),
				Enabled = (m => (m.Window is not null) && (m.Editor is not null)),
				Image = _Image(image),
				DarkImage = _Image(image + "_dark")
			};
		}

		PlugInCommand plan = new("Analyze Execution &Plan", _AnalyzePlanAsync)
		{
			Symbol = "dbai:menu.plan",
			Shortcut = (shortcuts ? "Ctrl+Shift+P" : null),
			Visible = (m => options.Enabled),
			Enabled = (m => (m.Window is not null) && (m.Editor is not null) && m.IsConnected),
			Image = _Image("plan"),
			DarkImage = _Image("plan_dark")
		};
		PlugInCommand error = new("Explain &Last Error", m => _ExplainError(state, m))
		{
			Symbol = "dbai:menu.error",
			Shortcut = (shortcuts ? "Ctrl+Shift+R" : null),
			Visible = (m => options.Enabled),
			Enabled = (m => (m.Window is not null) && (state._GetLastError(m.Window) is not null)),
			Image = _Image("error"),
			DarkImage = _Image("error_dark")
		};

		return [ create(_ChatAction.EXPLAIN, "&Explain Statement", "dbai:menu.explain", "Ctrl+Shift+E", "explain"),
				 create(_ChatAction.IMPROVE, "&Improve Statement", "dbai:menu.improve", "Ctrl+Shift+I", "improve"),
				 create(_ChatAction.COMPLETE, "&Complete Statement", "dbai:menu.complete", "Ctrl+Shift+K", "complete"),
				 plan, error ];
	}



	/// <summary>Creates the commands of the context menu of tables or views in the explorer.</summary>
	/// <param name="options">Options.</param>
	/// <param name="view">Determines if the commands are for views.</param>
	/// <returns>Returns the commands.</returns>
	private static PlugInCommand[] _CreateCatalogCommands(_AiOptions options, bool view)
	{
		PlugInCommand create(_CatalogAction action, string text, string symbol, string image)
		{
			return new PlugInCommand(text, m => _ExecuteCatalog(action, m))
			{
				Symbol = symbol,
				Visible = (m => options.Enabled),
				Enabled = (m => (m.Window is not null) && (m.CatalogItem is not null) && m.IsConnected),
				Image = _Image(image),
				DarkImage = _Image(image + "_dark")
			};
		}

		return [ (view ? create(_CatalogAction.DESCRIBE, "&Describe View", "dbai:menu.describeview", "describe")
					   : create(_CatalogAction.DESCRIBE, "&Describe Table", "dbai:menu.describetable", "describe")),
				 create(_CatalogAction.QUERIES, "Example &Queries", "dbai:menu.queries", "queries"),
				 create(_CatalogAction.DOCUMENT, "D&ocumentation", "dbai:menu.document", "document") ];
	}


	/// <summary>Creates the commands of the context menu of result tables.</summary>
	/// <param name="options">Options.</param>
	/// <returns>Returns the commands.</returns>
	private static PlugInCommand[] _CreateResultCommands(_AiOptions options)
	{
		return [ new PlugInCommand("&Explain Result", _ExplainResultAsync)
				 {
					 Symbol = "dbai:menu.result",
					 Visible = (m => options.Enabled),
					 Enabled = (m => (m.Window is not null) && (m.Table is not null)),
					 Image = _Image("result"),
					 DarkImage = _Image("result_dark")
				 } ];
	}


	/// <summary>Creates the commands of the context menu of the run log.</summary>
	/// <param name="options">Options.</param>
	/// <returns>Returns the commands.</returns>
	private static PlugInCommand[] _CreateLogCommands(_AiOptions options)
	{
		PlugInCommand create(_LogAction action, string text, string symbol, string image, Func<PlugInLogEntry, IPlugInContext, bool> enabled)
		{
			return new PlugInCommand(text, m => _ExecuteLogAsync(action, m))
			{
				Symbol = symbol,
				Visible = (m => options.Enabled),
				Enabled = (m => (m.Window is not null) && (m.LogEntry is PlugInLogEntry entry) && enabled(entry, m)),
				Image = _Image(image),
				DarkImage = _Image(image + "_dark")
			};
		}

		static bool isSql(PlugInLogEntry entry) { return (entry.Statement.Kind != SqlStatementKind.CLIENT_COMMAND); }

		return [ create(_LogAction.EXPLAIN, "&Explain Statement", "dbai:menu.explain", "explain", (e, m) => true),
				 create(_LogAction.IMPROVE, "&Improve Statement", "dbai:menu.improve", "improve", (e, m) => isSql(e)),
				 create(_LogAction.ERROR, "Explain E&rror", "dbai:menu.logerror", "error", (e, m) => e.HasErrors),
				 create(_LogAction.PLAN, "Analyze Execution &Plan", "dbai:menu.plan", "plan",
						(e, m) => e.Results.OfType<SqlPlan>().Any() || (isSql(e) && (e.Statement.Kind != SqlStatementKind.TRANSACTION) && m.IsConnected)) ];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IPlugIn                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Initialize(IPlugInHost host)
	{
		ArgumentNullException.ThrowIfNull(host);
		if(!string.Equals(host.ApplicationName, _APPLICATION, StringComparison.OrdinalIgnoreCase)) return;

		_AiOptions options = new();
		_AiState state = new(host.ConfigurationDirectory, options, host.HelpDirectory);
		host.AddOptions(options, () => new _AiOptionsEditor(state));
		host.WindowOpened += (s, e) => state._Attach(e.Window);
		host.AddClientCommand(m => new _AiCommand(state, m));

		PlugInPanel panel = new(_AiState._PANEL_KEY, "Joey", m => new _ChatPanel(state, m)) { Symbol = "dbai:panel", Shortcut = "Ctrl+J" };
		panel.Position = options.PanelPosition;
		host.AddPanel(panel);
		state._Panel = panel;

		host.AddMenuCommand(PlugInMenuPaths.QUERY, _CreateMenu(options, _CreateCommands(state, true)));
		host.AddMenuCommand(PlugInMenuPaths.EDITOR, _CreateMenu(options, _CreateCommands(state, false)));
		host.AddMenuCommand(PlugInMenuPaths.LOG, _CreateMenu(options, _CreateLogCommands(options)));
		host.AddMenuCommand(PlugInMenuPaths.RESULT, _CreateMenu(options, _CreateResultCommands(options)));
		host.AddMenuCommand(PlugInMenuPaths.EXPLORER_TABLE, _CreateMenu(options, _CreateCatalogCommands(options, false)));
		host.AddMenuCommand(PlugInMenuPaths.EXPLORER_VIEW, _CreateMenu(options, _CreateCatalogCommands(options, true)));
		host.AddMenuCommand(PlugInMenuPaths.EXPLORER_SCHEMA, _CreateMenu(options,
			new PlugInCommand("&Document Tables…", m => _DocumentTables(state, m))
			{
				Symbol = "dbai:menu.documenttables",
				Visible = (m => options.Enabled),
				Enabled = (m => (m.Window is not null) && (m.CatalogItem is not null) && m.IsConnected),
				Image = _Image("documenttables"),
				DarkImage = _Image("documenttables_dark")
			}));

		_State = state;
	}
}
