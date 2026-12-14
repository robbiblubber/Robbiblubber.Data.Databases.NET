namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements the input of string array settings, one entry per line.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _ListInput: _SettingInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of visible lines.</summary>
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
	public _ListInput(DbProviderSetting setting): base(setting)
	{
		_TextBox = new() { Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, WordWrap = false };
		_TextBox.Height = _TextBox.Font.Height * _LINES + 8;
		_TextBox.TextChanged += _Control_Changed;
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
	/// <remarks>Empty lines are skipped, entries are trimmed.</remarks>
	public override object? Value
	{
		get { return _TextBox.Lines.Select(m => m.Trim()).Where(m => m.Length > 0).ToArray(); }
		set { _TextBox.Lines = (value as string[] ?? Array.Empty<string>()); }
	}


	/// <inheritdoc/>
	public override bool IsEmpty
	{
		get { return (((string[]) Value!).Length == 0); }
	}
}
