namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class is the base class of the inputs of <see cref="_SettingsLayout"/>.</summary>
[SupportedOSPlatform("windows")]
internal abstract class _SettingInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="setting">Setting.</param>
	protected _SettingInput(DbProviderSetting setting)
	{
		Setting = setting;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the value has been changed in the control.</summary>
	public event EventHandler? Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the setting.</summary>
	public DbProviderSetting Setting
	{
		get;
	}


	/// <summary>Gets the control.</summary>
	public abstract Control Control
	{
		get;
	}


	/// <summary>Gets the control that receives the focus.</summary>
	public virtual Control FocusControl
	{
		get { return Control; }
	}


	/// <summary>Gets if the input shows its own text, so that no label is needed.</summary>
	public virtual bool HasText
	{
		get { return false; }
	}


	/// <summary>Gets or sets the value.</summary>
	public abstract object? Value
	{
		get; set;
	}


	/// <summary>Gets if the input is empty.</summary>
	public virtual bool IsEmpty
	{
		get { return false; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected event handlers                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the change event of the control and raises <see cref="Changed"/>.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	protected void _Control_Changed(object? sender, EventArgs e)
	{
		Changed?.Invoke(this, EventArgs.Empty);
	}
}
