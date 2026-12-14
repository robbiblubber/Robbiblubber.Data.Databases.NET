namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Localization;



/// <summary>This class implements the input of file and directory settings: a text box with a button that opens a dialog.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _FileInput: _SettingInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Panel.</summary>
	private readonly TableLayoutPanel _Panel;

	/// <summary>Text box.</summary>
	private readonly TextBox _TextBox;

	/// <summary>Button.</summary>
	private readonly Button _Button;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="setting">Setting.</param>
	public _FileInput(DbProviderSetting setting): base(setting)
	{
		_TextBox = new() { Dock = DockStyle.Fill, Margin = new(0, 0, 3, 0) };
		_TextBox.TextChanged += _Control_Changed;
		_Button = new() { Text = "...", AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty,
						  AccessibleName = "dbclient:button.browse".LookUp("Browse") };
		_Button.Click += _Button_Click;

		_Panel = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, AutoSize = true, Margin = new(3) };
		_Panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
		_Panel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		_Panel.Controls.Add(_TextBox, 0, 0);
		_Panel.Controls.Add(_Button, 1, 0);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _SettingInput                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Control Control
	{
		get { return _Panel; }
	}


	/// <inheritdoc/>
	public override Control FocusControl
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



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens the dialog.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Button_Click(object? sender, EventArgs e)
	{
		string current = _TextBox.Text.Trim();

		if(Setting.Editor == DbSettingEditor.DIRECTORY)
		{
			using FolderBrowserDialog d = new() { SelectedPath = current, Description = Setting.Text, UseDescriptionForTitle = true };
			if(d.ShowDialog(_Panel.FindForm()) == DialogResult.OK) { _TextBox.Text = d.SelectedPath; }
			return;
		}

		using OpenFileDialog f = new() { CheckFileExists = false, Title = Setting.Text, Filter = (Setting.Filter ?? "*|*.*") };
		if(current.Length > 0)
		{
			try
			{
				f.InitialDirectory = (Path.GetDirectoryName(Path.GetFullPath(current)) ?? string.Empty);
				f.FileName = Path.GetFileName(current);
			}
			catch(Exception) {}
		}
		if(f.ShowDialog(_Panel.FindForm()) == DialogResult.OK) { _TextBox.Text = f.FileName; }
	}
}
