namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;
using Robbiblubber.Util.LanguageModels;
using Robbiblubber.Util.LanguageModels.Controls;



/// <summary>This class implements the tab "Joey (AI)" of the settings of rqoon.</summary>
/// <remarks><para>Below the options (<see cref="_AiOptions"/>), the tab has "Protect with a password", "Configure model…" and
///          the configured model, as the settings of the Localization Editor have. The model settings of rqoon and the shared
///          ones are edited as drafts: a password is asked when a protected file is opened or protection is switched on, and
///          the file is written only when the settings are saved and it has been changed.</para>
///          <para>After saving, the chat panels use the new settings (<see cref="_AiState._OnSettingsChanged"/>).</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _AiOptionsEditor: DefaultOptionsEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shared state.</summary>
	private readonly _AiState _State;

	/// <summary>Drafts of the model settings: shared (TRUE) and of rqoon (FALSE).</summary>
	private readonly Dictionary<bool, _Draft> _Drafts = [];

	/// <summary>Check box "Protect with a password".</summary>
	private readonly CheckBox _CheckProtect = new() { AutoSize = true, Margin = new Padding(0, 4, 16, 4) };

	/// <summary>Link "Configure model…".</summary>
	private readonly LinkLabel _LinkConfigure = new() { AutoSize = true, Margin = new Padding(0, 6, 0, 4) };

	/// <summary>Configured model.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = true, Margin = new Padding(0, 4, 0, 4) };

	/// <summary>Determines if the controls are being set by the editor.</summary>
	private bool _Loading = false;

	/// <summary>Scope shown, NULL before options have been loaded.</summary>
	private bool? _Shared = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="state">Shared state.</param>
	internal _AiOptionsEditor(_AiState state): base()
	{
		_State = state;

		_CheckProtect.Text = "dbai:settings.protect".LookUp("&Protect the model settings with a password");
		_LinkConfigure.Text = "dbai:settings.configure".LookUp("Configure model…");
		_CheckProtect.CheckedChanged += _CheckProtect_CheckedChanged;
		_LinkConfigure.LinkClicked += _LinkConfigure_LinkClicked;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if AI support is enabled in the input.</summary>
	private bool _IsEnabled
	{
		get { return (_GetInputValue(nameof(_AiOptions.Enabled)) is true); }
	}


	/// <summary>Gets if the shared model settings are selected in the input.</summary>
	private bool _IsShared
	{
		get { return (_GetInputValue(nameof(_AiOptions.UseSharedSettings)) is true); }
	}


	/// <summary>Gets the owner of dialogs.</summary>
	private Form? _Owner
	{
		get { return Control.FindForm(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the draft of a scope.</summary>
	/// <param name="shared">Determines if the shared model settings are meant.</param>
	/// <returns>Returns the draft.</returns>
	private _Draft _GetDraft(bool shared)
	{
		if(!_Drafts.TryGetValue(shared, out _Draft? rval))
		{
			rval = new _Draft(_State._GetModelFile(shared));
			_Drafts.Add(shared, rval);
		}
		return rval;
	}


	/// <summary>Reads the configuration of a draft; a protected file asks for its password unless it is known.</summary>
	/// <param name="draft">Draft.</param>
	/// <returns>Returns the configuration, NULL if the password dialog has been cancelled.</returns>
	private ModelConfiguration? _ReadDraft(_Draft draft)
	{
		if(draft._Configuration is not null) { return draft._Configuration; }
		if(!draft._File.IsPasswordProtected) { return (draft._Configuration = draft._File.Read()); }

		string? known = (draft._Password ?? _State._GetPassword(draft._File));
		if(known is not null)
		{
			try
			{
				draft._Configuration = draft._File.Read(known);
				draft._Password = known;
				return draft._Configuration;
			}
			catch(Exception) {}
		}

		ModelConfiguration? unlocked = null;
		string? password = ModelSettingsWindow.RequestPassword(_Owner!, Path.GetFileName(draft._File.Path), _AiState._LookUp, async input =>
		{
			unlocked = await Task.Run(() => draft._File.Read(input));
			return true;
		});
		if(password is null) { return null; }

		draft._Password = password;
		draft._Configuration = unlocked;
		_State._SetPassword(draft._File, password);
		return unlocked;
	}


	/// <summary>Shows the draft of the selected scope.</summary>
	private void _ShowScope()
	{
		bool shared = _IsShared;
		_Shared = shared;

		_Loading = true;
		try
		{
			_Draft draft = _GetDraft(shared);
			_CheckProtect.Checked = draft._Protect;
			_ShowStatus(draft);
		}
		catch(Exception ex)
		{
			_CheckProtect.Checked = false;
			_LabelStatus.Text = ex.Message;
		}
		finally { _Loading = false; }
		_UpdateControls();
	}


	/// <summary>Shows the model of a draft without asking for a password.</summary>
	/// <param name="draft">Draft.</param>
	private void _ShowStatus(_Draft draft)
	{
		ModelConfiguration? model = draft._Configuration;
		if((model is null) && draft._File.IsPasswordProtected)
		{
			string? known = (draft._Password ?? _State._GetPassword(draft._File));
			if(known is null)
			{
				_LabelStatus.Text = "dbai:settings.locked".LookUp("The model settings are protected by a password.");
				return;
			}
			try
			{
				model = draft._File.Read(known);
			}
			catch(Exception) { model = null; }
		}
		model ??= (draft._File.IsPasswordProtected ? null : draft._File.Read());

		if(model is null)
		{
			_LabelStatus.Text = "dbai:settings.locked".LookUp("The model settings are protected by a password.");
		}
		else if(model.GetStatus(true).IsConfigured)
		{
			_LabelStatus.Text = "dbai:settings.model".LookUp("Model: $MODEL", ("MODEL", _AiState._Describe(model)));
		}
		else { _LabelStatus.Text = "dbai:settings.nomodel".LookUp("No model is configured yet."); }
	}


	/// <summary>Enables the controls as the input allows.</summary>
	private void _UpdateControls()
	{
		bool enabled = _IsEnabled;
		_CheckProtect.Enabled = enabled;
		_LinkConfigure.Enabled = enabled;
		_LabelStatus.Enabled = enabled;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DefaultOptionsEditor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _OnBuilt(DbOptions options)
	{
		base._OnBuilt(options);

		FlowLayoutPanel row = new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = new Padding(0, 8, 0, 0) };
		row.Controls.AddRange([_CheckProtect, _LinkConfigure]);
		_AddControl(row);
		_AddControl(_LabelStatus);
	}


	/// <inheritdoc/>
	protected override void OnInputChanged(EventArgs e)
	{
		base.OnInputChanged(e);
		if(_Shared is null) return;

		if(_IsShared != _Shared)
		{
			_ShowScope();
		}
		else { _UpdateControls(); }
	}


	/// <inheritdoc/>
	public override void LoadFrom(DbOptions options)
	{
		_Drafts.Clear();
		_Shared = null;
		if(options == _State._Options) { _State._SyncFromPanel(); }
		base.LoadFrom(options);
		_ShowScope();
	}


	/// <inheritdoc/>
	public override void SaveTo(DbOptions options)
	{
		base.SaveTo(options);

		bool shared = _IsShared;
		if(_IsEnabled && _Drafts.TryGetValue(shared, out _Draft? draft) && draft._NeedsWrite)
		{
			try
			{
				ModelConfiguration? model = _ReadDraft(draft);
				if(model is not null)
				{
					string? password = (draft._Protect ? draft._Password : null);
					draft._File.Save(model, password);
					_State._SetPassword(draft._File, password);
					draft._Saved();
				}
			}
			catch(Exception ex)
			{
				ThemedMessageBox.Show(_Owner, "dbai:settings.savefailed".LookUp("The model settings could not be saved: $MESSAGE", ("MESSAGE", ex.Message)),
									  "dbai:options".LookUp("Joey (AI)"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
			}
		}
		_State._OnSettingsChanged();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Switches the protection of the draft; switching it on asks for the new password.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _CheckProtect_CheckedChanged(object? sender, EventArgs e)
	{
		if(_Loading || (_Shared is null)) return;

		_Draft draft = _GetDraft(_Shared.Value);
		bool restore = draft._Protect;
		try
		{
			if(_CheckProtect.Checked)
			{
				if(_ReadDraft(draft) is null) { throw new OperationCanceledException(); }
				string? password = ModelSettingsWindow.RequestPassword(_Owner!, Path.GetFileName(draft._File.Path), _AiState._LookUp);
				if(password is null) { throw new OperationCanceledException(); }
				draft._Password = password;
				draft._PasswordChanged = true;
			}
			else if(_ReadDraft(draft) is null) { throw new OperationCanceledException(); }

			draft._Protect = _CheckProtect.Checked;
			OnInputChanged(EventArgs.Empty);
		}
		catch(OperationCanceledException)
		{
			_Loading = true;
			_CheckProtect.Checked = restore;
			_Loading = false;
		}
		catch(Exception ex)
		{
			_Loading = true;
			_CheckProtect.Checked = restore;
			_Loading = false;
			ThemedMessageBox.Show(_Owner, ex.Message, "dbai:options".LookUp("Joey (AI)"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
	}


	/// <summary>Edits the model of the draft.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _LinkConfigure_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
	{
		if(_Shared is null) return;

		try
		{
			_Draft draft = _GetDraft(_Shared.Value);
			ModelConfiguration? model = _ReadDraft(draft);
			if(model is null) return;

			using ModelSettingsWindow window = new(model, _AiState._LookUp);
			ThemeManager.Apply(window);
			if((window.ShowDialog(_Owner) != DialogResult.OK) || (window.Configuration is not ModelConfiguration edited)) return;

			draft._Edited |= ((model.Provider, model.OllamaAddress, model.OllamaModel, model.ApiAddress, model.ApiModel, model.ApiKey, model.CopilotModel) !=
							  (edited.Provider, edited.OllamaAddress, edited.OllamaModel, edited.ApiAddress, edited.ApiModel, edited.ApiKey, edited.CopilotModel));
			draft._Configuration = edited;
			_ShowStatus(draft);
			OnInputChanged(EventArgs.Empty);
		}
		catch(Exception ex) { ThemedMessageBox.Show(_Owner, ex.Message, "dbai:options".LookUp("Joey (AI)"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Draft                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class represents the edited state of a model settings file.</summary>
	/// <param name="file">File.</param>
	private sealed class _Draft(ModelConfigurationFile file)
	{
		/// <summary>Gets the file.</summary>
		internal ModelConfigurationFile _File { get; } = file;

		/// <summary>Gets or sets the configuration, NULL if the file has not been read.</summary>
		internal ModelConfiguration? _Configuration { get; set; }

		/// <summary>Gets or sets the password, NULL if none is known.</summary>
		internal string? _Password { get; set; }

		/// <summary>Gets or sets if the file is protected with a password.</summary>
		internal bool _Protect { get; set; } = file.IsPasswordProtected;

		/// <summary>Gets or sets if a new password has been set.</summary>
		internal bool _PasswordChanged { get; set; }

		/// <summary>Gets or sets if the configuration has been edited.</summary>
		internal bool _Edited { get; set; }

		/// <summary>Gets if the file has to be written.</summary>
		internal bool _NeedsWrite
		{
			get { return (_Edited || _PasswordChanged || (_Protect != _File.IsPasswordProtected)); }
		}

		/// <summary>Marks the draft as saved.</summary>
		internal void _Saved()
		{
			_Edited = false;
			_PasswordChanged = false;
		}
	}
}
