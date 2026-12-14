namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements an object editor for tests with one text box whose lines are the statements.</summary>
[SupportedOSPlatform("windows")]
public sealed class TestObjectEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="readOnly">Determines if the editor is read-only.</param>
	public TestObjectEditor(bool readOnly = false)
	{
		IsReadOnly = readOnly;
		Box = new TextBox { Multiline = true };
		Box.TextChanged += (s, e) => InputChanged?.Invoke(this, EventArgs.Empty);
		Pages = [Box];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text box; each non-empty line is a statement, the text "!" is an input error.</summary>
	public TextBox Box
	{
		get;
	}


	/// <summary>Gets the statements that have been applied.</summary>
	public List<string> Executed
	{
		get;
	} = [];


	/// <summary>Gets the number of calls of <see cref="Applied"/>.</summary>
	public int AppliedCount
	{
		get; private set;
	}


	/// <summary>Gets or sets an exception that applying throws, NULL to succeed.</summary>
	public Exception? Fail
	{
		get; set;
	}


	/// <summary>Gets if the editor has been disposed.</summary>
	public bool IsDisposed
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogObjectEditor                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? InputChanged;


	/// <inheritdoc/>
	public string Title
	{
		get { return "Test Editor"; }
	}


	/// <inheritdoc/>
	public IReadOnlyList<Control> Pages
	{
		get;
	}


	/// <inheritdoc/>
	public bool IsReadOnly
	{
		get;
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return ((Box.Text == "!") ? "Invalid input" : null); }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return Box.Lines.Where(m => m.Trim().Length > 0).ToArray();
	}


	/// <inheritdoc/>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		await Task.Yield();
		if(Fail is not null) { throw Fail; }
		Executed.AddRange(statements);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		AppliedCount++;
		Box.Text = string.Empty;
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, null, CatalogKind.Table, "x");
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		IsDisposed = true;
		Box.Dispose();
	}
}
