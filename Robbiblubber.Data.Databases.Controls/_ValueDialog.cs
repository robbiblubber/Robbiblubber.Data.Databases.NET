namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the dialog that shows the value of a cell in a box with several lines and edits it (Data &gt; Edit
///          Value).</summary>
/// <remarks><para>The text is the value as it is edited in the cell; binary values are shown completely as hexadecimal digits. "NULL"
///          sets the value to NULL. "OK" converts the text to a value of the column; a text that is no such value keeps the dialog
///          open and shows the error.</para>
///          <para>Line breaks are entered as the value has them: a value with CR LF keeps CR LF, otherwise a line break is LF.</para>
///          <para>A value that cannot be changed is shown read-only with "Close" only.</para>
///          <para>Columns of dates and times (<see cref="DateTime"/>, <see cref="DateOnly"/>, <see cref="TimeOnly"/>) have a date
///          picker and a time picker above a text box with one line. The pickers and the text show the same value: choosing a date
///          or a time writes the text, a valid text sets the pickers. The pickers have whole seconds; fractions of seconds in the
///          text are kept when a picker is changed.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ValueDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Largest binary value that is shown as text.</summary>
	internal const int _MAX_BYTES = (1 << 20);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Text of the value.</summary>
	private readonly TextBox _Text = new() { Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, AcceptsTab = true, ScrollBars = ScrollBars.Both,
											 WordWrap = true, MaxLength = int.MaxValue, Margin = new Padding(0) };

	/// <summary>"NULL" check box.</summary>
	private readonly CheckBox _CheckNull = new() { AutoSize = true, Margin = new Padding(0, 6, 12, 0) };

	/// <summary>"Word wrap" check box.</summary>
	private readonly CheckBox _CheckWrap = new() { AutoSize = true, Checked = true, Margin = new Padding(0, 6, 12, 0) };

	/// <summary>Length of the text.</summary>
	private readonly Label _LabelLength = new() { AutoSize = true, Margin = new Padding(0, 7, 0, 0) };

	/// <summary>Error.</summary>
	private readonly Label _LabelError = new() { AutoSize = true, ForeColor = Color.Firebrick, Margin = new Padding(0, 6, 0, 0) };

	/// <summary>"OK" button.</summary>
	private readonly Button _ButtonOK = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>"Cancel" button.</summary>
	private readonly Button _ButtonCancel = new() { DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>Date picker, NULL if the dialog has none.</summary>
	private readonly DateTimePicker? _PickerDate = null;

	/// <summary>Time picker, NULL if the dialog has none.</summary>
	private readonly DateTimePicker? _PickerTime = null;

	/// <summary>Converts a text to a value; NULL if the value cannot be changed.</summary>
	private readonly Func<string, object?>? _Parse;

	/// <summary>Returns the text of a value.</summary>
	private readonly Func<object?, string> _Format;

	/// <summary>Type of the values of the pickers (<see cref="DateTime"/>, <see cref="DateOnly"/> or <see cref="TimeOnly"/>), NULL if
	///          the dialog has no pickers.</summary>
	private readonly Type? _PickerType = null;

	/// <summary>Text the dialog was opened with.</summary>
	private readonly string _InitialText;

	/// <summary>Determines if the value was NULL.</summary>
	private readonly bool _InitialNull;

	/// <summary>Line break of the value.</summary>
	private readonly string _LineBreak;

	/// <summary>Kind of the date and time, as the value has it (for example UTC).</summary>
	private DateTimeKind _Kind = DateTimeKind.Unspecified;

	/// <summary>Fractions of a second of the value, in ticks.</summary>
	private long _Fraction = 0;

	/// <summary>Determines if the pickers and the text are being synchronized.</summary>
	private bool _Syncing = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="title">Title, for example the column name.</param>
	/// <param name="value">Value.</param>
	/// <param name="format">Function that returns the text of a value.</param>
	/// <param name="parse">Function that converts a text to a value of the column; it throws a <see cref="FormatException"/> if the
	///                     text is no such value. NULL if the value cannot be changed.</param>
	/// <param name="font">Font of the text, NULL for the default.</param>
	/// <param name="type">.NET type of the column; dates and times get pickers if the value can be changed. NULL if unknown.</param>
	internal _ValueDialog(string title, object? value, Func<object?, string> format, Func<string, object?>? parse, Font? font = null, Type? type = null): base()
	{
		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(600, 400);
		MinimumSize = new Size(360, 240);
		FormBorderStyle = FormBorderStyle.Sizable;
		MaximizeBox = true;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);

		_Parse = parse;
		_Format = format;
		_InitialNull = ((value is null) || (value is DBNull));
		bool large = ((value is byte[] bytes) && (bytes.Length > _MAX_BYTES));
		if(large) { _Parse = null; }

		string text = (_InitialNull ? string.Empty : (large ? "dbclient:value.large".LookUp("The value has $n bytes. Save it to a file to see it.", ("n", ((byte[]) value!).Length))
															: (value is byte[] b) ? ("0x" + Convert.ToHexString(b)) : format(value)));
		_LineBreak = (text.Contains("\r\n") ? "\r\n" : "\n");
		_InitialText = text.ReplaceLineEndings("\r\n");

		Type? t = ((type is null) ? null : (Nullable.GetUnderlyingType(type) ?? type));
		if((!_ReadOnly) && ((t == typeof(DateTime)) || (t == typeof(DateOnly)) || (t == typeof(TimeOnly))))
		{
			_PickerType = t;
			if(t != typeof(TimeOnly)) { _PickerDate = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd", Value = DateTime.Today, Width = 130, Margin = new Padding(0, 0, 16, 0) }; }
			if(t != typeof(DateOnly)) { _PickerTime = new() { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm:ss", ShowUpDown = true, Value = DateTime.Today, Width = 100, Margin = new Padding(0) }; }
			_Text.Multiline = false;
			_Text.ScrollBars = ScrollBars.None;
			ClientSize = new Size(440, 190);
			MinimumSize = new Size(380, 230);
			MaximizeBox = false;
			_CheckWrap.Visible = false;
		}

		Text = (_ReadOnly ? "dbclient:value.title.show".LookUp("Value of $name", ("name", title)) : "dbclient:value.title.edit".LookUp("Edit Value of $name", ("name", title)));
		if(font is not null) { _Text.Font = font; }
		_Text.Text = _InitialText;
		_Text.ReadOnly = _ReadOnly;
		_Text.Enabled = (_ReadOnly || (!_InitialNull));
		_Text.TextChanged += (s, e) => { _UpdateLength(); _LabelError.Text = string.Empty; _TextToPickers(); };

		_CheckNull.Text = "dbclient:value.null".LookUp("&NULL");
		_CheckNull.Checked = _InitialNull;
		_CheckNull.Enabled = (!_ReadOnly);
		_CheckNull.CheckedChanged += _CheckNull_CheckedChanged;

		_CheckWrap.Text = "dbclient:value.wrap".LookUp("&Word Wrap");
		_CheckWrap.CheckedChanged += (s, e) => { _Text.WordWrap = _CheckWrap.Checked; };

		_LabelError.Text = string.Empty;
		_ButtonOK.Text = "dbclient:button.ok".LookUp("OK");
		_ButtonCancel.Text = (_ReadOnly ? "dbclient:value.close".LookUp("Close") : "dbclient:button.cancel".LookUp("Cancel"));
		_ButtonOK.Visible = (!_ReadOnly);
		_ButtonOK.Click += _ButtonOK_Click;

		FlowLayoutPanel options = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(0, 6, 0, 0) };
		options.Controls.Add(_CheckNull);
		options.Controls.Add(_CheckWrap);
		options.Controls.Add(_LabelLength);

		FlowLayoutPanel buttons = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false, Margin = new Padding(0, 12, 0, 0) };
		_ButtonCancel.Margin = new Padding(8, 0, 0, 0);
		_ButtonOK.Margin = new Padding(0);
		buttons.Controls.Add(_ButtonCancel);
		buttons.Controls.Add(_ButtonOK);

		FlowLayoutPanel pickers = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 8),
									 Visible = (_PickerType is not null) };
		if(_PickerDate is not null)
		{
			pickers.Controls.Add(new Label() { AutoSize = true, Text = "dbclient:value.date".LookUp("&Date:"), Margin = new Padding(0, 4, 6, 0) });
			pickers.Controls.Add(_PickerDate);
			_PickerDate.ValueChanged += (s, e) => _PickersToText();
		}
		if(_PickerTime is not null)
		{
			pickers.Controls.Add(new Label() { AutoSize = true, Text = "dbclient:value.time".LookUp("&Time:"), Margin = new Padding(0, 4, 6, 0) });
			pickers.Controls.Add(_PickerTime);
			_PickerTime.ValueChanged += (s, e) => _PickersToText();
		}

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add((_PickerType is null) ? new RowStyle(SizeType.Percent, 100F) : new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add((_PickerType is null) ? new RowStyle(SizeType.AutoSize) : new RowStyle(SizeType.Percent, 100F));
		layout.Controls.Add(pickers, 0, 0);
		layout.Controls.Add(_Text, 0, 1);
		layout.Controls.Add(options, 0, 2);
		layout.Controls.Add(_LabelError, 0, 3);
		layout.Controls.Add(buttons, 0, 4);
		buttons.Anchor = (AnchorStyles.Bottom | AnchorStyles.Right);
		buttons.Dock = ((_PickerType is null) ? DockStyle.Fill : DockStyle.None);
		Controls.Add(layout);

		if(!_InitialNull) { _ValueToPickers(value); }
		_UpdatePickers();

		AcceptButton = null;
		CancelButton = _ButtonCancel;
		ActiveControl = _Text;
		_UpdateLength();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the value cannot be changed.</summary>
	internal bool _ReadOnly
	{
		get { return (_Parse is null); }
	}


	/// <summary>Gets or sets the text of the value, with CR LF line breaks.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string _ValueText
	{
		get { return _Text.Text; }
		set { _Text.Text = value; }
	}


	/// <summary>Gets or sets if the value is NULL.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _IsNull
	{
		get { return _CheckNull.Checked; }
		set { _CheckNull.Checked = value; }
	}


	/// <summary>Gets if the dialog has a date picker.</summary>
	internal bool _HasDatePicker
	{
		get { return (_PickerDate is not null); }
	}


	/// <summary>Gets if the dialog has a time picker.</summary>
	internal bool _HasTimePicker
	{
		get { return (_PickerTime is not null); }
	}


	/// <summary>Gets or sets the date and time of the pickers (the date of the date picker and the time of the time picker); setting
	///          it writes the text as choosing in the pickers does.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal DateTime _PickerValue
	{
		get { return ((_PickerDate?.Value.Date ?? DateTime.Today) + (_PickerTime?.Value.TimeOfDay ?? TimeSpan.Zero)); }
		set
		{
			_Syncing = true;
			try
			{
				if(_PickerDate is not null) { _PickerDate.Value = value.Date; }
				if(_PickerTime is not null) { _PickerTime.Value = (DateTime.Today + TimeSpan.FromSeconds(Math.Floor(value.TimeOfDay.TotalSeconds))); }
			}
			finally { _Syncing = false; }
			_PickersToText();
		}
	}


	/// <summary>Gets the error of the last <see cref="_TryAccept"/>, empty if there is none.</summary>
	internal string _ErrorText
	{
		get { return _LabelError.Text; }
	}


	/// <summary>Gets if the value has been changed.</summary>
	internal bool _Changed
	{
		get; private set;
	}


	/// <summary>Gets the value that has been accepted.</summary>
	internal object? _Value
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Converts the text to a value of the column, as "OK" does.</summary>
	/// <returns>Returns TRUE if the value is valid, FALSE if the text is no value of the column; the error is shown.</returns>
	internal bool _TryAccept()
	{
		if(_Parse is null) { return false; }

		_Changed = false;
		_Value = null;
		if(_CheckNull.Checked)
		{
			_Changed = (!_InitialNull);
			return true;
		}
		if((!_InitialNull) && (_Text.Text == _InitialText)) { return true; }

		try
		{
			_Value = _Parse(_Text.Text.ReplaceLineEndings(_LineBreak));
			_Changed = true;
			return true;
		}
		catch(Exception ex) when (ex is FormatException or InvalidOperationException)
		{
			_LabelError.Text = ex.Message;
			return false;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the pickers to a value.</summary>
	/// <param name="value">Value: <see cref="DateTime"/>, <see cref="DateOnly"/> or <see cref="TimeOnly"/>; other values and dates
	///                     outside the range of the pickers are ignored.</param>
	/// <returns>Returns TRUE if the pickers show the value, otherwise returns FALSE.</returns>
	private bool _ValueToPickers(object? value)
	{
		if(_PickerType is null) { return false; }

		DateTime d;
		switch(value)
		{
			case DateTime dt: d = dt; break;
			case DateOnly da: d = da.ToDateTime(TimeOnly.MinValue); break;
			case TimeOnly ti: d = (DateTime.Today + ti.ToTimeSpan()); break;
			default: return false;
		}
		if((_PickerDate is not null) && ((d < _PickerDate.MinDate) || (d > _PickerDate.MaxDate))) { return false; }

		_Syncing = true;
		try
		{
			_Kind = d.Kind;
			_Fraction = (d.Ticks % TimeSpan.TicksPerSecond);
			if(_PickerDate is not null) { _PickerDate.Value = d.Date; }
			if(_PickerTime is not null) { _PickerTime.Value = (DateTime.Today + TimeSpan.FromTicks(d.TimeOfDay.Ticks - _Fraction)); }
		}
		finally { _Syncing = false; }
		return true;
	}


	/// <summary>Sets the pickers to the value of the text, if it is a valid value.</summary>
	private void _TextToPickers()
	{
		if((_PickerType is null) || _Syncing || (_Parse is null) || _CheckNull.Checked) return;

		try
		{
			_ValueToPickers(_Parse(_Text.Text));
		}
		catch(Exception ex) when (ex is FormatException or InvalidOperationException) {}
	}


	/// <summary>Writes the value of the pickers to the text.</summary>
	private void _PickersToText()
	{
		if((_PickerType is null) || _Syncing || _CheckNull.Checked) return;

		DateTime d = DateTime.SpecifyKind(_PickerValue.AddTicks(_Fraction), _Kind);
		object value = ((_PickerType == typeof(DateOnly)) ? DateOnly.FromDateTime(d) : ((_PickerType == typeof(TimeOnly)) ? TimeOnly.FromDateTime(d) : d));
		_Syncing = true;
		try
		{
			_Text.Text = _Format(value);
		}
		finally { _Syncing = false; }
	}


	/// <summary>Enables the pickers unless the value is NULL.</summary>
	private void _UpdatePickers()
	{
		if(_PickerDate is not null) { _PickerDate.Enabled = (!_CheckNull.Checked); }
		if(_PickerTime is not null) { _PickerTime.Enabled = (!_CheckNull.Checked); }
	}


	/// <summary>Shows the length of the text.</summary>
	private void _UpdateLength()
	{
		_LabelLength.Text = (_CheckNull.Checked ? string.Empty : "dbclient:value.length".LookUp("$n characters", ("n", _Text.Text.ReplaceLineEndings(_LineBreak).Length)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		ThemeManager.Apply(this);
	}


	/// <inheritdoc/>
	/// <remarks>Ctrl+Enter is "OK"; Enter makes a line break.</remarks>
	protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
	{
		if((keyData == (Keys.Control | Keys.Enter)) && (!_ReadOnly))
		{
			_ButtonOK.PerformClick();
			return true;
		}
		return base.ProcessCmdKey(ref msg, keyData);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>"NULL" checked or unchecked: the text and the pickers are enabled unless the value is NULL. Unchecking it with an empty
	///          text in a dialog with pickers writes the value of the pickers (today at midnight for a value that was NULL).</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _CheckNull_CheckedChanged(object? sender, EventArgs e)
	{
		_Text.Enabled = (!_CheckNull.Checked);
		_LabelError.Text = string.Empty;
		_UpdateLength();
		_UpdatePickers();
		if((!_CheckNull.Checked) && (_PickerType is not null) && (_Text.Text.Length == 0)) { _PickersToText(); }
	}


	/// <summary>"OK" clicked: the text is converted to a value; the dialog stays open if it is no value of the column.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonOK_Click(object? sender, EventArgs e)
	{
		if(_TryAccept()) { DialogResult = DialogResult.OK; }
	}
}
