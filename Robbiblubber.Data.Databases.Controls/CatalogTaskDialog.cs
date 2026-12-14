namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window that runs a task on database objects with an editor (<see cref="ICatalogTaskEditor"/>),
///          for example an export.</summary>
/// <remarks><para>The window shows the pages of the editor, a status line and the buttons. The accept button runs the task; while
///          it runs, the pages are disabled, the status line shows the progress and "Cancel" becomes "Stop", which cancels the
///          task.</para>
///          <para>An error is shown in the status line and in a message box; the window stays open. A task that returns a message
///          keeps the window open and shows the message, so it can run again with other options.</para></remarks>
[SupportedOSPlatform("windows")]
public sealed class CatalogTaskDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Editor.</summary>
	private readonly ICatalogTaskEditor _Editor;

	/// <summary>Tabs.</summary>
	private readonly TabControl _Tabs = new() { Dock = DockStyle.Fill, Margin = new Padding(0) };

	/// <summary>Status line: progress, message or error.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = false, Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft,
												  Margin = new Padding(0, 12, 12, 0) };

	/// <summary>Accept button.</summary>
	private readonly Button _ButtonAccept = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>"Cancel" button, "Stop" while the task runs.</summary>
	private readonly Button _ButtonCancel = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>Thread that has created the window.</summary>
	private readonly Thread _Thread = Thread.CurrentThread;

	/// <summary>Cancellation source of the running task, NULL if no task runs.</summary>
	private CancellationTokenSource? _Cancel = null;

	/// <summary>Error of the last run, NULL if there is none.</summary>
	private string? _RunError = null;

	/// <summary>Message of the last run, NULL if there is none.</summary>
	private string? _RunMessage = null;

	/// <summary>Color of the error text.</summary>
	private Color _ErrorColor = Color.Firebrick;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="editor">Editor; the window does not dispose it.</param>
	/// <param name="context">Context of the command.</param>
	public CatalogTaskDialog(ICatalogTaskEditor editor, CatalogCommandContext context): base()
	{
		ArgumentNullException.ThrowIfNull(editor);
		ArgumentNullException.ThrowIfNull(context);

		_Editor = editor;

		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(560, 480);
		MinimumSize = new Size(440, 380);
		FormBorderStyle = FormBorderStyle.Sizable;
		MaximizeBox = true;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		Text = editor.Title;
		Name = ("CatalogTaskDialog." + editor.GetType().Name.TrimStart('_'));

		foreach(Control i in editor.Pages)
		{
			TabPage page = new(i.Text) { UseVisualStyleBackColor = true };
			i.Dock = DockStyle.Fill;
			page.Controls.Add(i);
			_Tabs.TabPages.Add(page);
		}

		_ButtonAccept.Text = editor.AcceptText;
		_ButtonCancel.Text = "dbclient:button.cancel".LookUp("Cancel");

		_ButtonAccept.Click += _ButtonAccept_Click;
		_ButtonCancel.Click += _ButtonCancel_Click;
		editor.InputChanged += _Editor_InputChanged;

		FlowLayoutPanel buttons = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false,
										  Margin = new Padding(0, 12, 0, 0) };
		_ButtonCancel.Margin = new Padding(8, 0, 0, 0);
		_ButtonAccept.Margin = new Padding(0);
		buttons.Controls.Add(_ButtonCancel);
		buttons.Controls.Add(_ButtonAccept);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(_Tabs, 0, 0);
		layout.SetColumnSpan(_Tabs, 2);
		layout.Controls.Add(_LabelStatus, 0, 1);
		layout.Controls.Add(buttons, 1, 1);
		Controls.Add(layout);

		AcceptButton = null;
		CancelButton = null;
		_UpdateState();

		context.ConfigureDialog?.Invoke(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks the input and updates the status line and the buttons.</summary>
	private void _UpdateState()
	{
		if(_Cancel is not null) { return; }

		string? error;
		try { error = _Editor.Error; }
		catch(Exception ex) { error = ex.Message; }

		_LabelStatus.ForeColor = (((error ?? _RunError) is null) ? ForeColor : _ErrorColor);
		_LabelStatus.Text = (error ?? _RunError ?? _RunMessage ?? string.Empty);
		_ButtonAccept.Enabled = (error is null);
	}


	/// <summary>Shows the progress of the running task.</summary>
	/// <param name="text">Text.</param>
	private void _ShowProgress(string text)
	{
		if((!IsDisposed) && (_Cancel is not null)) { _LabelStatus.Text = text; }
	}


	/// <summary>Runs the task.</summary>
	/// <returns>Returns TRUE if the task has run and the window can be closed, FALSE if it stays open.</returns>
	private async Task<bool> _RunAsync()
	{
		_UpdateState();
		if((_Cancel is not null) || (!_ButtonAccept.Enabled)) { return false; }

		_RunError = null;
		_RunMessage = null;
		_Cancel = new();
		foreach(Control i in _Editor.Pages) { i.Enabled = false; }
		_ButtonAccept.Enabled = false;
		_ButtonCancel.Text = "dbclient:task.stop".LookUp("&Stop");
		_LabelStatus.ForeColor = ForeColor;
		_LabelStatus.Text = "dbclient:task.running".LookUp("Running…");
		UseWaitCursor = true;

		bool rval = false;
		_Progress progress = new(this);
		try
		{
			string? message = await _Editor.RunAsync(progress, _Cancel.Token);
			if(message is null) { rval = true; }
			else if(message.Length > 0) { _RunMessage = message; }
			if(message?.Length != 0) { Completed = true; }
		}
		catch(OperationCanceledException) when (!IsDisposed) { _RunMessage = "dbclient:task.stopped".LookUp("Stopped."); }
		catch(Exception ex) when (!IsDisposed) { _RunError = ex.Message; }

		if(IsDisposed) { return rval; }

		_Cancel.Dispose();
		_Cancel = null;
		foreach(Control i in _Editor.Pages) { i.Enabled = true; }
		_ButtonCancel.Text = (Completed ? "dbclient:object.close".LookUp("Close") : "dbclient:button.cancel".LookUp("Cancel"));
		UseWaitCursor = false;
		_UpdateState();

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnLoad(EventArgs e)
	{
		base.OnLoad(e);
		ThemeManager.Apply(this);
		_ErrorColor = (ThemeManager.GetTheme(this).IsDark ? Color.LightCoral : Color.Firebrick);
		_UpdateState();
	}


	/// <inheritdoc/>
	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if(_Cancel is not null)
		{
			e.Cancel = true;
			_Cancel.Cancel();
		}
		base.OnFormClosing(e);
	}


	/// <inheritdoc/>
	protected override bool ProcessDialogKey(Keys keyData)
	{
		if(keyData == Keys.Escape)
		{
			_ButtonCancel.PerformClick();
			return true;
		}
		return base.ProcessDialogKey(keyData);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			_Editor.InputChanged -= _Editor_InputChanged;
			_Cancel?.Cancel();
			_Cancel?.Dispose();
			_Cancel = null;
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of the status line.</summary>
	internal string _StatusText
	{
		get { return _LabelStatus.Text; }
	}


	/// <summary>Gets if the accept button is enabled.</summary>
	internal bool _CanAccept
	{
		get { return _ButtonAccept.Enabled; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Runs the task as the accept button does, for tests.</summary>
	/// <returns>Returns TRUE if the window would be closed.</returns>
	internal Task<bool> _RunForTest()
	{
		return _RunAsync();
	}


	/// <summary>Clicks "Cancel" or "Stop", for tests.</summary>
	internal void _CancelForTest()
	{
		_ButtonCancel_Click(null, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the task has run to its end at least once.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool Completed
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a task editor in a dialog.</summary>
	/// <param name="editor">Editor.</param>
	/// <param name="context">Context of the command.</param>
	/// <param name="page">Index of the page that is shown first, an index of <see cref="ICatalogTaskEditor.Pages"/>.</param>
	/// <returns>Returns the result of the editor if the task has run, otherwise <see cref="CatalogCommandResult.None"/>.</returns>
	public static CatalogCommandResult Show(ICatalogTaskEditor editor, CatalogCommandContext context, int page = 0)
	{
		ArgumentNullException.ThrowIfNull(editor);
		ArgumentNullException.ThrowIfNull(context);

		using CatalogTaskDialog dialog = new(editor, context);
		if((page > 0) && (page < editor.Pages.Count)) { dialog._Tabs.SelectedIndex = page; }
		dialog.ShowDialog(context.Owner);

		return (dialog.Completed ? editor.GetResult() : CatalogCommandResult.None);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the InputChanged event of the editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Editor_InputChanged(object? sender, EventArgs e)
	{
		_RunError = null;
		_RunMessage = null;
		_UpdateState();
	}


	/// <summary>Handles the Click event of the accept button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonAccept_Click(object? sender, EventArgs e)
	{
		if(await _RunAsync())
		{
			DialogResult = DialogResult.OK;
			Close();
		}
		else if((_RunError is not null) && (!IsDisposed)) { ThemedMessageBox.Show(this, _RunError, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
	}


	/// <summary>Handles the Click event of the "Cancel" button: it stops a running task or closes the window.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonCancel_Click(object? sender, EventArgs e)
	{
		if(_Cancel is not null)
		{
			_Cancel.Cancel();
			return;
		}

		DialogResult = DialogResult.Cancel;
		Close();
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Progress                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class shows the progress of a task in the status line: at once on the thread of the window, otherwise
	///          through the message queue of the window.</summary>
	/// <param name="dialog">Window.</param>
	private sealed class _Progress(CatalogTaskDialog dialog): IProgress<string>
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IProgress<string>                                                                                //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public void Report(string value)
		{
			if(dialog.IsDisposed) { return; }

			if(dialog.InvokeRequired) { dialog.BeginInvoke(() => dialog._ShowProgress(value)); }
			else if(dialog.IsHandleCreated || (Thread.CurrentThread == dialog._Thread)) { dialog._ShowProgress(value); }
		}
	}
}
