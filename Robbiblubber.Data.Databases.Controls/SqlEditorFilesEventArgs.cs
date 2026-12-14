namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the arguments for the <see cref="SqlEditor.FilesDropped"/> event.</summary>
public sealed class SqlEditorFilesEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="files">Paths of the files.</param>
	/// <exception cref="ArgumentNullException">Thrown when the list of files is NULL.</exception>
	public SqlEditorFilesEventArgs(IEnumerable<string> files)
	{
		ArgumentNullException.ThrowIfNull(files);

		Files = files.ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the paths of the files, in the order of the drag source.</summary>
	public IReadOnlyList<string> Files
	{
		get;
	}
}
