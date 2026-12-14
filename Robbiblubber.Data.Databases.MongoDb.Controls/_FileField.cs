namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements a field for the name of a file or a directory with a "…" button that opens a dialog, for the
///          export, the import, the dump and the restore.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _FileField: TableLayoutPanel
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	internal _FileField(): base()
	{
		Dock = DockStyle.Fill;
		AutoSize = true;
		ColumnCount = 2;
		RowCount = 1;
		Margin = new Padding(0, 3, 0, 3);
		ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		Controls.Add(Box, 0, 0);
		Controls.Add(BrowseButton, 1, 0);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text box.</summary>
	internal TextBox Box
	{
		get;
	} = new() { Dock = DockStyle.Fill, Margin = new Padding(0) };


	/// <summary>Gets the "…" button.</summary>
	internal Button BrowseButton
	{
		get;
	} = new() { Text = "…", AutoSize = true, MinimumSize = new Size(32, 23), Margin = new Padding(6, 0, 0, 0), UseVisualStyleBackColor = true };


	/// <summary>Gets the full path of the file or directory, NULL if the input is empty or no valid path.</summary>
	internal string? FullPath
	{
		get
		{
			string text = Box.Text.Trim();
			if(text.Length == 0) { return null; }

			try { return Path.GetFullPath(text); }
			catch(Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
		}
	}


	/// <summary>Gets the file the user has chosen in the file dialog of <see cref="Browse"/> with a prompt to replace it, NULL for none.</summary>
	internal string? Confirmed
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lets the user choose the file in a file dialog that starts at the current file.</summary>
	/// <param name="save">Determines if a file is saved; the dialog then asks before an existing file is replaced.</param>
	/// <param name="filter">Filter of the dialog.</param>
	/// <param name="extension">Default extension, without dot.</param>
	/// <returns>Returns TRUE if the user has chosen a file.</returns>
	internal bool Browse(bool save, string filter, string extension)
	{
		using FileDialog d = (save ? new SaveFileDialog { OverwritePrompt = true } : new OpenFileDialog { CheckFileExists = true });
		d.Filter = filter;
		d.DefaultExt = extension;
		if(FullPath is string file)
		{
			d.FileName = Path.GetFileName(file);
			string? dir = Path.GetDirectoryName(file);
			if((!string.IsNullOrEmpty(dir)) && Directory.Exists(dir)) { d.InitialDirectory = dir; }
		}

		if(d.ShowDialog(FindForm()) != DialogResult.OK) { return false; }
		Box.Text = d.FileName;
		Confirmed = (save ? Path.GetFullPath(d.FileName) : null);
		return true;
	}


	/// <summary>Lets the user choose a directory in a folder dialog that starts at the current directory.</summary>
	/// <param name="description">Description of the dialog.</param>
	/// <returns>Returns TRUE if the user has chosen a directory.</returns>
	internal bool BrowseFolder(string description)
	{
		using FolderBrowserDialog d = new() { Description = description, UseDescriptionForTitle = true, ShowNewFolderButton = true };
		if((FullPath is string dir) && Directory.Exists(dir)) { d.InitialDirectory = dir; }

		if(d.ShowDialog(FindForm()) != DialogResult.OK) { return false; }
		Box.Text = d.SelectedPath;
		return true;
	}
}
