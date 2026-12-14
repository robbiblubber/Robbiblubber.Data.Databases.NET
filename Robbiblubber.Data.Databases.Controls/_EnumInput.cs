namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements the input of enumeration settings.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _EnumInput: _SettingInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Combo box.</summary>
	private readonly ComboBox _ComboBox;

	/// <summary>Values in the order of the items.</summary>
	private readonly object[] _Values;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="setting">Setting.</param>
	public _EnumInput(DbProviderSetting setting): base(setting)
	{
		_Values = Enum.GetValues(setting.Type).Cast<object>().ToArray();
		_ComboBox = new() { DropDownStyle = ComboBoxStyle.DropDownList, Anchor = AnchorStyles.Left, Width = 200 };
		_ComboBox.Items.AddRange(_Values.Select(m => (object) setting.GetValueText(m)).ToArray());
		_ComboBox.SelectedIndexChanged += _Control_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _SettingInput                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Control Control
	{
		get { return _ComboBox; }
	}


	/// <inheritdoc/>
	public override object? Value
	{
		get { return ((_ComboBox.SelectedIndex < 0) ? _Values.FirstOrDefault() : _Values[_ComboBox.SelectedIndex]); }
		set { _ComboBox.SelectedIndex = Array.IndexOf(_Values, value); }
	}
}
