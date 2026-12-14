namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements the input of text settings.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _TextInput: _SettingInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of visible lines of multi-line inputs.</summary>
	private const int _LINES = 4;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Text box.</summary>
	private readonly TextBox _TextBox;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="setting">Setting.</param>
	public _TextInput(DbProviderSetting setting): base(setting)
	{
		_TextBox = new() { Dock = DockStyle.Fill, UseSystemPasswordChar = setting.IsSecret };
		_TextBox.TextChanged += _Control_Changed;

		if(setting.Editor is DbSettingEditor.MULTILINE or DbSettingEditor.CONNECTION_STRING)
		{
			_TextBox.Multiline = true;
			_TextBox.ScrollBars = ScrollBars.Vertical;
			_TextBox.AcceptsReturn = true;
			_TextBox.Height = _TextBox.Font.Height * _LINES + 8;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _SettingInput                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Control Control
	{
		get { return _TextBox; }
	}


	/// <inheritdoc/>
	public override object? Value
	{
		get { return _TextBox.Text; }
		set { _TextBox.Text = (value as string ?? string.Empty); }
	}


	/// <inheritdoc/>
	public override bool IsEmpty
	{
		get { return string.IsNullOrWhiteSpace(_TextBox.Text); }
	}
}
