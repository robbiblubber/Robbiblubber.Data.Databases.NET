namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.IO.Enumeration;



/// <summary>This class represents a source of a connection: a file or a folder with a filter, which Joey can list, search and
///          read (<see cref="_SourceFiles"/>).</summary>
internal sealed class _Source
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Characters that separate the patterns of a filter.</summary>
	private static readonly char[] _SEPARATORS = [';', ',', ' ', '\t'];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="path">Path of the file or folder.</param>
	/// <param name="filter">Patterns of the file names of a folder, separated by semicolons, empty for all files.</param>
	/// <param name="description">Description for Joey, empty for none.</param>
	internal _Source(string path, string filter = "", string description = "")
	{
		_Path = path;
		_Filter = filter;
		_Description = description;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the path of the file or folder.</summary>
	internal string _Path
	{
		get; set;
	}


	/// <summary>Gets or sets the patterns of the file names of a folder, separated by semicolons, empty for all files.</summary>
	/// <remarks>Patterns use <c>*</c> and <c>?</c>, for example <c>*.cs; *.sql</c>; they are compared without regard to case.</remarks>
	internal string _Filter
	{
		get; set;
	}


	/// <summary>Gets or sets the description for Joey, empty for none.</summary>
	internal string _Description
	{
		get; set;
	}


	/// <summary>Gets if the source is an existing folder.</summary>
	internal bool _IsFolder
	{
		get { return Directory.Exists(_Path); }
	}


	/// <summary>Gets if the file or folder exists.</summary>
	internal bool _Exists
	{
		get { return (File.Exists(_Path) || Directory.Exists(_Path)); }
	}


	/// <summary>Gets the patterns of the filter; an empty filter gives <c>*</c>.</summary>
	internal IReadOnlyList<string> _Patterns
	{
		get
		{
			string[] rval = _Filter.Split(_SEPARATORS, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			return ((rval.Length == 0) ? ["*"] : rval);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if a file name matches the filter.</summary>
	/// <param name="fileName">File name without folder.</param>
	/// <returns>Returns TRUE if it matches, otherwise returns FALSE.</returns>
	internal bool _Matches(string fileName)
	{
		return _Patterns.Any(m => FileSystemName.MatchesSimpleExpression(m, fileName, true));
	}
}
