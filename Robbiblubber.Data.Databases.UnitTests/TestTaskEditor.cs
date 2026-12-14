namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements a task editor for tests with one text box; the text "!" is an input error.</summary>
[SupportedOSPlatform("windows")]
public sealed class TestTaskEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public TestTaskEditor()
	{
		Box = new TextBox();
		Box.TextChanged += (s, e) => InputChanged?.Invoke(this, EventArgs.Empty);
		Pages = [Box];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text box.</summary>
	public TextBox Box
	{
		get;
	}


	/// <summary>Gets or sets the task that a run waits for before it ends, NULL to end at once.</summary>
	public Task? Wait
	{
		get; set;
	}


	/// <summary>Gets or sets the message a run returns.</summary>
	public string? Message
	{
		get; set;
	} = "Done";


	/// <summary>Gets or sets an exception that a run throws, NULL to succeed.</summary>
	public Exception? Fail
	{
		get; set;
	}


	/// <summary>Gets the number of runs.</summary>
	public int Runs
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogTaskEditor                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? InputChanged;


	/// <inheritdoc/>
	public string Title
	{
		get { return "Test Task"; }
	}


	/// <inheritdoc/>
	public IReadOnlyList<Control> Pages
	{
		get;
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return ((Box.Text == "!") ? "Invalid input" : null); }
	}


	/// <inheritdoc/>
	public string AcceptText
	{
		get { return "&Run"; }
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		Runs++;
		progress.Report("Working");
		await Task.Yield();
		if(Wait is not null) { await Wait.WaitAsync(cancellationToken); }
		if(Fail is not null) { throw Fail; }

		return Message;
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		Box.Dispose();
	}
}
