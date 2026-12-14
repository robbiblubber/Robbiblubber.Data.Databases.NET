namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using Microsoft.Extensions.AI;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Util.LanguageModels;
using Robbiblubber.Util.LanguageModels.Controls;



/// <summary>This class keeps what the windows of the assistant share: the options, the model settings and the data kept per
///          connection.</summary>
/// <remarks><para>The model settings are kept in <c>aiassistant.model</c> in the configuration directory of the plug-ins, or in
///          the file shared by the robbiblubber.org applications (<see cref="_AiOptions.UseSharedSettings"/>). A password of a
///          protected file is asked once and kept in memory while rqoon runs.</para>
///          <para>Every chat panel creates its own chat client (<see cref="_CreateChatClient"/>) and disposes it.</para></remarks>
internal sealed class _AiState
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Key of the panel.</summary>
	internal const string _PANEL_KEY = "aiassistant.chat";

	/// <summary>Name of the model settings file.</summary>
	internal const string _MODEL_FILE_NAME = "aiassistant.model";

	/// <summary>Name of the file with the settings of the view.</summary>
	internal const string _VIEW_FILE_NAME = "aiassistant.view";

	/// <summary>Smallest zoom factor of the chat.</summary>
	internal const float _MIN_ZOOM = 0.7F;

	/// <summary>Largest zoom factor of the chat.</summary>
	internal const float _MAX_ZOOM = 2.5F;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Passwords of protected model settings files by path, for this session.</summary>
	private readonly Dictionary<string, string> _Passwords = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>Last run with errors of the open windows.</summary>
	private readonly Dictionary<IPlugInWindow, _RunRecord> _LastErrors = [];

	/// <summary>Open windows (<see cref="_Attach"/>).</summary>
	private readonly List<IPlugInWindow> _Windows = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="configurationDirectory">Configuration directory of the plug-ins.</param>
	/// <param name="options">Options.</param>
	/// <param name="helpDirectory">Directory of the help of rqoon, NULL if there is none.</param>
	internal _AiState(string configurationDirectory, _AiOptions options, string? helpDirectory)
	{
		_Options = options;
		_ModelFileName = Path.Combine(configurationDirectory, _MODEL_FILE_NAME);
		_Store = new _ConnectionStore(Path.Combine(configurationDirectory, "aiassistant"));
		_HelpDirectory = helpDirectory;
		_Help = new _HelpIndex(helpDirectory);
		_ViewFileName = Path.Combine(configurationDirectory, _VIEW_FILE_NAME);
		_Zoom = _LoadZoom(_ViewFileName);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal events                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the options or the model settings have been changed; chat panels create new chat clients.</summary>
	internal event EventHandler? _SettingsChanged;


	/// <summary>Occurs when the zoom factor of the chat has been changed; all chat panels take it.</summary>
	internal event EventHandler? _ZoomChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the options.</summary>
	internal _AiOptions _Options
	{
		get;
	}


	/// <summary>Gets the path of the model settings file of rqoon.</summary>
	internal string _ModelFileName
	{
		get;
	}


	/// <summary>Gets the data kept per connection.</summary>
	internal _ConnectionStore _Store
	{
		get;
	}


	/// <summary>Gets the directory of the help of rqoon, NULL if there is none.</summary>
	internal string? _HelpDirectory
	{
		get;
	}


	/// <summary>Gets the path of the file with the settings of the view.</summary>
	internal string _ViewFileName
	{
		get;
	}


	/// <summary>Gets the zoom factor of the chat, 1 for normal size.</summary>
	internal float _Zoom
	{
		get; private set;
	}


	/// <summary>Gets the sections of the help.</summary>
	internal _HelpIndex _Help
	{
		get;
	}


	/// <summary>Gets or sets the panel, NULL if it has not been added.</summary>
	internal PlugInPanel? _Panel
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Looks up a text of the model dialogs (symbols <c>llm:</c>).</summary>
	/// <param name="symbol">Symbol.</param>
	/// <param name="text">English text.</param>
	/// <returns>Returns the text in the current language.</returns>
	internal static string _LookUp(string symbol, string text)
	{
		return symbol.LookUp(text);
	}



	/// <summary>Reads the zoom factor of the chat.</summary>
	/// <param name="fileName">File with the settings of the view.</param>
	/// <returns>Returns the zoom factor, 1 if it has not been saved or cannot be read.</returns>
	internal static float _LoadZoom(string fileName)
	{
		try
		{
			if(File.Exists(fileName)) { return Math.Clamp((float) Ddn.Open(fileName).Get("zoom", 1.0), _MIN_ZOOM, _MAX_ZOOM); }
		}
		catch(Exception) {}
		return 1F;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the model settings file selected by the options.</summary>
	/// <param name="shared">Determines if the shared file is selected.</param>
	/// <returns>Returns the file.</returns>
	internal ModelConfigurationFile _GetModelFile(bool shared)
	{
		return new ModelConfigurationFile(_ModelFileName, shared);
	}


	/// <summary>Remembers the password of a model settings file for this session.</summary>
	/// <param name="file">File.</param>
	/// <param name="password">Password, NULL to forget it.</param>
	internal void _SetPassword(ModelConfigurationFile file, string? password)
	{
		lock(_Passwords)
		{
			if(password is null) { _Passwords.Remove(file.Path); }
			else { _Passwords[file.Path] = password; }
		}
	}


	/// <summary>Gets the remembered password of a model settings file.</summary>
	/// <param name="file">File.</param>
	/// <returns>Returns the password, NULL if none is remembered.</returns>
	internal string? _GetPassword(ModelConfigurationFile file)
	{
		lock(_Passwords) { return (_Passwords.TryGetValue(file.Path, out string? rval) ? rval : null); }
	}


	/// <summary>Reads the model configuration selected by the options; a protected file asks for its password once.</summary>
	/// <param name="owner">Owner of the password dialog.</param>
	/// <returns>Returns the configuration, NULL if the user has cancelled the password dialog.</returns>
	/// <exception cref="Exception">Thrown when the file cannot be read.</exception>
	internal ModelConfiguration? _ReadModel(Form owner)
	{
		ModelConfigurationFile file = _GetModelFile(_Options.UseSharedSettings);
		if(!file.IsPasswordProtected) { return file.Read(); }

		string? known = _GetPassword(file);
		if(known is not null)
		{
			try
			{
				return file.Read(known);
			}
			catch(Exception) { _SetPassword(file, null); }
		}

		ModelConfiguration? rval = null;
		string? password = ModelSettingsWindow.RequestPassword(owner, Path.GetFileName(file.Path), _LookUp, async input =>
		{
			rval = await Task.Run(() => file.Read(input));
			return true;
		});
		if(password is null) { return null; }

		_SetPassword(file, password);
		return rval;
	}


	/// <summary>Creates a chat client for the configured model.</summary>
	/// <param name="owner">Owner of the password dialog.</param>
	/// <param name="model">Returns the model configuration; <see cref="_Describe"/> describes it.</param>
	/// <returns>Returns the client; the caller disposes it.</returns>
	/// <exception cref="_AssistantException">Thrown when the assistant is disabled, the model is not configured, or the user has
	///                                       cancelled the password dialog.</exception>
	internal IChatClient _CreateChatClient(Form owner, out ModelConfiguration model)
	{
		if(!_Options.Enabled) { throw new _AssistantException("dbai:error.disabled".LookUp("AI support is disabled. Enable it in Tools > Settings > Joey (AI).")); }

		ModelConfiguration? read;
		try
		{
			read = _ReadModel(owner);
		}
		catch(Exception ex) { throw new _AssistantException("dbai:error.unreadable".LookUp("The model settings cannot be read: $MESSAGE", ("MESSAGE", ex.Message))); }
		if(read is null) { throw new _AssistantException("dbai:error.locked".LookUp("The model settings are protected by a password.")); }

		ModelConfigurationStatus status = read.GetStatus(true);
		if(!status.IsConfigured) { throw new _AssistantException("dbai:error.notconfigured".LookUp("No model is configured. Choose one in Tools > Settings > Joey (AI).")); }

		model = read;
		return status.CreateChatClient();
	}


	/// <summary>Gets a short description of the configured model.</summary>
	/// <param name="model">Model configuration.</param>
	/// <returns>Returns the description.</returns>
	internal static string _Describe(ModelConfiguration model)
	{
		string where = _IsLocal(model) ? "dbai:model.local".LookUp("local") : "dbai:model.cloud".LookUp("cloud");
		string provider = model.Provider switch
		{
			ModelProvider.OLLAMA => "Ollama",
			ModelProvider.GITHUB_COPILOT => "GitHub Copilot",
			_ => ((Uri.TryCreate(model.ApiAddress, UriKind.Absolute, out Uri? uri) ? uri.Host : "API"))
		};
		return $"{provider} · {model.Model} ({where})";
	}


	/// <summary>Gets if a model runs on this computer, so that nothing leaves it.</summary>
	/// <param name="model">Model configuration.</param>
	/// <returns>Returns TRUE for a model on this computer, otherwise returns FALSE.</returns>
	internal static bool _IsLocal(ModelConfiguration model)
	{
		string address = model.Provider switch
		{
			ModelProvider.OLLAMA => model.OllamaAddress,
			ModelProvider.OPENAI_COMPATIBLE => model.ApiAddress,
			_ => string.Empty
		};
		return (Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) && uri.IsLoopback);
	}


	/// <summary>Sets the zoom factor of the chat in all windows and saves it.</summary>
	/// <param name="zoom">Zoom factor; it is limited to <see cref="_MIN_ZOOM"/> to <see cref="_MAX_ZOOM"/> and rounded to tenths.</param>
	internal void _SetZoom(float zoom)
	{
		zoom = (MathF.Round((Math.Clamp(zoom, _MIN_ZOOM, _MAX_ZOOM) * 10F)) / 10F);
		if(zoom == _Zoom) return;

		_Zoom = zoom;
		try
		{
			Directory.CreateDirectory(Path.GetDirectoryName(_ViewFileName)!);
			DdnElement cfg = Ddn.Create();
			cfg.Set("zoom", (double) zoom);
			cfg.Save(_ViewFileName);
		}
		catch(Exception) {}
		_ZoomChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Gets or sets the folder that documentation has been written to last ("Document Tables…"), NULL if none has
	///          been chosen in this session.</summary>
	internal string? _DocumentFolder
	{
		get; set;
	}


	/// <summary>Gets the open window whose script tab executes statements with an interpreter, for the client command
	///          (<see cref="_AiCommand"/>).</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <returns>Returns the window, NULL if no open window uses the interpreter.</returns>
	internal IPlugInWindow? _FindWindow(ISqlInterpreter interpreter)
	{
		IPlugInWindow[] windows;
		lock(_Windows) { windows = _Windows.ToArray(); }
		return windows.FirstOrDefault(m => (!m.IsClosed) && m.UsesInterpreter(interpreter));
	}


	/// <summary>Follows the runs of a window, so that its last error can be explained (<see cref="_GetLastError"/>).</summary>
	/// <param name="window">Window.</param>
	/// <remarks>A run with errors is kept until a run without errors that executes statements, until the window is connected to
	///          another database or until it is closed.</remarks>
	internal void _Attach(IPlugInWindow window)
	{
		lock(_Windows) { _Windows.Add(window); }
		window.RunCompleted += (s, e) =>
		{
			if(e.HasErrors)
			{
				_SetLastError(window, _RunRecord._Create(e));
			}
			else if(!e.IsExplain) { _SetLastError(window, null); }
		};
		string? key = window.ConnectionKey;
		window.ConnectionChanged += (s, e) =>
		{
			if(window.ConnectionKey == key) return;

			key = window.ConnectionKey;
			_SetLastError(window, null);
		};
		window.Closed += (s, e) =>
		{
			_SetLastError(window, null);
			lock(_Windows) { _Windows.Remove(window); }
		};
	}


	/// <summary>Gets the last run with errors of a window.</summary>
	/// <param name="window">Window.</param>
	/// <returns>Returns the run, NULL if there is none.</returns>
	internal _RunRecord? _GetLastError(IPlugInWindow window)
	{
		lock(_LastErrors) { return _LastErrors.GetValueOrDefault(window); }
	}


	/// <summary>Sets the last run with errors of a window.</summary>
	/// <param name="window">Window.</param>
	/// <param name="run">Run, NULL to remove it.</param>
	internal void _SetLastError(IPlugInWindow window, _RunRecord? run)
	{
		lock(_LastErrors)
		{
			if(run is null)
			{
				_LastErrors.Remove(window);
			}
			else { _LastErrors[window] = run; }
		}
	}


	/// <summary>Raises <see cref="_SettingsChanged"/>; called when the settings have been saved.</summary>
	internal void _OnSettingsChanged()
	{
		if(_Panel is not null)
		{
			_Panel.Position = _Options.PanelPosition;
			_Panel.IsDocked = (!_Options.SeparateWindow);
		}
		_SettingsChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Takes the position of the panel and whether it is docked into the options, so that the settings show how the panel
	///          is shown now; the user can move and undock it without the settings.</summary>
	internal void _SyncFromPanel()
	{
		if(_Panel is null) return;

		_Options.PanelPosition = _Panel.Position;
		_Options.SeparateWindow = (!_Panel.IsDocked);
	}
}
