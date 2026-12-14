namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window that creates or changes a database object with an editor
///          (<see cref="ICatalogObjectEditor"/>).</summary>
/// <remarks><para>The window shows the pages of the editor and, as last page, the statements that would be executed ("SQL", or the
///          name of <see cref="ISqlLanguage.StatementsTitle"/>).
///          "Apply" executes them and keeps the window open, "OK" executes them and closes it; both are disabled while the input
///          is invalid, and the error is shown below the pages. "Copy to Editor" inserts the statements into the editor of the
///          application instead of executing them.</para>
///          <para>Errors of the database are shown in the window, which stays open.</para></remarks>
[SupportedOSPlatform("windows")]
public sealed class CatalogObjectDialog: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Editor.</summary>
	private readonly ICatalogObjectEditor _Editor;

	/// <summary>Context of the command.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Tabs.</summary>
	private readonly TabControl _Tabs = new() { Dock = DockStyle.Fill, Margin = new Padding(0) };

	/// <summary>SQL page.</summary>
	private readonly TabPage _PageSql = new();

	/// <summary>Statements.</summary>
	private readonly SqlEditor _Sql = new() { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, WordWrap = false };

	/// <summary>Error.</summary>
	private readonly Label _LabelError = new() { AutoSize = false, Dock = DockStyle.Fill, AutoEllipsis = true, ForeColor = Color.Firebrick, TextAlign = ContentAlignment.MiddleLeft,
												 Margin = new Padding(0, 12, 12, 0) };

	/// <summary>"Copy to Editor" button.</summary>
	private readonly Button _ButtonEditor = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>"OK" button.</summary>
	private readonly Button _ButtonOK = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>"Apply" button.</summary>
	private readonly Button _ButtonApply = new() { AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>"Cancel" button.</summary>
	private readonly Button _ButtonCancel = new() { DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(84, 27), UseVisualStyleBackColor = true };

	/// <summary>Cancellation source of a running apply.</summary>
	private readonly CancellationTokenSource _Cancel = new();

	/// <summary>Statements of the current input, NULL if the input is invalid.</summary>
	private IReadOnlyList<string>? _Statements = null;

	/// <summary>Error of the last apply, NULL if there is none.</summary>
	private string? _ApplyError = null;

	/// <summary>Determines if statements are being executed.</summary>
	private bool _Busy = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="editor">Editor; the window does not dispose it.</param>
	/// <param name="context">Context of the command.</param>
	public CatalogObjectDialog(ICatalogObjectEditor editor, CatalogCommandContext context): base()
	{
		ArgumentNullException.ThrowIfNull(editor);
		ArgumentNullException.ThrowIfNull(context);

		_Editor = editor;
		_Context = context;

		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(640, 480);
		MinimumSize = new Size(480, 360);
		FormBorderStyle = FormBorderStyle.Sizable;
		MaximizeBox = true;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		Text = editor.Title;
		Name = ("CatalogObjectDialog." + editor.GetType().Name.TrimStart('_'));

		foreach(Control i in editor.Pages)
		{
			TabPage page = new(i.Text) { UseVisualStyleBackColor = true };
			i.Dock = DockStyle.Fill;
			page.Controls.Add(i);
			_Tabs.TabPages.Add(page);
		}
		_PageSql.Text = (context.Language.StatementsTitle ?? "dbclient:object.sql".LookUp("SQL"));
		_PageSql.UseVisualStyleBackColor = true;
		_PageSql.Controls.Add(_Sql);
		_Tabs.TabPages.Add(_PageSql);
		context.Configure(_Sql);

		_ButtonEditor.Text = "dbclient:object.editor".LookUp("Copy to &Editor");
		_ButtonEditor.Visible = (context.CopyToEditor is not null);
		_ButtonOK.Text = "dbclient:button.ok".LookUp("OK");
		_ButtonApply.Text = "dbclient:object.apply".LookUp("&Apply");
		_ButtonCancel.Text = (editor.IsReadOnly ? "dbclient:object.close".LookUp("Close") : "dbclient:button.cancel".LookUp("Cancel"));
		_ButtonOK.Visible = _ButtonApply.Visible = (!editor.IsReadOnly);

		_ButtonEditor.Click += _ButtonEditor_Click;
		_ButtonOK.Click += _ButtonOK_Click;
		_ButtonApply.Click += _ButtonApply_Click;
		_Tabs.SelectedIndexChanged += _Tabs_SelectedIndexChanged;
		editor.InputChanged += _Editor_InputChanged;

		FlowLayoutPanel buttons = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, WrapContents = false,
										  Margin = new Padding(0, 12, 0, 0) };
		_ButtonCancel.Margin = new Padding(8, 0, 0, 0);
		_ButtonApply.Margin = new Padding(8, 0, 0, 0);
		_ButtonOK.Margin = new Padding(8, 0, 0, 0);
		_ButtonEditor.Margin = new Padding(0);
		buttons.Controls.Add(_ButtonCancel);
		buttons.Controls.Add(_ButtonApply);
		buttons.Controls.Add(_ButtonOK);
		buttons.Controls.Add(_ButtonEditor);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(_Tabs, 0, 0);
		layout.SetColumnSpan(_Tabs, 2);
		layout.Controls.Add(_LabelError, 0, 1);
		layout.Controls.Add(buttons, 1, 1);
		Controls.Add(layout);

		AcceptButton = null;
		CancelButton = _ButtonCancel;
		_UpdateState();

		context.ConfigureDialog?.Invoke(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the script of statements.</summary>
	/// <param name="statements">Statements.</param>
	/// <returns>Returns the statements, each terminated by a semicolon and separated by an empty line.</returns>
	private static string _GetScript(IReadOnlyList<string> statements)
	{
		return string.Join("\n\n", statements.Select(m => m.ReplaceLineEndings("\n").TrimEnd()).Select(m => (m.EndsWith(';') ? m : (m + ";"))));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks the input and updates the statements, the error and the buttons.</summary>
	private void _UpdateState()
	{
		string? error = null;
		try
		{
			error = _Editor.Error;
			_Statements = ((error is null) ? _Editor.GetStatements() : null);
		}
		catch(Exception ex)
		{
			error = ex.Message;
			_Statements = null;
		}

		_LabelError.Text = (error ?? _ApplyError ?? string.Empty);
		_ButtonOK.Enabled = ((!_Busy) && (_Statements is not null));
		_ButtonApply.Enabled = ((!_Busy) && (_Statements is not null) && (_Statements.Count > 0));
		_ButtonEditor.Enabled = ((!_Busy) && (_Statements is not null) && (_Statements.Count > 0));
		_ButtonCancel.Enabled = (!_Busy);

		if(_Tabs.SelectedTab == _PageSql) { _UpdateSql(); }
	}


	/// <summary>Shows the statements on the SQL page.</summary>
	private void _UpdateSql()
	{
		string comment = (_Context.Language.LineCommentPrefix + " ");
		string text = ((_Statements is null) ? (comment + _LabelError.Text) : (_Statements.Count == 0) ? (comment + "dbclient:object.nochanges".LookUp("No changes."))
																									: _GetScript(_Statements));
		if(_Sql.Text != text) { _Sql.Text = text; }
	}


	/// <summary>Executes the statements of the current input.</summary>
	/// <returns>Returns TRUE if they have been executed or there are none, FALSE if they have failed.</returns>
	private async Task<bool> _ApplyAsync()
	{
		_UpdateState();
		if(_Statements is null) { return false; }
		if(_Statements.Count == 0) { return true; }

		IReadOnlyList<string> statements = _Statements;
		_Busy = true;
		_ApplyError = null;
		UseWaitCursor = true;
		_UpdateState();

		bool rval = false;
		try
		{
			await _Editor.ApplyAsync(statements, _Cancel.Token);
			Applied = true;
			_Editor.Applied();
			_ButtonCancel.Text = "dbclient:object.close".LookUp("Close");
			rval = true;
		}
		catch(Exception ex) when (!IsDisposed) { _ApplyError = ex.Message; }

		if(IsDisposed) { return rval; }

		_Busy = false;
		UseWaitCursor = false;
		_UpdateState();

		return rval;
	}


	/// <summary>Shows the error of the last apply in a message box, so it is not overlooked.</summary>
	private void _ShowApplyError()
	{
		if((_ApplyError is null) || IsDisposed) { return; }
		ThemedMessageBox.Show(this, _ApplyError, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnLoad(EventArgs e)
	{
		base.OnLoad(e);
		ThemeManager.Apply(this);
		_LabelError.ForeColor = (ThemeManager.GetTheme(this).IsDark ? Color.LightCoral : Color.Firebrick);
	}


	/// <inheritdoc/>
	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if(_Busy) { e.Cancel = true; }
		base.OnFormClosing(e);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			_Editor.InputChanged -= _Editor_InputChanged;
			_Cancel.Cancel();
			_Cancel.Dispose();
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of the error label.</summary>
	internal string _ErrorText
	{
		get { return _LabelError.Text; }
	}


	/// <summary>Gets if "OK" is enabled.</summary>
	internal bool _CanAccept
	{
		get { return _ButtonOK.Enabled; }
	}


	/// <summary>Gets the script shown on the SQL page.</summary>
	internal string _Script
	{
		get
		{
			_UpdateSql();
			return _Sql.Text;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Applies the input as "Apply" does, for tests.</summary>
	/// <returns>Returns TRUE if the statements have been executed.</returns>
	internal Task<bool> _ApplyForTest()
	{
		return _ApplyAsync();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if statements have been executed.</summary>
	[Browsable(false)]
	[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	public bool Applied
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows an editor in a dialog.</summary>
	/// <param name="editor">Editor.</param>
	/// <param name="context">Context of the command.</param>
	/// <param name="page">Index of the page that is shown first, an index of <see cref="ICatalogObjectEditor.Pages"/>.</param>
	/// <returns>Returns the result of the editor if statements have been executed, otherwise <see cref="CatalogCommandResult.None"/>.</returns>
	public static CatalogCommandResult Show(ICatalogObjectEditor editor, CatalogCommandContext context, int page = 0)
	{
		ArgumentNullException.ThrowIfNull(editor);
		ArgumentNullException.ThrowIfNull(context);

		using CatalogObjectDialog dialog = new(editor, context);
		if((page > 0) && (page < editor.Pages.Count)) { dialog._Tabs.SelectedIndex = page; }
		dialog.ShowDialog(context.Owner);

		return (dialog.Applied ? editor.GetResult() : CatalogCommandResult.None);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the InputChanged event of the editor.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Editor_InputChanged(object? sender, EventArgs e)
	{
		_ApplyError = null;
		_UpdateState();
	}


	/// <summary>Handles the SelectedIndexChanged event of the tabs.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Tabs_SelectedIndexChanged(object? sender, EventArgs e)
	{
		if(_Tabs.SelectedTab == _PageSql) { _UpdateSql(); }
	}


	/// <summary>Handles the Click event of the "OK" button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonOK_Click(object? sender, EventArgs e)
	{
		if(!await _ApplyAsync())
		{
			_ShowApplyError();
			return;
		}

		DialogResult = DialogResult.OK;
		Close();
	}


	/// <summary>Handles the Click event of the "Apply" button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonApply_Click(object? sender, EventArgs e)
	{
		if(!await _ApplyAsync()) { _ShowApplyError(); }
	}


	/// <summary>Handles the Click event of the "Copy to Editor" button.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonEditor_Click(object? sender, EventArgs e)
	{
		_UpdateState();
		if((_Statements is null) || (_Statements.Count == 0) || (_Context.CopyToEditor is null)) { return; }

		_Context.CopyToEditor(_GetScript(_Statements) + "\n");
		DialogResult = DialogResult.Cancel;
		Close();
	}
}
