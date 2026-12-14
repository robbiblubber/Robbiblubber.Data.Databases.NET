namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>Editors of database objects implement this interface; <see cref="CatalogObjectDialog"/> shows them.</summary>
/// <remarks><para>An editor holds the definition of an object, for example of an index, and the pages that edit it. The dialog
///          adds the "SQL" page with the statements of <see cref="GetStatements"/> and the buttons; "Apply" and "OK" call
///          <see cref="ApplyAsync"/>.</para>
///          <para>Editors of the providers implement this interface each in their own way; what they have in common is in the
///          dialog and in helpers like <see cref="CatalogEditorPage"/>.</para></remarks>
[SupportedOSPlatform("windows")]
public interface ICatalogObjectEditor: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the input has changed; the dialog checks it again and updates the SQL.</summary>
	public event EventHandler? InputChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the window title, for example "New Index" or "Index Properties: ix_name".</summary>
	public string Title { get; }


	/// <summary>Gets the pages; their <see cref="Control.Text"/> is the tab text.</summary>
	public IReadOnlyList<Control> Pages { get; }


	/// <summary>Gets if the object cannot be changed; the dialog only shows it.</summary>
	public bool IsReadOnly { get; }


	/// <summary>Gets why the input cannot be applied, NULL if it is valid; the text is localized.</summary>
	public string? Error { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statements that create or change the object.</summary>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing would change.</returns>
	public IReadOnlyList<string> GetStatements();


	/// <summary>Executes the statements.</summary>
	/// <param name="statements">Statements of <see cref="GetStatements"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statements have been executed.</returns>
	/// <remarks>Implementations execute the statements in one transaction, usually with
	///          <see cref="CatalogBase.ExecuteScriptAsync"/>; errors are passed on and shown by the dialog.</remarks>
	public Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken);


	/// <summary>Called after the statements have been executed: the editor now edits the object as it is in the database.</summary>
	/// <remarks>An editor for a new object becomes an editor of the created object, so "Apply" can be used more than once.</remarks>
	public void Applied();


	/// <summary>Gets the result of the dialog after the statements have been executed.</summary>
	/// <returns>Returns the result, usually with the object to select in the explorer.</returns>
	public CatalogCommandResult GetResult();
}
