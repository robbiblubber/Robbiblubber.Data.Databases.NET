namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements the input of text settings with suggestions (<see cref="DbSettingEditor.CHOICE"/>).</summary>
/// <remarks>The suggestions are read with <see cref="DbProviderSetting.GetChoices"/> each time the list is opened, so drivers or data
///          sources installed while the dialog is open show up. Values that are not in the list can be typed.
///          <para>The combo box has no autocompletion: with <see cref="AutoCompleteSource.ListItems"/>, changing the items can make
///          the native control access freed memory (<see cref="AccessViolationException"/>).</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ChoiceInput: _SettingInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Combo box.</summary>
	private readonly ComboBox _ComboBox;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="setting">Setting.</param>
	public _ChoiceInput(DbProviderSetting setting): base(setting)
	{
		_ComboBox = new() { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown };
		_ComboBox.TextChanged += _Control_Changed;
		_ComboBox.DropDown += _ComboBox_DropDown;
		_Fill();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Fills the list with the suggestions and keeps the text; the list stays as it is if the suggestions have not
	///          changed.</summary>
	private void _Fill()
	{
		string[] choices = Setting.GetChoices().ToArray();
		if(_ComboBox.Items.Cast<object>().Select(m => m.ToString() ?? string.Empty).SequenceEqual(choices)) { return; }

		string text = _ComboBox.Text;

		_ComboBox.BeginUpdate();
		try
		{
			_ComboBox.Items.Clear();
			_ComboBox.Items.AddRange(choices.Cast<object>().ToArray());
		}
		finally { _ComboBox.EndUpdate(); }

		if(_ComboBox.Text != text) { _ComboBox.Text = text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the DropDown event of the combo box.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboBox_DropDown(object? sender, EventArgs e)
	{
		_Fill();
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
		get { return _ComboBox.Text; }
		set { _ComboBox.Text = (value as string ?? string.Empty); }
	}


	/// <inheritdoc/>
	public override bool IsEmpty
	{
		get { return string.IsNullOrWhiteSpace(_ComboBox.Text); }
	}
}
