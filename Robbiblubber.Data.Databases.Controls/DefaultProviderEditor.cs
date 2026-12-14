namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements an editor that builds its input from the settings of the provider type.</summary>
/// <remarks><para>The editor shows the settings of <see cref="DbProviderDescriptor.Settings"/> that are not hidden, in their order and
///          grouped under a header for each group. The input depends on the type of the setting and on
///          <see cref="DbSettingAttribute.Editor"/>: text boxes for strings (password boxes for secrets), check boxes for booleans,
///          up-down controls for integers, lists for enumerations and a text box with one entry per line for string arrays.
///          Settings of other types are not shown and not changed.</para>
///          <para>Only the inputs of settings that apply to the current input are shown (<see cref="IDbProvider.IsApplicable"/>,
///          evaluated on a copy of the provider with the input values). Hidden inputs keep their values. The connection string has a
///          switch of its own (<see cref="DbSettingEditor.CONNECTION_STRING"/>); groups can be folded in, "Advanced" is folded in
///          at first.</para>
///          <para>Descriptions are shown below the input. The input is checked with <see cref="IDbProvider.ValidateSettings"/>:
///          errors make it invalid, the first warning is returned as message of a valid input.</para>
///          <para>Each change of an input raises <see cref="InputChanged"/>; loading a provider raises it once.</para>
///          <para>DBMS-specific editors can derive from this class and override <see cref="ValidateInput"/>, or implement
///          <see cref="IProviderEditor"/> on their own. Rules for showing inputs belong to the provider
///          (<see cref="DbSettingConditionAttribute"/>); derived editors can still hide inputs (<see cref="_SetInputVisible"/>) and
///          add controls of their own after the inputs (<see cref="_AddControl"/> in <see cref="_OnBuilt"/>).</para>
///          <para><see cref="DefaultOptionsEditor"/> shows options of a provider type in the same way.</para></remarks>
[SupportedOSPlatform("windows")]
public class DefaultProviderEditor: IProviderEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Layout of the inputs.</summary>
	private readonly _SettingsLayout _Layout = new();

	/// <summary>Descriptor of the loaded provider type, NULL if nothing has been loaded.</summary>
	private DbProviderDescriptor? _Descriptor = null;

	/// <summary>Copy of the loaded provider with the input values, NULL if nothing has been loaded.</summary>
	private IDbProvider? _Scratch = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public DefaultProviderEditor()
	{
		_Layout.Changed += _Layout_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Builds the inputs for a provider type.</summary>
	/// <param name="descriptor">Descriptor.</param>
	private void _Build(DbProviderDescriptor descriptor)
	{
		_Layout.Build(descriptor.Settings);
		_Descriptor = descriptor;
		_OnBuilt(descriptor);
	}


	/// <summary>Writes the input values to the copy of the provider and shows the inputs of the settings that apply.</summary>
	private void _Refresh()
	{
		if(_Scratch is null) { return; }

		_Layout.Save(_Scratch);
		_Layout.UpdateVisibility(_Scratch.IsApplicable);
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


	/// <summary>Focuses the input of a setting; its group is folded out.</summary>
	/// <param name="name">Setting name.</param>
	protected void _FocusInput(string name)
	{
		_Layout.Focus(name);
	}


	/// <summary>Hides the input of a setting with its label and description, or shows it again.</summary>
	/// <param name="name">Setting name.</param>
	/// <param name="visible">Determines if the input is shown; it is only shown if its setting applies as well.</param>
	/// <remarks>Hidden inputs keep their values: they are loaded and saved as visible ones.</remarks>
	protected void _SetInputVisible(string name, bool visible)
	{
		_Layout.SetVisible(name, visible);
	}


	/// <summary>Gets if the input of a setting is shown.</summary>
	/// <param name="name">Setting name.</param>
	/// <returns>Returns FALSE if the setting does not apply, the input has been hidden with <see cref="_SetInputVisible"/> or the
	///          setting is not shown, otherwise returns TRUE; a folded-in group does not hide it.</returns>
	protected internal bool _IsInputVisible(string name)
	{
		return _Layout.IsVisible(name);
	}


	/// <summary>Adds a control after the inputs; it spans both columns.</summary>
	/// <param name="control">Control.</param>
	/// <remarks>Controls are removed and disposed when the inputs are built again for another provider type; derived editors add
	///          them in <see cref="_OnBuilt"/>.</remarks>
	protected void _AddControl(Control control)
	{
		ArgumentNullException.ThrowIfNull(control);
		_Layout.AddRow(control);
	}


	/// <summary>Called when the inputs have been built for a provider type, before the values are loaded.</summary>
	/// <param name="descriptor">Descriptor of the provider type.</param>
	protected virtual void _OnBuilt(DbProviderDescriptor descriptor)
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
	// [interface] IProviderEditor                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? InputChanged;


	/// <inheritdoc/>
	public Control Control
	{
		get { return _Layout.Control; }
	}


	/// <inheritdoc/>
	public virtual void LoadFrom(IDbProvider provider)
	{
		ArgumentNullException.ThrowIfNull(provider);

		if(provider.Descriptor != _Descriptor) { _Build(provider.Descriptor); }
		_Layout.Load(provider);

		IDbProvider scratch = provider.Clone();
		_Scratch = ((scratch.Descriptor == provider.Descriptor) ? scratch : provider.Descriptor.Create());
		_Refresh();

		OnInputChanged(EventArgs.Empty);
	}


	/// <inheritdoc/>
	/// <remarks>Checks the connection string in its mode, then the settings with <see cref="IDbProvider.ValidateSettings"/>. The
	///          group of the setting with the first error is folded out.</remarks>
	public virtual bool ValidateInput(out string? message)
	{
		if(!_Layout.ValidateConnectionString(out message)) { return false; }
		if(_Scratch is null) { return _Layout.Validate(out message); }

		_Refresh();
		IReadOnlyList<DbSettingIssue> issues = _Scratch.ValidateSettings();
		DbSettingIssue? error = issues.FirstOrDefault(m => m.IsError);

		if(error is not null)
		{
			if(error.Setting is not null) { _Layout.Reveal(error.Setting); }
			message = error.Message;
			return false;
		}

		message = issues.FirstOrDefault()?.Message;
		return true;
	}


	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when the provider is of another type than the loaded one.</exception>
	public virtual void SaveTo(IDbProvider provider)
	{
		ArgumentNullException.ThrowIfNull(provider);
		if(provider.Descriptor != _Descriptor) { throw new ArgumentException("The provider is of another type than the loaded one.", nameof(provider)); }

		_Layout.Save(provider);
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
