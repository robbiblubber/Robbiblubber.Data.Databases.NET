namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Net;
using System.Text;
using System.Text.RegularExpressions;



/// <summary>This class finds sections of the help of rqoon that fit a question, so that Joey can answer questions about rqoon.</summary>
/// <remarks><para>The help has a directory per language with HTML pages. The pages of a language are read the first time they are
///          needed and split into sections at their headings. A section fits if words of the question occur in it; the headings
///          count more.</para>
///          <para>Without a help directory, nothing is found.</para></remarks>
internal sealed partial class _HelpIndex
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum length of the excerpts of a question.</summary>
	internal const int _MAX_LENGTH = 3000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of a heading.</summary>
	[GeneratedRegex(@"<h[1-3][^>]*>(?<t>.*?)</h[1-3]>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
	private static partial Regex _HeadingPattern();


	/// <summary>Pattern of scripts and styles.</summary>
	[GeneratedRegex(@"<(script|style)[^>]*>.*?</\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
	private static partial Regex _ScriptPattern();


	/// <summary>Pattern of a tag.</summary>
	[GeneratedRegex(@"<[^>]+>")]
	private static partial Regex _TagPattern();


	/// <summary>Pattern of white space.</summary>
	[GeneratedRegex(@"\s+")]
	private static partial Regex _SpacePattern();


	/// <summary>Pattern of a word.</summary>
	[GeneratedRegex(@"[\p{L}\p{N}_]{4,}")]
	private static partial Regex _WordPattern();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sections by language.</summary>
	private readonly Dictionary<string, IReadOnlyList<_Section>> _Sections = new(StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="directory">Directory of the help, NULL if there is none.</param>
	internal _HelpIndex(string? directory)
	{
		_Directory = directory;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the directory of the help, NULL if there is none.</summary>
	internal string? _Directory
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Splits a page into sections at its headings.</summary>
	/// <param name="html">HTML of the page.</param>
	/// <returns>Returns the sections: heading and plain text.</returns>
	internal static IReadOnlyList<_Section> _Parse(string html)
	{
		List<_Section> rval = [];
		html = _ScriptPattern().Replace(html, " ");

		MatchCollection headings = _HeadingPattern().Matches(html);
		int start = 0;
		string title = string.Empty;
		foreach(Match i in headings)
		{
			_Add(rval, title, html[start..i.Index]);
			title = _ToText(i.Groups["t"].Value);
			start = (i.Index + i.Length);
		}
		_Add(rval, title, html[start..]);
		return rval;
	}


	/// <summary>Gets the words of a text that are used to find sections.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the words in lower case.</returns>
	internal static IReadOnlySet<string> _GetWords(string text)
	{
		return _WordPattern().Matches(text).Select(m => m.Value.ToLowerInvariant()).ToHashSet();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Converts HTML to plain text.</summary>
	/// <param name="html">HTML.</param>
	/// <returns>Returns the text.</returns>
	private static string _ToText(string html)
	{
		return WebUtility.HtmlDecode(_SpacePattern().Replace(_TagPattern().Replace(html, " "), " ")).Trim();
	}


	/// <summary>Adds a section if it has text.</summary>
	/// <param name="sections">Sections.</param>
	/// <param name="title">Heading.</param>
	/// <param name="html">HTML of the section.</param>
	private static void _Add(List<_Section> sections, string title, string html)
	{
		string text = _ToText(html);
		if(text.Length > 0) { sections.Add(new _Section(title, text)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds the sections that fit a question.</summary>
	/// <param name="question">Question.</param>
	/// <param name="languages">Languages to look in, the first one with a help directory is used.</param>
	/// <returns>Returns the excerpts, NULL if nothing fits.</returns>
	internal string? _Find(string question, IEnumerable<string?> languages)
	{
		IReadOnlyList<_Section> sections = _GetSections(languages);
		if(sections.Count == 0) { return null; }

		IReadOnlySet<string> words = _GetWords(question);
		if(words.Count == 0) { return null; }

		List<(_Section Section, int Score)> found = [];
		foreach(_Section i in sections)
		{
			int score = 0;
			foreach(string j in words)
			{
				if(i._Title.Contains(j, StringComparison.OrdinalIgnoreCase)) { score += 3; }
				if(i._Text.Contains(j, StringComparison.OrdinalIgnoreCase)) { score++; }
			}
			if(score >= 3) { found.Add((i, score)); }
		}
		if(found.Count == 0) { return null; }

		StringBuilder rval = new();
		foreach((_Section Section, int Score) i in found.OrderByDescending(m => m.Score).Take(3))
		{
			string text = i.Section._Title + ": " + i.Section._Text;
			int room = (_MAX_LENGTH - rval.Length);
			if(room < 200) { break; }
			if(text.Length > room) { text = text[..room] + " ..."; }
			rval.Append(text).Append('\n');
		}
		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the sections of the first language that has a help directory.</summary>
	/// <param name="languages">Languages.</param>
	/// <returns>Returns the sections, empty if there is no help.</returns>
	private IReadOnlyList<_Section> _GetSections(IEnumerable<string?> languages)
	{
		if(_Directory is null) { return []; }

		foreach(string? i in languages)
		{
			if(string.IsNullOrWhiteSpace(i)) { continue; }

			lock(_Sections)
			{
				if(_Sections.TryGetValue(i, out IReadOnlyList<_Section>? known))
				{
					if(known.Count > 0) { return known; }
					continue;
				}

				List<_Section> rval = [];
				try
				{
					string folder = Path.Combine(_Directory, i);
					if(Directory.Exists(folder))
					{
						foreach(string j in Directory.EnumerateFiles(folder, "*.html"))
						{
							rval.AddRange(_Parse(File.ReadAllText(j)));
						}
					}
				}
				catch(Exception) {}
				_Sections[i] = rval;
				if(rval.Count > 0) { return rval; }
			}
		}
		return [];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Section                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class represents a section of the help.</summary>
	/// <param name="_Title">Heading.</param>
	/// <param name="_Text">Plain text.</param>
	internal sealed record _Section(string _Title, string _Text);
}
