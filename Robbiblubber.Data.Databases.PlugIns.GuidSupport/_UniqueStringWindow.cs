#if WINDOWS
namespace Robbiblubber.Data.Databases.PlugIns.GuidSupport;

using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window Tools &gt; Unique String &gt; Create...: it creates unique strings of a chosen length.</summary>
/// <remarks><para>The window shows a new unique string at once. Changing the length creates a new one and saves the length; it
///          applies to Tools &gt; Unique String &gt; Insert and Copy, too. "Create" creates another string, "Copy" copies it to
///          the clipboard, "Insert" inserts it into the SQL editor and closes the window.</para>
///          <para>"Insert" is enabled if a script tab is selected and its editor can be changed.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _UniqueStringWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Settings.</summary>
	private readonly _GuidSupportSettings _Settings;

	/// <summary>Context.</summary>
	private readonly IPlugInContext _Context;

	/// <summary>Length label.</summary>
	private readonly Label _LabelLength = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Length.</summary>
	private readonly NumericUpDown _UpDownLength = new() { Width = 80, Minimum = _GuidSupportSettings._MIN_LENGTH, Maximum = _GuidSupportSettings._MAX_LENGTH,
														   Margin = new Padding(0) };

	/// <summary>Font of the unique string.</summary>
	private readonly Font _ValueFont = new("Consolas", 10F);

	/// <summary>Unique string.</summary>
	private readonly TextBox _TextValue = new() { ReadOnly = true, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 12) };

	/// <summary>Create button.</summary>
	private readonly Button _ButtonCreate = new() { Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Copy button.</summary>
	private readonly Button _ButtonCopy = new() { Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Insert button.</summary>
	private readonly Button _ButtonInsert = new() { Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Close button.</summary>
	private readonly Button _ButtonClose = new() { DialogResult = DialogResult.Cancel, Size = new Size(100, 27), UseVisualStyleBackColor = true,
												   Margin = new Padding(0) };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="context">Context.</param>
	internal _UniqueStringWindow(_GuidSupportSettings settings, IPlugInContext context): base()
	{
		_Settings = settings;
		_Context = context;

		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		AutoSize = true;
		AutoSizeMode = AutoSizeMode.GrowAndShrink;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);

		Text = "dbguid:window.title".LookUp("Unique String");
		_LabelLength.Text = "dbguid:window.length".LookUp("&Length:");
		_ButtonCreate.Text = "dbguid:window.create".LookUp("C&reate");
		_ButtonCopy.Text = "dbguid:window.copy".LookUp("&Copy");
		_ButtonInsert.Text = "dbguid:window.insert".LookUp("&Insert");
		_ButtonClose.Text = "dbguid:window.close".LookUp("Close");

		FlowLayoutPanel length = new() { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0) };
		length.Controls.AddRange([_LabelLength, _UpDownLength]);

		FlowLayoutPanel buttons = new() { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Anchor = AnchorStyles.Right,
										  Margin = new Padding(0) };
		buttons.Controls.AddRange([_ButtonCreate, _ButtonCopy, _ButtonInsert, _ButtonClose]);

		TableLayoutPanel layout = new() { AutoSize = true, ColumnCount = 1, RowCount = 3, Dock = DockStyle.Fill, Margin = new Padding(0) };
		layout.Controls.Add(length, 0, 0);
		layout.Controls.Add(_TextValue, 0, 1);
		layout.Controls.Add(buttons, 0, 2);
		Controls.Add(layout);
		_TextValue.MinimumSize = new Size(420, 0);
		_TextValue.Font = _ValueFont;

		AcceptButton = _ButtonInsert;
		CancelButton = _ButtonClose;

		_UpDownLength.Value = _Settings._Length;
		_ButtonInsert.Enabled = ((_Context.Editor is not null) && (!_Context.Editor.IsReadOnly));
		if(!_ButtonInsert.Enabled) { AcceptButton = _ButtonCopy; }
		_Create();

		_UpDownLength.ValueChanged += _UpDownLength_ValueChanged;
		_ButtonCreate.Click += _ButtonCreate_Click;
		_ButtonCopy.Click += _ButtonCopy_Click;
		_ButtonInsert.Click += _ButtonInsert_Click;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the unique string.</summary>
	internal string _Value
	{
		get { return _TextValue.Text; }
	}


	/// <summary>Gets if "Insert" is enabled; for tests.</summary>
	internal bool _CanInsert
	{
		get { return _ButtonInsert.Enabled; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the length, creates a new string and saves the length.</summary>
	/// <param name="length">Length.</param>
	internal void _SetLength(int length)
	{
		_UpDownLength.Value = Math.Clamp(length, _GuidSupportSettings._MIN_LENGTH, _GuidSupportSettings._MAX_LENGTH);
	}


	/// <summary>Creates a new unique string.</summary>
	internal void _Create()
	{
		_TextValue.Text = _Settings._NewUniqueString();
	}


	/// <summary>Copies the unique string to the clipboard.</summary>
	internal void _Copy()
	{
		_Context.SetClipboardText(_Value);
		_Context.ShowMessage("dbguid:message.uniquecopied".LookUp("A unique string has been copied to the clipboard."));
	}


	/// <summary>Inserts the unique string into the editor and closes the window.</summary>
	/// <returns>Returns TRUE if the string has been inserted, FALSE if the editor cannot be changed.</returns>
	internal bool _Insert()
	{
		if((_Context.Editor is null) || _Context.Editor.IsReadOnly) { return false; }

		_Context.Editor.Insert(_Value);
		DialogResult = DialogResult.OK;
		Close();
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the window.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="context">Context.</param>
	internal static void _Show(_GuidSupportSettings settings, IPlugInContext context)
	{
		using _UniqueStringWindow window = new(settings, context);
		window.ShowDialog(context.Owner as IWin32Window);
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
	protected override void Dispose(bool disposing)
	{
		base.Dispose(disposing);
		if(disposing) { _ValueFont.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Length changed: saves it and creates a new string.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _UpDownLength_ValueChanged(object? sender, EventArgs e)
	{
		_Settings._Length = (int) _UpDownLength.Value;
		_Settings._Save();
		_Create();
	}


	/// <summary>Create clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonCreate_Click(object? sender, EventArgs e)
	{
		_Create();
	}


	/// <summary>Copy clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonCopy_Click(object? sender, EventArgs e)
	{
		_Copy();
	}


	/// <summary>Insert clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonInsert_Click(object? sender, EventArgs e)
	{
		_Insert();
	}
}
#endif
