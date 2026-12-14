namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Globalization;
using System.Text;



/// <summary>This class lists, searches and reads the files of the sources of a connection for the tools of Joey
///          (<see cref="_ChatTools"/>).</summary>
/// <remarks><para>Files are named for the model by the label of their source and their path in it, for example
///          <c>OrderService/src/Order.cs</c>; the label is the name of the folder or file, made unique with a number. Full paths
///          are accepted as well, but only files of the sources can be read.</para>
///          <para>Hidden and system files and the folders in <see cref="_SKIPPED_FOLDERS"/> are left out; files larger than
///          <see cref="_MAX_FILE_SIZE"/> and files that look binary are listed but not searched or read.</para>
///          <para>The methods can be called on any thread; they read the file system each time.</para></remarks>
internal sealed class _SourceFiles
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of files that a list returns.</summary>
	internal const int _MAX_LISTED = 200;

	/// <summary>Maximum number of lines that a search returns.</summary>
	internal const int _MAX_MATCHES = 100;

	/// <summary>Maximum number of files that are looked at.</summary>
	internal const int _MAX_FILES = 20000;

	/// <summary>Maximum size of a file that is searched or read, in bytes.</summary>
	internal const long _MAX_FILE_SIZE = (2 * 1024 * 1024);

	/// <summary>Maximum number of lines that are read at once.</summary>
	internal const int _MAX_LINES = 400;

	/// <summary>Number of lines that are read if no number is given.</summary>
	internal const int _DEFAULT_LINES = 200;

	/// <summary>Maximum length of a line in a search result.</summary>
	internal const int _MAX_LINE_LENGTH = 300;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folders that are left out: version control, build output, packages and settings of tools.</summary>
	private static readonly HashSet<string> _SKIPPED_FOLDERS = new(StringComparer.OrdinalIgnoreCase)
	{
		".git", ".svn", ".hg", ".vs", ".vscode", ".idea", "bin", "obj", "node_modules", "packages", "__pycache__", ".venv", "venv", "target", "dist"
	};

	/// <summary>Options of the enumeration of a folder.</summary>
	private static readonly EnumerationOptions _OPTIONS = new() { RecurseSubdirectories = false, IgnoreInaccessible = true,
																  AttributesToSkip = (FileAttributes.Hidden | FileAttributes.System) };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sources with their labels.</summary>
	private readonly List<(_Source Source, string Label)> _Roots = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="sources">Sources; the list is copied.</param>
	internal _SourceFiles(IEnumerable<_Source> sources)
	{
		HashSet<string> labels = new(StringComparer.OrdinalIgnoreCase);
		foreach(_Source i in sources)
		{
			string path = i._Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
			string name = Path.GetFileName(path);
			if(name.Length == 0) { name = "source"; }

			string label = name;
			for(int n = 2; !labels.Add(label); n++) { label = name + "~" + n.ToString(CultureInfo.InvariantCulture); }
			_Roots.Add((new _Source(path, i._Filter, i._Description), label));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if there are no sources.</summary>
	internal bool _IsEmpty
	{
		get { return (_Roots.Count == 0); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if a file matches a pattern of the model.</summary>
	/// <param name="name">Name of the file for the model.</param>
	/// <param name="pattern">Pattern with <c>*</c> and <c>?</c>, compared with the file name or the whole name, or a part of the
	///                       name; NULL or empty for all files.</param>
	/// <returns>Returns TRUE if the file matches, otherwise returns FALSE.</returns>
	private static bool _MatchesPattern(string name, string? pattern)
	{
		if(string.IsNullOrWhiteSpace(pattern)) { return true; }

		pattern = pattern.Trim().Replace('\\', '/');
		if(pattern.Contains('*') || pattern.Contains('?'))
		{
			return (System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(pattern, name.AsSpan(name.LastIndexOf('/') + 1), true) ||
					System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(pattern, name, true));
		}
		return name.Contains(pattern, StringComparison.OrdinalIgnoreCase);
	}


	/// <summary>Reads a file as text, if it is not too large and does not look binary.</summary>
	/// <param name="path">Path.</param>
	/// <returns>Returns the text, NULL if the file is not read.</returns>
	private static string? _ReadText(string path)
	{
		FileInfo file = new(path);
		if((!file.Exists) || (file.Length > _MAX_FILE_SIZE)) { return null; }

		string rval = File.ReadAllText(path);
		return (rval.Contains('\0') ? null : rval);
	}


	/// <summary>Splits a text into lines.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the lines.</returns>
	private static string[] _SplitLines(string text)
	{
		return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
	}


	/// <summary>Determines if a path is in a folder and not in a folder that is left out.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="path">Full path.</param>
	/// <returns>Returns the path relative to the folder, NULL if it is not in it.</returns>
	private static string? _GetRelativePath(string folder, string path)
	{
		string root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
		if(!path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) { return null; }

		string rval = path[root.Length..];
		string[] parts = rval.Split(Path.DirectorySeparatorChar);
		if(parts.Take(parts.Length - 1).Any(m => _SKIPPED_FOLDERS.Contains(m))) { return null; }
		return rval.Replace(Path.DirectorySeparatorChar, '/');
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the files of the sources.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names for the model and the full paths, at most <see cref="_MAX_FILES"/>.</returns>
	internal IEnumerable<(string Name, string Path)> _GetFiles(CancellationToken cancellationToken = default)
	{
		HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
		int count = 0;
		foreach((_Source source, string label) in _Roots)
		{
			if(File.Exists(source._Path))
			{
				string path = Path.GetFullPath(source._Path);
				if(seen.Add(path))
				{
					if(++count > _MAX_FILES) { yield break; }
					yield return (label, path);
				}
				continue;
			}
			if(!Directory.Exists(source._Path)) { continue; }

			Stack<string> folders = new();
			folders.Push(Path.GetFullPath(source._Path));
			while(folders.Count > 0)
			{
				cancellationToken.ThrowIfCancellationRequested();
				string folder = folders.Pop();

				List<string> files;
				List<string> subfolders;
				try
				{
					files = Directory.EnumerateFiles(folder, "*", _OPTIONS).OrderBy(m => m, StringComparer.OrdinalIgnoreCase).ToList();
					subfolders = Directory.EnumerateDirectories(folder, "*", _OPTIONS).Where(m => !_SKIPPED_FOLDERS.Contains(Path.GetFileName(m)))
																					  .OrderByDescending(m => m, StringComparer.OrdinalIgnoreCase).ToList();
				}
				catch(IOException) { continue; }
				catch(UnauthorizedAccessException) { continue; }

				foreach(string i in files)
				{
					if((!source._Matches(Path.GetFileName(i))) || (!seen.Add(i))) { continue; }
					if(++count > _MAX_FILES) { yield break; }
					yield return (label + "/" + _GetRelativePath(source._Path, i), i);
				}
				foreach(string i in subfolders) { folders.Push(i); }
			}
		}
	}


	/// <summary>Gets the full path of a file of the sources.</summary>
	/// <param name="name">Name for the model (label and path in the source) or full path.</param>
	/// <returns>Returns the name for the model and the full path, NULL if it is not an existing file of the sources.</returns>
	internal (string Name, string Path)? _Resolve(string name)
	{
		name = name.Trim().Trim('"', '\'', '`');
		if(name.Length == 0) { return null; }

		try
		{
			if(Path.IsPathRooted(name))
			{
				string path = Path.GetFullPath(name);
				foreach((_Source source, string label) in _Roots)
				{
					if(File.Exists(source._Path))
					{
						if(string.Equals(Path.GetFullPath(source._Path), path, StringComparison.OrdinalIgnoreCase)) { return (label, path); }
					}
					else if((_GetRelativePath(source._Path, path) is string relative) && source._Matches(Path.GetFileName(path)) && File.Exists(path))
					{
						return (label + "/" + relative, path);
					}
				}
				return null;
			}

			name = name.Replace('\\', '/').TrimStart('/');
			int slash = name.IndexOf('/');
			string first = ((slash < 0) ? name : name[..slash]);
			string rest = ((slash < 0) ? string.Empty : name[(slash + 1)..]);
			foreach((_Source source, string label) in _Roots.Where(m => string.Equals(m.Label, first, StringComparison.OrdinalIgnoreCase)))
			{
				if(File.Exists(source._Path))
				{
					if(rest.Length == 0) { return (label, Path.GetFullPath(source._Path)); }
					continue;
				}
				if(rest.Length == 0) { continue; }

				string path = Path.GetFullPath(Path.Combine(source._Path, rest.Replace('/', Path.DirectorySeparatorChar)));
				if((_GetRelativePath(source._Path, path) is string relative) && source._Matches(Path.GetFileName(path)) && File.Exists(path))
				{
					return (label + "/" + relative, path);
				}
			}
		}
		catch(ArgumentException) {}
		catch(NotSupportedException) {}
		catch(PathTooLongException) {}
		return null;
	}


	/// <summary>Describes the sources for the instructions.</summary>
	/// <returns>Returns one line per source.</returns>
	internal string _Describe()
	{
		StringBuilder rval = new();
		foreach((_Source source, string label) in _Roots)
		{
			rval.Append("- ").Append(label);
			if(File.Exists(source._Path))
			{
				rval.Append(" (file)");
			}
			else if(Directory.Exists(source._Path))
			{
				rval.Append(" (folder").Append((source._Filter.Trim().Length > 0) ? (", files " + string.Join(", ", source._Patterns)) : string.Empty).Append(')');
			}
			else { rval.Append(" (not found)"); }

			if(source._Description.Trim().Length > 0) { rval.Append(": ").Append(source._Description.Trim().Replace('\n', ' ')); }
			rval.Append('\n');
		}
		return rval.ToString();
	}


	/// <summary>Lists the files of the sources.</summary>
	/// <param name="pattern">Pattern (see <see cref="_MatchesPattern"/>), NULL or empty for all files.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns one file per line with its size.</returns>
	internal string _List(string? pattern, CancellationToken cancellationToken = default)
	{
		StringBuilder rval = new();
		int count = 0;
		foreach((string name, string path) in _GetFiles(cancellationToken))
		{
			if(!_MatchesPattern(name, pattern)) { continue; }
			if(++count > _MAX_LISTED) { continue; }

			long size = 0;
			try
			{
				size = new FileInfo(path).Length;
			}
			catch(IOException) {}
			rval.Append(name).Append(" (").Append(Math.Max(1, ((size + 1023) / 1024)).ToString(CultureInfo.InvariantCulture)).Append(" KB)\n");
		}
		if(count == 0) { return "No file found."; }
		if(count > _MAX_LISTED) { rval.Append('(').Append(count - _MAX_LISTED).Append(" more files; use a pattern to narrow the list)\n"); }
		return rval.ToString();
	}


	/// <summary>Searches the files of the sources for a text.</summary>
	/// <param name="text">Text; it is compared without regard to case.</param>
	/// <param name="pattern">Pattern of the files (see <see cref="_MatchesPattern"/>), NULL or empty for all files.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the lines that contain the text, one per line with the file name and the line number.</returns>
	internal string _Search(string text, string? pattern, CancellationToken cancellationToken = default)
	{
		text = text.Trim();
		if(text.Length == 0) { return "No text given."; }

		StringBuilder rval = new();
		int count = 0;
		HashSet<string> files = new(StringComparer.OrdinalIgnoreCase);
		foreach((string name, string path) in _GetFiles(cancellationToken))
		{
			if(!_MatchesPattern(name, pattern)) { continue; }

			string? content;
			try
			{
				content = _ReadText(path);
			}
			catch(IOException) { continue; }
			catch(UnauthorizedAccessException) { continue; }
			if((content is null) || (content.IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0)) { continue; }

			string[] lines = _SplitLines(content);
			for(int n = 0; n < lines.Length; n++)
			{
				if(lines[n].IndexOf(text, StringComparison.OrdinalIgnoreCase) < 0) { continue; }

				files.Add(name);
				if(++count > _MAX_MATCHES) { continue; }

				string line = lines[n].Trim();
				if(line.Length > _MAX_LINE_LENGTH) { line = line[.._MAX_LINE_LENGTH] + "…"; }
				rval.Append(name).Append(':').Append((n + 1).ToString(CultureInfo.InvariantCulture)).Append(": ").Append(line).Append('\n');
			}
		}
		if(count == 0) { return "Not found."; }
		if(count > _MAX_MATCHES)
		{
			rval.Append('(').Append(count).Append(" lines in ").Append(files.Count).Append(" files; only the first ").Append(_MAX_MATCHES)
				.Append(" are shown; search for a longer text or narrow the files with a pattern)\n");
		}
		return rval.ToString();
	}


	/// <summary>Reads lines of a file of the sources.</summary>
	/// <param name="name">Name for the model or full path.</param>
	/// <param name="start">Number of the first line, from 1.</param>
	/// <param name="count">Number of lines, at most <see cref="_MAX_LINES"/>; 0 or less for <see cref="_DEFAULT_LINES"/>.</param>
	/// <returns>Returns the lines with their numbers, or why the file is not read.</returns>
	internal string _Read(string name, int start = 1, int count = 0)
	{
		(string Name, string Path)? resolved = _Resolve(name);
		if(resolved is null) { return "Not a file of the sources: " + name + ". Use list_files to find the names."; }
		(string Name, string Path) file = resolved.Value;

		string? content;
		try
		{
			content = _ReadText(file.Path);
		}
		catch(Exception ex) when ((ex is IOException) || (ex is UnauthorizedAccessException)) { return "Error: " + ex.Message; }
		if(content is null) { return "The file " + file.Name + " is too large or not a text file."; }

		string[] lines = _SplitLines(content);
		if((lines.Length > 1) && (lines[^1].Length == 0)) { lines = lines[..^1]; }
		start = Math.Max(1, start);
		count = ((count <= 0) ? _DEFAULT_LINES : Math.Min(count, _MAX_LINES));
		if(start > lines.Length) { return "The file " + file.Name + " has only " + lines.Length.ToString(CultureInfo.InvariantCulture) + " lines."; }

		int end = Math.Min(lines.Length, (start + count - 1));
		StringBuilder rval = new();
		rval.Append(file.Name).Append(", lines ").Append(start).Append('-').Append(end).Append(" of ").Append(lines.Length).Append(":\n");
		for(int n = start; n <= end; n++) { rval.Append(n.ToString(CultureInfo.InvariantCulture)).Append(": ").Append(lines[n - 1]).Append('\n'); }
		if(end < lines.Length) { rval.Append("(more lines follow; read on with start ").Append(end + 1).Append(")\n"); }
		return rval.ToString();
	}
}
