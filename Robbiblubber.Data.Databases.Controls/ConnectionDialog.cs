namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the dialog that creates or edits a connection.</summary>
/// <remarks><para>The dialog shows the editor of the provider type (<see cref="IDbProviderVisuals.CreateEditor"/>). For a new connection,
///          the type can be chosen from the available provider types; when the type changes, the name is kept, and so are the
///          settings that have been entered and that the new type has as well, for example the port from MariaDB to MySQL
///          (<see cref="_TakeOverSettings"/>). For an existing connection, the type is fixed. The types are shown with the
///          images of their providers (<see cref="IDbProviderVisuals.GetProviderImage"/>).</para>
///          <para>"Test" opens a connection with a copy of the input; the provider itself is changed only when the dialog is closed with
///          OK. The dialog does not save the connection file.</para>
///          <para>"OK" and "Test" are enabled only for a valid input (<see cref="IProviderEditor.ValidateInput"/>); the status tells
///          what is missing.</para>
///          <para>New providers get the defaults for their file: <see cref="IDbProvider.SaveSecrets"/> and an encrypted history in
///          encrypted files, no saved secrets and a plain history otherwise. Relative paths are resolved against the file.</para></remarks>
/// <example><code>
/// IDbProvider? p = ConnectionDialog.CreateNew(this, folder.File);
/// if(p is not null) { folder.Add(p); }
/// </code></example>
[SupportedOSPlatform("windows")]
public sealed partial class ConnectionDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Connection file the connection belongs to, NULL if it is not known.</summary>
	private readonly ConnectionFile? _File;

	/// <summary>Determines if a new connection is created.</summary>
	private readonly bool _New;

	/// <summary>Provider that is edited, NULL if no provider type is available.</summary>
	private IDbProvider? _Provider = null;

	/// <summary>Editor, NULL if no provider type is available.</summary>
	private IProviderEditor? _Editor = null;

	/// <summary>Cancellation of the running test, NULL if no test is running.</summary>
	private CancellationTokenSource? _TestCancel = null;

	/// <summary>Determines if the type list is being filled.</summary>
	private bool _Filling = false;

	/// <summary>Images of the type list by provider key and theme.</summary>
	private readonly Dictionary<(string Key, bool Dark), Bitmap> _TypeImages = new();

	/// <summary>Panel that shows the type of an existing connection instead of the type list, NULL for a new connection.</summary>
	private Panel? _PanelType = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class that edits an existing connection.</summary>
	/// <param name="provider">Provider.</param>
	public ConnectionDialog(IDbProvider provider): this(provider?.Parent?.File, false)
	{
		ArgumentNullException.ThrowIfNull(provider);

		Text = "dbclient:dialog.edit".LookUp("Edit Connection");

		_Filling = true;
		_ComboType.Items.Add(provider.Descriptor);
		_ComboType.SelectedIndex = 0;
		_ComboType.Enabled = false;
		_Filling = false;
		_ShowType();

		_SetProvider(provider);
	}


	/// <summary>Creates a new instance of this class that creates a new connection.</summary>
	/// <param name="file">Connection file the connection will be added to, NULL if it is not known yet.</param>
	/// <param name="providerKey">Key of the preselected provider type, NULL for the first available type.</param>
	public ConnectionDialog(ConnectionFile? file, string? providerKey = null): this(file, true)
	{
		Text = "dbclient:dialog.new".LookUp("New Connection");

		_Filling = true;
		foreach(DbProviderDescriptor i in DbProviders.All.Where(m => m.IsAvailable)) { _ComboType.Items.Add(i); }
		_Filling = false;

		if(_ComboType.Items.Count == 0)
		{
			_ComboType.Enabled = _ButtonOK.Enabled = _ButtonTest.Enabled = false;
			_LabelStatus.Text = "dbclient:error.noproviders".LookUp("No database types are available.");
			return;
		}

		int n = _ComboType.Items.Cast<DbProviderDescriptor>().ToList()
							  .FindIndex(m => string.Equals(m.Key, providerKey, StringComparison.OrdinalIgnoreCase));
		_ComboType.SelectedIndex = Math.Max(n, 0);
	}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="file">Connection file.</param>
	/// <param name="isNew">Determines if a new connection is created.</param>
	private ConnectionDialog(ConnectionFile? file, bool isNew)
	{
		InitializeComponent();

		_ComboType.DrawMode = DrawMode.OwnerDrawFixed;
		_ComboType.ItemHeight = Math.Max(_ComboType.ItemHeight, (_ImageSize + LogicalToDeviceUnits(2)));
		_ComboType.DrawItem += _ComboType_DrawItem;

		_File = file;
		_New = isNew;

		_LabelType.Text = "dbclient:label.type".LookUp("Type") + ":";
		_ButtonTest.Text = "dbclient:button.test".LookUp("Test");
		_ButtonOK.Text = "dbclient:button.ok".LookUp("OK");
		_ButtonCancel.Text = "dbclient:button.cancel".LookUp("Cancel");
		_LabelStatus.Text = string.Empty;

		Disposed += _Dialog_Disposed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if two values of a setting are equal.</summary>
	/// <param name="a">Value.</param>
	/// <param name="b">Value.</param>
	/// <returns>Returns TRUE if the values are equal; arrays are compared by their elements.</returns>
	private static bool _SettingEquals(object? a, object? b)
	{
		if((a is Array x) && (b is Array y)) { return x.Cast<object?>().SequenceEqual(y.Cast<object?>()); }
		return Equals(a, b);
	}


	/// <summary>Converts the value of a setting to the type of the setting of another provider type.</summary>
	/// <param name="value">Value.</param>
	/// <param name="sourceType">Type of the setting of the old type.</param>
	/// <param name="targetType">Type of the setting of the new type.</param>
	/// <param name="rval">Returns the value.</param>
	/// <returns>Returns TRUE if the value can be taken over, FALSE if the types differ.</returns>
	private static bool _TryConvertSetting(object? value, Type sourceType, Type targetType, out object? rval)
	{
		rval = value;
		if(sourceType == targetType) { return true; }

		Type s = (Nullable.GetUnderlyingType(sourceType) ?? sourceType), t = (Nullable.GetUnderlyingType(targetType) ?? targetType);
		if(value is null) { return ((s == t) && (!targetType.IsValueType || (Nullable.GetUnderlyingType(targetType) is not null))); }
		if(s == t) { return true; }

		if(s.IsEnum && t.IsEnum && Enum.TryParse(t, value.ToString(), false, out object? e) && Enum.IsDefined(t, e!))
		{
			rval = e;
			return true;
		}
		return false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Takes over the settings of a provider to a provider of another type.</summary>
	/// <remarks><para>A setting is taken over if the other type has a setting of the same name and type and if its value differs
	///          from the default of the source type, that is, if it has been entered. A port of 3307 is kept from MariaDB to
	///          MySQL, the port 3306 of MariaDB is not: MySQL keeps its own default. Settings with an enumeration type are taken
	///          over by the name of the value if the other enumeration has it.</para>
	///          <para>Values the target refuses are skipped.</para></remarks>
	/// <param name="source">Provider of the old type.</param>
	/// <param name="target">Provider of the new type.</param>
	internal static void _TakeOverSettings(IDbProvider source, IDbProvider target)
	{
		IDbProvider defaults = source.Descriptor.Create();
		Dictionary<string, DbProviderSetting> targets = target.Descriptor.Settings.ToDictionary(m => m.Name, StringComparer.Ordinal);

		foreach(DbProviderSetting i in source.Descriptor.Settings)
		{
			if(!targets.TryGetValue(i.Name, out DbProviderSetting? t)) { continue; }

			object? value = i.GetValue(source);
			if(_SettingEquals(value, i.GetValue(defaults))) { continue; }
			if(!_TryConvertSetting(value, i.Type, t.Type, out object? converted)) { continue; }

			try { t.SetValue(target, converted); }
			catch(Exception) {}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the size of the images in the type list in pixels.</summary>
	private int _ImageSize
	{
		get { return LogicalToDeviceUnits(16); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the image of a provider type for the type list.</summary>
	/// <param name="descriptor">Provider descriptor.</param>
	/// <param name="dark">Determines if the image for dark themes is returned.</param>
	/// <returns>Returns the image; it is disposed with the dialog.</returns>
	private Bitmap _GetTypeImage(DbProviderDescriptor descriptor, bool dark)
	{
		if(!_TypeImages.TryGetValue((descriptor.Key, dark), out Bitmap? rval))
		{
			_TypeImages[(descriptor.Key, dark)] = rval = CatalogImages.CreateImage(descriptor, _ImageSize, dark);
		}
		return rval;
	}


	/// <summary>Shows the type of an existing connection as text with its image instead of the disabled type list, whose frame
	///          does not follow the theme.</summary>
	private void _ShowType()
	{
		_PanelType = new() { Bounds = _ComboType.Bounds, Anchor = _ComboType.Anchor, TabStop = false, AccessibleRole = AccessibleRole.StaticText,
							 AccessibleName = _ComboType.GetItemText(_ComboType.SelectedItem) };
		_PanelType.Paint += _PanelType_Paint;
		_ComboType.Visible = false;
		Controls.Add(_PanelType);
	}


	/// <summary>Sets the defaults of a new provider for the connection file.</summary>
	/// <param name="provider">Provider.</param>
	private void _ApplyDefaults(IDbProvider provider)
	{
		bool encrypted = (_File?.IsEncrypted ?? false);

		provider.SaveSecrets = encrypted;
		provider.HistoryMode = (encrypted ? DbHistoryMode.ENCRYPTED : DbHistoryMode.PLAIN);
		if(provider is DbProviderBase p) { p.SetBaseFile(_File); }
	}


	/// <summary>Shows the editor for a provider.</summary>
	/// <param name="provider">Provider.</param>
	private void _SetProvider(IDbProvider provider)
	{
		IProviderEditor editor = DbProviderVisuals.Find(provider).CreateEditor();

		editor.Control.Dock = DockStyle.Fill;
		editor.LoadFrom(provider);

		_PanelEditor.SuspendLayout();
		if(_Editor is not null)
		{
			_PanelEditor.Controls.Remove(_Editor.Control);
			_Editor.InputChanged -= _Editor_InputChanged;
			_Editor.Dispose();
		}
		_PanelEditor.Controls.Add(editor.Control);
		_PanelEditor.ResumeLayout(true);

		_Editor = editor;
		_Provider = provider;

		editor.InputChanged += _Editor_InputChanged;
		_SetStatus(_UpdateState() ?? string.Empty);
	}


	/// <summary>Enables the controls for the input and for a running test.</summary>
	/// <returns>Returns a message that tells what is wrong with the input, NULL if the input is valid.</returns>
	private string? _UpdateState()
	{
		string? message = null;
		bool valid = ((_Editor is not null) && _Editor.ValidateInput(out message));
		bool testing = (_TestCancel is not null);

		_PanelEditor.Enabled = (!testing);
		_ComboType.Enabled = (_New && (!testing));
		_ButtonOK.Enabled = _ButtonTest.Enabled = (valid && (!testing));
		UseWaitCursor = testing;

		return message;
	}


	/// <summary>Shows a status text.</summary>
	/// <param name="text">Text.</param>
	private void _SetStatus(string text)
	{
		_LabelStatus.Text = text;
		_ToolTip.SetToolTip(_LabelStatus, text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the editor.</summary>
	internal IProviderEditor? _CurrentEditor
	{
		get { return _Editor; }
	}


	/// <summary>Gets the OK button.</summary>
	internal Button _OKButton
	{
		get { return _ButtonOK; }
	}


	/// <summary>Gets the status text.</summary>
	internal string _StatusText
	{
		get { return _LabelStatus.Text; }
	}


	/// <summary>Gets the type list.</summary>
	internal ComboBox _TypeList
	{
		get { return _ComboType; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Draws an item of the type list: the image of the provider before the name, in the colors of the theme.</summary>
	/// <param name="e">Event arguments.</param>
	internal void _DrawTypeItem(DrawItemEventArgs e)
	{
		Theme theme = ThemeManager.GetTheme(_ComboType);
		bool enabled = (_ComboType.Enabled && (!e.State.HasFlag(DrawItemState.Disabled)));
		bool selected = (enabled && e.State.HasFlag(DrawItemState.Selected));
		Color back = (selected ? theme[ThemeColor.SELECTION_BACK] : _ComboType.BackColor);
		Color fore = ((!enabled) ? theme[ThemeColor.DISABLED_TEXT] : (selected ? theme[ThemeColor.SELECTION_TEXT] : _ComboType.ForeColor));

		using(SolidBrush brush = new(back)) { e.Graphics.FillRectangle(brush, e.Bounds); }
		if((e.Index < 0) || (e.Index >= _ComboType.Items.Count)) { return; }

		int size = _ImageSize, gap = LogicalToDeviceUnits(4);
		Rectangle text = new((e.Bounds.Left + gap + size + gap), e.Bounds.Top, Math.Max(0, (e.Bounds.Width - (gap + size + gap))), e.Bounds.Height);

		if(_ComboType.Items[e.Index] is DbProviderDescriptor d)
		{
			e.Graphics.DrawImage(_GetTypeImage(d, theme.IsDark), (e.Bounds.Left + gap), (e.Bounds.Top + ((e.Bounds.Height - size) / 2)), size, size);
		}

		TextFormatFlags flags = (TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
		TextRenderer.DrawText(e.Graphics, _ComboType.GetItemText(_ComboType.Items[e.Index]), _ComboType.Font, text, fore, flags);

		if(e.State.HasFlag(DrawItemState.Focus) && (!e.State.HasFlag(DrawItemState.NoFocusRect))) { ControlPaint.DrawFocusRectangle(e.Graphics, e.Bounds, fore, back); }
	}


	/// <summary>Validates the input and writes it to the provider, as OK does.</summary>
	/// <returns>Returns TRUE if the input has been written, otherwise returns FALSE.</returns>
	internal bool _Accept()
	{
		if((_Provider is null) || (_Editor is null) || (!_Editor.ValidateInput(out _))) { return false; }

		_Editor.SaveTo(_Provider);
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider: the edited provider, or the new provider of the selected type; NULL if no type is available.</summary>
	/// <remarks>A new provider is complete only after the dialog has been closed with OK.</remarks>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public IDbProvider? Provider
	{
		get { return _Provider; }
	}


	/// <summary>Gets if the dialog creates a new connection.</summary>
	[Browsable(false)]
	public bool IsNew
	{
		get { return _New; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the dialog for an existing connection.</summary>
	/// <param name="owner">Owner window, NULL for none.</param>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns TRUE if the provider has been changed, FALSE if the dialog has been cancelled.</returns>
	public static bool Edit(IWin32Window? owner, IDbProvider provider)
	{
		ArgumentNullException.ThrowIfNull(provider);

		using ConnectionDialog f = new(provider);
		return (f.ShowDialog(owner) == DialogResult.OK);
	}


	/// <summary>Shows the dialog for a new connection.</summary>
	/// <param name="owner">Owner window, NULL for none.</param>
	/// <param name="file">Connection file the connection will be added to, NULL if it is not known yet.</param>
	/// <param name="providerKey">Key of the preselected provider type, NULL for the first available type.</param>
	/// <returns>Returns the new provider, NULL if the dialog has been cancelled.</returns>
	public static IDbProvider? CreateNew(IWin32Window? owner, ConnectionFile? file = null, string? providerKey = null)
	{
		using ConnectionDialog f = new(file, providerKey);
		return ((f.ShowDialog(owner) == DialogResult.OK) ? f.Provider : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the SelectedIndexChanged event of the type list.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboType_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if(_Filling || (!_New) || (_ComboType.SelectedItem is not DbProviderDescriptor d)) { return; }
		if((_Provider is not null) && (_Provider.Descriptor == d)) { return; }

		IDbProvider p = d.Create();
		if((_Provider is not null) && (_Editor is not null))
		{
			_Editor.SaveTo(_Provider);
			_TakeOverSettings(_Provider, p);
			p.Name = _Provider.Name;
		}
		_ApplyDefaults(p);

		_SetProvider(p);
	}


	/// <summary>Handles the Paint event of the type panel.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _PanelType_Paint(object? sender, PaintEventArgs e)
	{
		if((_PanelType is null) || (_ComboType.SelectedItem is not DbProviderDescriptor d)) { return; }

		Theme theme = ThemeManager.GetTheme(this);
		int size = _ImageSize, gap = LogicalToDeviceUnits(4);
		Rectangle bounds = _PanelType.ClientRectangle;
		Rectangle text = new((bounds.Left + gap + size + gap), bounds.Top, Math.Max(0, (bounds.Width - (gap + size + gap))), bounds.Height);

		e.Graphics.DrawImage(_GetTypeImage(d, theme.IsDark), (bounds.Left + gap), (bounds.Top + ((bounds.Height - size) / 2)), size, size);
		TextFormatFlags flags = (TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
		TextRenderer.DrawText(e.Graphics, _ComboType.GetItemText(d), _ComboType.Font, text, _LabelType.ForeColor, flags);
	}


	/// <summary>Handles the DrawItem event of the type list.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ComboType_DrawItem(object? sender, DrawItemEventArgs e)
	{
		_DrawTypeItem(e);
	}


	/// <summary>Handles the Click event of the test button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonTest_Click(object? sender, EventArgs e)
	{
		if((_TestCancel is not null) || (_Editor is null) || (_Provider is null) || (!_Editor.ValidateInput(out _))) { return; }

		CancellationTokenSource cancel = _TestCancel = new();
		_UpdateState();
		_SetStatus("dbclient:text.testing".LookUp("Connecting…"));

		string status;
		try
		{
			await _Editor.TestAsync(_Provider, cancel.Token);
			status = "dbclient:text.testok".LookUp("The connection has been established.");
		}
		catch(OperationCanceledException) { status = "dbclient:text.testcancelled".LookUp("The test has been cancelled."); }
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "connection test: " + _Provider?.Name);
			status = "dbclient:text.testfailed".LookUp("The connection failed: $message", ("message", DbErrors.GetMessage(ex, " ")));
		}
		finally
		{
			_TestCancel = null;
			cancel.Dispose();
		}

		if(IsDisposed) { return; }
		_UpdateState();
		_SetStatus(status);
		_ButtonTest.Focus();
	}


	/// <summary>Handles the InputChanged event of the editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Editor_InputChanged(object? sender, EventArgs e)
	{
		_SetStatus(_UpdateState() ?? string.Empty);
	}


	/// <summary>Handles the Click event of the OK button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonOK_Click(object? sender, EventArgs e)
	{
		if(_Accept()) { DialogResult = DialogResult.OK; }
	}


	/// <summary>Handles the Click event of the cancel button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonCancel_Click(object? sender, EventArgs e)
	{
		if(_TestCancel is not null)
		{
			_TestCancel.Cancel();
			return;
		}
		DialogResult = DialogResult.Cancel;
	}


	/// <summary>Handles the FormClosing event of the dialog.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Dialog_FormClosing(object? sender, FormClosingEventArgs e)
	{
		_TestCancel?.Cancel();
	}


	/// <summary>Handles the Disposed event of the dialog.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Dialog_Disposed(object? sender, EventArgs e)
	{
		_Editor?.Dispose();
		_Editor = null;

		foreach(Bitmap i in _TypeImages.Values) { i.Dispose(); }
		_TypeImages.Clear();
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
	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		_Editor?.Control.SelectNextControl(_Editor.Control, true, true, true, false);
	}
}
