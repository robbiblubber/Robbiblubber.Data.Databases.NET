namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements the input of boolean settings.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _BoolInput: _SettingInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Check box.</summary>
	private readonly CheckBox _CheckBox;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="setting">Setting.</param>
	public _BoolInput(DbProviderSetting setting): base(setting)
	{
		_CheckBox = new() { Text = setting.Text, AutoSize = true };
		_CheckBox.CheckedChanged += _Control_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _SettingInput                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Control Control
	{
		get { return _CheckBox; }
	}


	/// <inheritdoc/>
	public override bool HasText
	{
		get { return true; }
	}


	/// <inheritdoc/>
	public override object? Value
	{
		get { return _CheckBox.Checked; }
		set { _CheckBox.Checked = (value is true); }
	}
}
