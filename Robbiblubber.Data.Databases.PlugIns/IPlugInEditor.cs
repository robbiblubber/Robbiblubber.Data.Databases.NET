namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>Plug-in commands access the SQL editor of the active script tab through this interface.</summary>
public interface IPlugInEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of the editor.</summary>
	public string Text { get; }


	/// <summary>Gets the selected text, an empty string if nothing is selected.</summary>
	public string SelectedText { get; }


	/// <summary>Gets if the text cannot be changed, for example while a script is executed.</summary>
	public bool IsReadOnly { get; }


	/// <summary>Gets the start of the selection, or the position of the cursor if nothing is selected.</summary>
	public int SelectionStart { get; }


	/// <summary>Gets the length of the selection, 0 if nothing is selected.</summary>
	public int SelectionLength { get; }


	/// <summary>Gets the statement at the cursor, which Ctrl+Enter executes and the editor highlights; NULL if the cursor is not
	///          in a statement.</summary>
	/// <remarks><see cref="SqlStatement.Start"/> and <see cref="SqlStatement.Length"/> are positions in <see cref="Text"/>, so
	///          <see cref="Replace"/> can replace the statement.</remarks>
	public SqlStatement? CurrentStatement { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Inserts text at the cursor, replacing the selection; the change can be undone.</summary>
	/// <param name="text">Text.</param>
	/// <exception cref="InvalidOperationException">Thrown when the editor is read-only.</exception>
	public void Insert(string text);


	/// <summary>Replaces a part of the text, for example the current statement; the change can be undone.</summary>
	/// <param name="start">Start of the part.</param>
	/// <param name="length">Length of the part; 0 to insert the text at <paramref name="start"/>.</param>
	/// <param name="text">Text.</param>
	/// <remarks>The new text is selected afterwards.</remarks>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the part is not within the text.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the editor is read-only.</exception>
	public void Replace(int start, int length, string text);


	/// <summary>Selects a part of the text and scrolls it into view.</summary>
	/// <param name="start">Start of the part.</param>
	/// <param name="length">Length of the part; 0 to place the cursor at <paramref name="start"/>.</param>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the part is not within the text.</exception>
	public void Select(int start, int length);


	/// <summary>Gets the text that F5 executes: the selection, or the whole text if nothing is selected.</summary>
	/// <param name="offset">Returns the position of the text in <see cref="Text"/>.</param>
	/// <returns>Returns the text.</returns>
	public string GetExecutionText(out int offset);
}
