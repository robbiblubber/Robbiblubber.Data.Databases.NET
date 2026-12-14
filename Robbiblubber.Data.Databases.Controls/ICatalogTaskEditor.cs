namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>Editors of tasks on database objects, for example an export, implement this interface; <see cref="CatalogTaskDialog"/>
///          shows them.</summary>
/// <remarks><para>A task editor holds the options of a task and the pages that edit them. The dialog adds the status line and the
///          buttons; the accept button calls <see cref="RunAsync"/>, which may take a while and reports its progress.</para>
///          <para>Unlike <see cref="ICatalogObjectEditor"/>, a task has no statements to show; it runs itself.</para></remarks>
[SupportedOSPlatform("windows")]
public interface ICatalogTaskEditor: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the input has changed; the dialog checks it again.</summary>
	public event EventHandler? InputChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the window title, for example "Export: main.db".</summary>
	public string Title { get; }


	/// <summary>Gets the pages; their <see cref="Control.Text"/> is the tab text.</summary>
	public IReadOnlyList<Control> Pages { get; }


	/// <summary>Gets why the task cannot run, NULL if the input is valid; the text is localized.</summary>
	public string? Error { get; }


	/// <summary>Gets the text of the button that runs the task, for example "&amp;Export".</summary>
	public string AcceptText { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Runs the task.</summary>
	/// <param name="progress">Progress; the texts are shown in the status line.</param>
	/// <param name="cancellationToken">Cancellation token; it is cancelled when the user stops the task.</param>
	/// <returns>Returns a message that the dialog shows when it stays open, for example where a file has been written; NULL closes
	///          the dialog.</returns>
	/// <remarks>The method is called on the thread of the dialog. It may ask the user, for example for a file name; it returns
	///          <see cref="string.Empty"/> if the user has cancelled, so the dialog stays open without a message. Errors are passed
	///          on and shown by the dialog.</remarks>
	public Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken);


	/// <summary>Gets the result of the dialog after the task has run.</summary>
	/// <returns>Returns the result, <see cref="CatalogCommandResult.None"/> if the catalog has not changed.</returns>
	public CatalogCommandResult GetResult();
}
