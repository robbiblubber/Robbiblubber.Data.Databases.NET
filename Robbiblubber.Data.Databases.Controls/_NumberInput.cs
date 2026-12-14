namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements the input of integer settings.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _NumberInput: _SettingInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Numeric up-down control.</summary>
	private readonly NumericUpDown _Input;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="setting">Setting.</param>
	public _NumberInput(DbProviderSetting setting): base(setting)
	{
		Type t = (Nullable.GetUnderlyingType(setting.Type) ?? setting.Type);

		_Input = new() { Anchor = AnchorStyles.Left, Width = 120, ThousandsSeparator = false,
						 Minimum = Convert.ToDecimal(t.GetField("MinValue")!.GetValue(null)),
						 Maximum = Convert.ToDecimal(t.GetField("MaxValue")!.GetValue(null)) };
		_Input.ValueChanged += _Control_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a type is supported.</summary>
	/// <param name="t">Type.</param>
	/// <returns>Returns TRUE if the type is an integer type, otherwise returns FALSE.</returns>
	public static bool Supports(Type t)
	{
		t = (Nullable.GetUnderlyingType(t) ?? t);
		return ((t == typeof(int)) || (t == typeof(long)) || (t == typeof(short)) || (t == typeof(byte)) || (t == typeof(uint)) || (t == typeof(ushort)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _SettingInput                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Control Control
	{
		get { return _Input; }
	}


	/// <inheritdoc/>
	public override object? Value
	{
		get { return Convert.ChangeType(_Input.Value, (Nullable.GetUnderlyingType(Setting.Type) ?? Setting.Type)); }
		set { _Input.Value = Math.Clamp(Convert.ToDecimal(value ?? 0), _Input.Minimum, _Input.Maximum); }
	}
}
