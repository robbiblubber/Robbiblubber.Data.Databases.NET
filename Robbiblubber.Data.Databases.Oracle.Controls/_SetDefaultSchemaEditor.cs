namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of "Set as Default Schema…" of Oracle connections.</summary>
/// <remarks><para>It asks for the change and offers to save the schema in the connection, if the application can save the
///          connection (<see cref="CatalogCommandContext.CanSaveConnection"/>).</para>
///          <para>The schema is applied to all connections of the application that belong to the explorer
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>) with <see cref="OracleProvider.ChangeSchemaAsync"/>:
///          open connections keep their sessions.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SetDefaultSchemaEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Schema that becomes the default schema.</summary>
	private readonly OracleSchemaItem _Schema;

	/// <summary>Context.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Page.</summary>
	private readonly CatalogEditorPage _Page;

	/// <summary>"Save in the connection" check box.</summary>
	private readonly CheckBox _Save = new() { AutoSize = true };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema that becomes the default schema.</param>
	/// <param name="context">Context.</param>
	internal _SetDefaultSchemaEditor(OracleSchemaItem schema, CatalogCommandContext context)
	{
		_Schema = schema;
		_Context = context;

		Title = "oracle:schema.title".LookUp("Set Default Schema: $name", ("name", schema.Name));
		AcceptText = "oracle:schema.accept".LookUp("&Set");
		_Save.Text = "oracle:schema.save".LookUp("&Save in the connection");
		_Save.Enabled = context.CanSaveConnection;

		_Page = new("oracle:schema.page".LookUp("Default Schema"));
		_Page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 3, 0, 9), MaximumSize = new Size(440, 0),
								 Text = "oracle:schema.question".LookUp("Make $name the default schema of the connection? Names without schema are looked up and created in it.", ("name", schema.Name)) });
		_Page.AddField(string.Empty, _Save);
		_Page.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 4), MaximumSize = new Size(440, 0),
									Text = "oracle:schema.hint".LookUp("The explorer and the tabs of the window switch to the schema; their sessions are kept. Tabs with an open transaction switch when the transaction has ended. Without saving, the connection uses the schema until the window is closed or uses another connection.") });
		Pages = [_Page];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the "Save in the connection" check box, for tests.</summary>
	internal CheckBox _SaveCheckBox
	{
		get { return _Save; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogTaskEditor                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The editor has no input that can be wrong, so the event is never raised.</remarks>
	public event EventHandler? InputChanged
	{
		add {}
		remove {}
	}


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
		get { return null; }
	}


	/// <inheritdoc/>
	/// <remarks>The change runs with the cancellation token of the dialog, like "Switch to Container…".</remarks>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		string name = _Schema.Name;
		progress.Report("oracle:schema.running".LookUp("Setting the default schema to $name…", ("name", name)));

		CatalogCommandContext context = new(_Context.Item, _Context.Owner, cancellationToken)
		{
			ConfigureConnections = _Context.ConfigureConnections,
			CanSaveConnection = _Context.CanSaveConnection
		};
		await context.ApplyToConnectionsAsync((m, n) => ((m is OracleProvider p) ? p.ChangeSchemaAsync(name, n) : Task.CompletedTask), _Save.Checked);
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
