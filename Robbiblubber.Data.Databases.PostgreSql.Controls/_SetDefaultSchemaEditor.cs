namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of "Set as Default Schema…" of PostgreSQL connections.</summary>
/// <remarks><para>It shows the search path that makes the schema the default schema, which can be edited, and offers to save it
///          in the connection, if the application can save the connection (<see cref="CatalogCommandContext.CanSaveConnection"/>).</para>
///          <para>The search path is applied to all connections of the application that belong to the explorer
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>) with <see cref="PostgreSqlProvider.ChangeSearchPathAsync"/>:
///          open connections keep their sessions.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SetDefaultSchemaEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Context.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Page.</summary>
	private readonly CatalogEditorPage _Page;

	/// <summary>Search path text box.</summary>
	private readonly TextBox _Path = new();

	/// <summary>"Save in the connection" check box.</summary>
	private readonly CheckBox _Save = new() { AutoSize = true };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema that becomes the default schema.</param>
	/// <param name="context">Context.</param>
	/// <param name="searchPath">Proposed search path.</param>
	internal _SetDefaultSchemaEditor(PostgreSqlSchemaItem schema, CatalogCommandContext context, string searchPath)
	{
		_Context = context;

		Title = "postgresql:schema.title".LookUp("Set Default Schema: $name", ("name", schema.Name));
		AcceptText = "postgresql:schema.accept".LookUp("&Set");
		_Path.Text = searchPath;
		_Path.TextChanged += _Path_TextChanged;
		_Save.Text = "postgresql:schema.save".LookUp("&Save in the connection");
		_Save.Enabled = context.CanSaveConnection;

		_Page = new("postgresql:schema.page".LookUp("Default Schema"));
		_Page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 3, 0, 9), MaximumSize = new Size(440, 0),
								 Text = "postgresql:schema.question".LookUp("Make $name the default schema of the connection? New objects without schema are created in the first schema of the search path that exists; names without schema are looked up in the schemas of the search path, in their order.", ("name", schema.Name)) });
		_Page.AddField("postgresql:schema.path".LookUp("Search &path:"), _Path, true);
		_Page.AddField(string.Empty, _Save);
		_Page.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 4), MaximumSize = new Size(440, 0),
									Text = "postgresql:schema.hint".LookUp("The explorer and the tabs of the window get the search path; their sessions are kept. Tabs with an open transaction get it when the transaction has ended. Without saving, the connection uses the search path until the window is closed or uses another connection.") });
		Pages = [_Page];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the search path text box, for tests.</summary>
	internal TextBox _PathTextBox
	{
		get { return _Path; }
	}


	/// <summary>Gets the "Save in the connection" check box, for tests.</summary>
	internal CheckBox _SaveCheckBox
	{
		get { return _Save; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the TextChanged event of the search path text box.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Path_TextChanged(object? sender, EventArgs e)
	{
		InputChanged?.Invoke(this, EventArgs.Empty);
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
	/// <remarks>The search path must not be empty.</remarks>
	public string? Error
	{
		get { return ((_Path.Text.Trim().Length == 0) ? "postgresql:schema.error.empty".LookUp("Please enter the search path.") : null); }
	}


	/// <inheritdoc/>
	/// <remarks>The change runs with the cancellation token of the dialog, like "Switch to Database…".</remarks>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		string path = _Path.Text.Trim();
		progress.Report("postgresql:schema.running".LookUp("Setting the search path to $path…", ("path", path)));

		CatalogCommandContext context = new(_Context.Item, _Context.Owner, cancellationToken)
		{
			ConfigureConnections = _Context.ConfigureConnections,
			CanSaveConnection = _Context.CanSaveConnection
		};
		await context.ApplyToConnectionsAsync((m, n) => ((m is PostgreSqlProvider p) ? p.ChangeSearchPathAsync(path, n) : Task.CompletedTask), _Save.Checked);
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>The catalog is loaded again, so the explorer shows the new default schema.</remarks>
	public CatalogCommandResult GetResult()
	{
		return new CatalogCommandResult(true);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}
}
