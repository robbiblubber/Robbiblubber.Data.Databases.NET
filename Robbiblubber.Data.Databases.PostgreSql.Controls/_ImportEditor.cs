namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Globalization;
using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of the import into PostgreSQL databases (Import… of a database or a schema): it runs
///          an SQL script file.</summary>
/// <remarks><para>Pages: "Source" (script file), "Options" (transaction, errors) and "Result" (the failed statements).</para>
///          <para>The file is read as UTF-8 unless it has another byte order mark. <see cref="PostgreSqlImporter"/> runs on a
///          worker thread.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ImportEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly PostgreSqlDatabaseItem _Database;

	/// <summary>"Source" page.</summary>
	private readonly CatalogEditorPage _PageSource;

	/// <summary>"Options" page.</summary>
	private readonly CatalogEditorPage _PageOptions;

	/// <summary>"Result" page.</summary>
	private readonly CatalogEditorPage _PageResult;

	/// <summary>File.</summary>
	private readonly _FileField _File = new();

	/// <summary>Note on the source.</summary>
	private readonly Label _LabelSource = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>"One transaction" check box.</summary>
	private readonly CheckBox _CheckTransaction = new() { AutoSize = true, Checked = true };

	/// <summary>"Stop at the first error" check box.</summary>
	private readonly CheckBox _CheckStop = new() { AutoSize = true, Checked = true };

	/// <summary>Note on the options.</summary>
	private readonly Label _LabelOptions = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Result of the script.</summary>
	private readonly TextBox _TextResult = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill };

	/// <summary>Determines if a script has run.</summary>
	private bool _Imported = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	internal _ImportEditor(PostgreSqlDatabaseItem database)
	{
		_Database = database;

		Title = "postgresql:import.title".LookUp("Import: $name", ("name", database.DisplayName));
		AcceptText = "postgresql:import.accept".LookUp("&Import");

		_PageSource = new("postgresql:import.page.source".LookUp("Source"));
		_PageSource.AddField("postgresql:import.file".LookUp("SQL &script file:"), _File);
		_LabelSource.Text = "postgresql:import.hint".LookUp("The script runs on the connection of the explorer with the search path of the connection; client commands and psql commands (\\connect …) are skipped. COPY … FROM stdin is supported.");
		_LabelSource.MaximumSize = new Size(560, 0);
		_PageSource.AddFooter(_LabelSource);

		_PageOptions = new("postgresql:import.page.options".LookUp("Options"));
		_CheckTransaction.Text = "postgresql:import.transaction".LookUp("Run the script in one &transaction");
		_CheckStop.Text = "postgresql:import.stop".LookUp("Sto&p at the first error");
		_PageOptions.AddField(string.Empty, _CheckTransaction);
		_PageOptions.AddField(string.Empty, _CheckStop);
		_LabelOptions.MaximumSize = new Size(560, 0);
		_PageOptions.AddFooter(_LabelOptions);

		_PageResult = new("postgresql:import.page.result".LookUp("Result"));
		_PageResult.AddFill(_TextResult);

		_File.Box.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), database.Name + ".sql");

		Pages = [_PageSource, _PageOptions, _PageResult];
		_UpdateControls();

		_File.Box.TextChanged += _Input_Changed;
		_File.BrowseButton.Click += _ButtonBrowse_Click;
		foreach(CheckBox i in new[] { _CheckTransaction, _CheckStop }) { i.CheckedChanged += _Options_Changed; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Builds the result text of a script.</summary>
	/// <param name="result">Result.</param>
	/// <returns>Returns the text: a summary and the failed statements.</returns>
	private static string _GetResultText(PostgreSqlScriptResult result)
	{
		StringBuilder rval = new();
		rval.AppendLine(_GetSummary(result));
		foreach(PostgreSqlScriptError i in result.Errors)
		{
			string statement = i.Statement.ReplaceLineEndings(" ");
			if(statement.Length > 200) { statement = statement[..200] + "…"; }

			rval.AppendLine();
			rval.AppendLine("postgresql:import.result.error".LookUp("Statement $number (line $line): $message", ("number", i.Number.ToString(CultureInfo.CurrentCulture)),
																	 ("line", i.Line.ToString(CultureInfo.CurrentCulture)), ("message", i.Message.ReplaceLineEndings(" "))));
			rval.AppendLine("    " + statement);
		}
		return rval.ToString();
	}


	/// <summary>Builds the summary of a script.</summary>
	/// <param name="result">Result.</param>
	/// <returns>Returns the summary.</returns>
	private static string _GetSummary(PostgreSqlScriptResult result)
	{
		string rval = "postgresql:import.result.summary".LookUp("$executed of $count statements executed, $errors errors, $skipped skipped.",
																("executed", result.Executed.ToString("N0", CultureInfo.CurrentCulture)),
																("count", result.Statements.ToString("N0", CultureInfo.CurrentCulture)),
																("errors", result.Errors.Count.ToString("N0", CultureInfo.CurrentCulture)),
																("skipped", result.Skipped.ToString("N0", CultureInfo.CurrentCulture)));
		if(result.RolledBack) { rval += " " + "postgresql:import.result.rolledback".LookUp("The changes have been rolled back."); }
		else if(result.Stopped) { rval += " " + "postgresql:import.result.stopped".LookUp("The script has stopped at the error."); }
		if(result.CommittedOpenTransaction) { rval += " " + "postgresql:import.result.committed".LookUp("A transaction that the script left open has been committed."); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows what the options do.</summary>
	private void _UpdateControls()
	{
		_LabelOptions.Text = (_CheckTransaction.Checked ? (_CheckStop.Checked ? "postgresql:import.hint.rollback".LookUp("An error rolls back the whole script.")
																			  : "postgresql:import.hint.savepoint".LookUp("Each statement runs in a savepoint; a failed statement is rolled back, the others are committed at the end."))
														: "postgresql:import.hint.autocommit".LookUp("Each statement is committed on its own, as the script does it."));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the file box, for tests.</summary>
	internal TextBox _FileBox
	{
		get { return _File.Box; }
	}


	/// <summary>Gets the "One transaction" box, for tests.</summary>
	internal CheckBox _TransactionBox
	{
		get { return _CheckTransaction; }
	}


	/// <summary>Gets the "Stop at the first error" box, for tests.</summary>
	internal CheckBox _StopBox
	{
		get { return _CheckStop; }
	}


	/// <summary>Gets the result text, for tests.</summary>
	internal string _ResultText
	{
		get { return _TextResult.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogTaskEditor                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? InputChanged;


	/// <inheritdoc/>
	public string Title
	{
		get;
	}


	/// <inheritdoc/>
	public IReadOnlyList<Control> Pages
	{
		get;
	}


	/// <inheritdoc/>
	public string AcceptText
	{
		get;
	}


	/// <inheritdoc/>
	public string? Error
	{
		get
		{
			string? file = _File.FullPath;
			if(file is null) { return "postgresql:import.error.nofilename".LookUp("Enter a valid file name."); }
			if(!File.Exists(file)) { return "postgresql:import.error.nofile".LookUp("The file $file does not exist.", ("file", file)); }
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		string file = _File.FullPath!;
		PostgreSqlImporter importer = new(_Database.Catalog);
		PostgreSqlScriptOptions options = new() { Transaction = _CheckTransaction.Checked, StopOnError = _CheckStop.Checked };

		_Imported = true;
		PostgreSqlScriptResult result = await Task.Run(async () =>
		{
			string script;
			using(StreamReader reader = new(file, new UTF8Encoding(false), true)) { script = await reader.ReadToEndAsync(cancellationToken); }
			return await importer.ExecuteScriptAsync(script, options, progress, cancellationToken);
		}, cancellationToken);

		_TextResult.Text = _GetResultText(result);
		string rval = _GetSummary(result);
		if(result.Errors.Count > 0) { rval += " " + "postgresql:import.result.see".LookUp("See the Result tab."); }

		return rval;
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return (_Imported ? new(true) : CatalogCommandResult.None);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the input fields.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the changes of the options.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Options_Changed(object? sender, EventArgs e)
	{
		_UpdateControls();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the Click event of the "…" button: the user chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		_File.Browse(false, "postgresql:export.filter".LookUp("SQL Scripts (*.sql)|*.sql|All Files (*.*)|*.*"), "sql");
	}
}
