namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements an editor that builds its input from the settings of options.</summary>
/// <remarks><para>The editor shows the settings of <see cref="DbOptions.Settings"/> like <see cref="DefaultProviderEditor"/> shows
///          those of a provider type: in their order, grouped under a header for each group, with descriptions below the inputs.
///          Only the inputs of settings whose conditions (<see cref="DbSettingConditionAttribute"/>) are met by the input are shown;
///          required settings whose inputs are shown must not be empty.</para>
///          <para>Each change of an input raises <see cref="InputChanged"/>; loading options raises it once.</para>
///          <para>Editors for options of their own can derive from this class and override <see cref="ValidateInput"/>, show and
///          hide inputs (<see cref="_SetInputVisible"/>) and add controls after the inputs (<see cref="_AddControl"/> in
///          <see cref="_OnBuilt"/>).</para></remarks>
[SupportedOSPlatform("windows")]
public class DefaultOptionsEditor: IOptionsEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Layout of the inputs.</summary>
	private readonly _SettingsLayout _Layout = new();

	/// <summary>Type of the loaded options, NULL if nothing has been loaded.</summary>
	private Type? _Type = null;

	/// <summary>Loaded options, NULL if nothing has been loaded.</summary>
	private DbOptions? _Options = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public DefaultOptionsEditor()
	{
		_Layout.Changed += _Layout_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the inputs of the settings whose conditions are met by the input.</summary>
	private void _Refresh()
	{
		DbOptions? options = _Options;
		if(options is null) { return; }

		_Layout.UpdateVisibility(m => m.IsApplicable(n => (_Layout.HasInput(n) ? _Layout.GetValue(n) : options.Settings.First(k => k.Name == n).GetValue(options))));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the current input value of a setting.</summary>
	/// <param name="name">Setting name.</param>
	/// <returns>Returns the value, NULL if the setting is not shown.</returns>
	protected object? _GetInputValue(string name)
	{
		return _Layout.GetValue(name);
	}


	/// <summary>Raises the <see cref="InputChanged"/> event.</summary>
	/// <param name="e">Event arguments.</param>
	/// <remarks>Derived editors call this method when inputs of their own have been changed.</remarks>
	protected virtual void OnInputChanged(EventArgs e)
	{
		InputChanged?.Invoke(this, e);
	}


	/// <summary>Shows or hides the input of a setting with its label and description.</summary>
	/// <param name="name">Setting name.</param>
	/// <param name="visible">Determines if the input is shown.</param>
	/// <remarks>Hidden inputs keep their values: they are loaded, validated and saved as visible ones.</remarks>
	protected void _SetInputVisible(string name, bool visible)
	{
		_Layout.SetVisible(name, visible);
	}


	/// <summary>Adds a control after the inputs; it spans both columns.</summary>
	/// <param name="control">Control.</param>
	/// <remarks>Derived editors add controls in <see cref="_OnBuilt"/>.</remarks>
	protected void _AddControl(Control control)
	{
		ArgumentNullException.ThrowIfNull(control);
		_Layout.AddRow(control);
	}


	/// <summary>Called when the inputs have been built for an options type, before the values are loaded.</summary>
	/// <param name="options">Options.</param>
	protected virtual void _OnBuilt(DbOptions options)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the layout of the inputs.</summary>
	internal _SettingsLayout _SettingsLayout
	{
		get { return _Layout; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IOptionsEditor                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? InputChanged;


	/// <inheritdoc/>
	public Control Control
	{
		get { return _Layout.Control; }
	}


	/// <inheritdoc/>
	public virtual void LoadFrom(DbOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		if(options.GetType() != _Type)
		{
			_Layout.Build(options.Settings);
			_Type = options.GetType();
			_OnBuilt(options);
		}
		_Layout.Load(options);
		_Options = options;
		_Refresh();

		OnInputChanged(EventArgs.Empty);
	}


	/// <inheritdoc/>
	/// <remarks>Checks that required settings are not empty.</remarks>
	public virtual bool ValidateInput(out string? message)
	{
		return _Layout.Validate(out message);
	}


	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when the options are of another type than the loaded ones.</exception>
	public virtual void SaveTo(DbOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		if(options.GetType() != _Type) { throw new ArgumentException("The options are of another type than the loaded ones.", nameof(options)); }

		_Layout.Save(options);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Dispose()
	{
		_Layout.Dispose();
		GC.SuppressFinalize(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the Changed event of the layout.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Layout_Changed(object? sender, EventArgs e)
	{
		_Refresh();
		OnInputChanged(EventArgs.Empty);
	}
}
