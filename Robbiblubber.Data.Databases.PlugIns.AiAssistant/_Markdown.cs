namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Text;
using System.Text.RegularExpressions;



/// <summary>This class splits answers of the model into text and code blocks and the text into formatted runs.</summary>
/// <remarks>Only what answers about SQL use is recognized: fenced code blocks (<c>```sql</c>), tables, headings, lists,
///          horizontal rules, <c>**bold**</c> and <c>`code`</c>. Everything else is shown as it is.</remarks>
internal static partial class _Markdown
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Pattern of a fence line: indentation, at least three backticks or tildes, an optional language.</summary>
	/// <remarks>Fences are recognized with any indentation, because models indent code blocks in list items.</remarks>
	[GeneratedRegex(@"^(?<i>[ \t]*)(?<fence>`{3,}|~{3,})\s*(?<lang>[^`\s]*)[^`]*$")]
	private static partial Regex _FencePattern();


	/// <summary>Pattern of inline formatting: <c>**bold**</c>, <c>__bold__</c> or <c>`code`</c>.</summary>
	[GeneratedRegex(@"\*\*(?<b>[^*]+)\*\*|__(?<b>[^_]+)__|`(?<c>[^`]+)`")]
	private static partial Regex _InlinePattern();


	/// <summary>Pattern of a heading.</summary>
	[GeneratedRegex(@"^ {0,3}#{1,6}\s+(?<t>.*?)\s*#*\s*$")]
	private static partial Regex _HeadingPattern();


	/// <summary>Pattern of the delimiter row of a table, for example <c>|---|:--:|</c>.</summary>
	[GeneratedRegex(@"^\s*\|?\s*:?-{1,}:?\s*(\|\s*:?-{1,}:?\s*)*\|?\s*$")]
	private static partial Regex _TableDelimiterPattern();


	/// <summary>Pattern of a horizontal rule.</summary>
	[GeneratedRegex(@"^ {0,3}([-*_])(\s*\1){2,}\s*$")]
	private static partial Regex _RulePattern();


	/// <summary>Pattern of an item of an unordered list.</summary>
	[GeneratedRegex(@"^(?<i>\s*)[-*+]\s+(?<t>.*)$")]
	private static partial Regex _ListPattern();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Splits a text into text and code blocks.</summary>
	/// <param name="text">Text, also an incomplete answer that is still being received.</param>
	/// <returns>Returns the blocks in their order; a code block whose closing fence is missing is not complete.</returns>
	internal static IReadOnlyList<_Block> _Split(string text)
	{
		List<_Block> rval = [];
		StringBuilder current = new();
		string? fence = null;
		string language = string.Empty;
		int indent = 0;

		void flushText()
		{
			rval.AddRange(_SplitTables(current.ToString()));
			current.Clear();
		}

		foreach(string line in text.Replace("\r\n", "\n").Split('\n'))
		{
			Match m = _FencePattern().Match(line);
			if(fence is null)
			{
				if(m.Success)
				{
					flushText();
					fence = m.Groups["fence"].Value;
					language = m.Groups["lang"].Value.ToLowerInvariant();
					indent = m.Groups["i"].Value.Replace("\t", "    ").Length;
					continue;
				}
				current.Append(line).Append('\n');
			}
			else
			{
				if(m.Success && (m.Groups["lang"].Length == 0) && (m.Groups["fence"].Value[0] == fence[0]) && (m.Groups["fence"].Length >= fence.Length))
				{
					rval.Add(new _Block(true, current.ToString().TrimEnd('\n'), language, true));
					current.Clear();
					fence = null;
					continue;
				}
				current.Append(_Unindent(line, indent)).Append('\n');
			}
		}

		if(fence is null)
		{
			flushText();
		}
		else { rval.Add(new _Block(true, current.ToString().TrimEnd('\n'), language, false)); }
		return rval;
	}


	/// <summary>Gets the cells of a table block.</summary>
	/// <param name="text">Text of a table block: the header, the delimiter row and the rows.</param>
	/// <returns>Returns the header and the rows, without inline formatting; rows have as many cells as the header.</returns>
	internal static (string[] Header, string[][] Rows) _GetTable(string text)
	{
		string[] lines = text.Split('\n');
		string[] header = _GetCells(lines[0]);
		string[][] rows = lines.Skip(2).Where(m => m.Trim().Length > 0).Select(m =>
		{
			string[] cells = _GetCells(m);
			return Enumerable.Range(0, header.Length).Select(n => ((n < cells.Length) ? cells[n] : string.Empty)).ToArray();
		}).ToArray();
		return (header, rows);
	}


	/// <summary>Gets the formatted runs of a text block.</summary>
	/// <param name="text">Text of a text block.</param>
	/// <returns>Returns the runs; line breaks are part of the texts.</returns>
	internal static IReadOnlyList<_Run> _Format(string text)
	{
		List<_Run> rval = [];
		string[] lines = text.Split('\n');
		for(int i = 0; i < lines.Length; i++)
		{
			string line = lines[i];
			string end = ((i < (lines.Length - 1)) ? "\n" : string.Empty);

			Match h = _HeadingPattern().Match(line);
			if(h.Success)
			{
				rval.Add(new _Run(_StripInline(h.Groups["t"].Value) + end, _RunStyle.HEADING));
				continue;
			}

			if(_RulePattern().IsMatch(line))
			{
				if(end.Length > 0) { rval.Add(new _Run(end, _RunStyle.NORMAL)); }
				continue;
			}

			Match l = _ListPattern().Match(line);
			if(l.Success)
			{
				line = l.Groups["i"].Value + "• " + l.Groups["t"].Value;
			}

			int pos = 0;
			foreach(Match m in _InlinePattern().Matches(line))
			{
				if(m.Index > pos) { rval.Add(new _Run(line[pos..m.Index], _RunStyle.NORMAL)); }
				rval.Add(m.Groups["c"].Success ? new _Run(m.Groups["c"].Value, _RunStyle.CODE) : new _Run(m.Groups["b"].Value, _RunStyle.BOLD));
				pos = (m.Index + m.Length);
			}
			rval.Add(new _Run(line[pos..] + end, _RunStyle.NORMAL));
		}
		return rval.Where(m => m._Text.Length > 0).ToList();
	}


	/// <summary>Gets if a code block holds SQL that can be inserted into the editor: SQL, no language or an unknown one.</summary>
	/// <param name="block">Block.</param>
	/// <returns>Returns TRUE for SQL, otherwise returns FALSE.</returns>
	internal static bool _IsSql(_Block block)
	{
		return block._Language switch
		{
			"" or "sql" or "plsql" or "pgsql" or "postgresql" or "mysql" or "sqlite" or "tsql" or "oracle" or "mariadb" or "psql" => true,
			_ => false
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Splits text into text and table blocks.</summary>
	/// <param name="text">Text outside of code blocks.</param>
	/// <returns>Returns the blocks; a table is a line with cells, the delimiter row and the following lines with cells.</returns>
	private static IEnumerable<_Block> _SplitTables(string text)
	{
		List<_Block> rval = [];
		string[] lines = text.TrimEnd('\n').Split('\n');
		StringBuilder current = new();

		void flush(bool table)
		{
			string t = current.ToString().Trim('\n');
			if(t.Trim().Length > 0) { rval.Add(new _Block(false, t, string.Empty, true, table)); }
			current.Clear();
		}

		int i = 0;
		while(i < lines.Length)
		{
			if(lines[i].Contains('|') && ((i + 1) < lines.Length) && lines[i + 1].Contains('-') && _TableDelimiterPattern().IsMatch(lines[i + 1]) &&
			   (_GetCells(lines[i]).Length == _GetCells(lines[i + 1]).Length))
			{
				flush(false);
				current.Append(lines[i]).Append('\n').Append(lines[i + 1]).Append('\n');
				i += 2;
				while((i < lines.Length) && lines[i].Contains('|') && (lines[i].Trim().Length > 0)) { current.Append(lines[i++]).Append('\n'); }
				flush(true);
				continue;
			}
			current.Append(lines[i++]).Append('\n');
		}
		flush(false);
		return rval;
	}


	/// <summary>Gets the cells of a line of a table.</summary>
	/// <param name="line">Line.</param>
	/// <returns>Returns the cells without the outer pipes and without inline formatting; <c>\|</c> stands for a pipe.</returns>
	private static string[] _GetCells(string line)
	{
		string t = line.Trim();
		if(t.StartsWith('|')) { t = t[1..]; }
		if(t.EndsWith('|') && (!t.EndsWith("\\|"))) { t = t[..^1]; }

		List<string> rval = [];
		StringBuilder cell = new();
		for(int i = 0; i < t.Length; i++)
		{
			if((t[i] == '\\') && ((i + 1) < t.Length) && (t[i + 1] == '|'))
			{
				cell.Append('|');
				i++;
			}
			else if(t[i] == '|')
			{
				rval.Add(_StripInline(cell.ToString().Trim()));
				cell.Clear();
			}
			else { cell.Append(t[i]); }
		}
		rval.Add(_StripInline(cell.ToString().Trim()));
		return rval.ToArray();
	}


	/// <summary>Removes the indentation of the fence from a line of a code block.</summary>
	/// <param name="line">Line.</param>
	/// <param name="indent">Indentation of the fence in spaces; a tab counts as four spaces.</param>
	/// <returns>Returns the line without up to that much leading white space.</returns>
	private static string _Unindent(string line, int indent)
	{
		int width = 0;
		int pos = 0;
		while((pos < line.Length) && (width < indent) && ((line[pos] == ' ') || (line[pos] == '\t')))
		{
			width += ((line[pos] == '\t') ? 4 : 1);
			pos++;
		}
		return line[pos..];
	}


	/// <summary>Removes inline formatting from a text.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the plain text.</returns>
	private static string _StripInline(string text)
	{
		return _InlinePattern().Replace(text, m => (m.Groups["c"].Success ? m.Groups["c"].Value : m.Groups["b"].Value));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Block                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class represents a block of an answer: text or code.</summary>
	/// <param name="_IsCode">Determines if the block is a code block.</param>
	/// <param name="_Text">Text of the block, without fences.</param>
	/// <param name="_Language">Language of a code block in lower case, empty if none is given.</param>
	/// <param name="_IsComplete">Determines if a code block has its closing fence.</param>
	/// <param name="_IsTable">Determines if the block is a table (<see cref="_GetTable"/>).</param>
	internal sealed record _Block(bool _IsCode, string _Text, string _Language, bool _IsComplete, bool _IsTable = false);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Run                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class represents a formatted part of a text block.</summary>
	/// <param name="_Text">Text.</param>
	/// <param name="_Style">Style.</param>
	internal sealed record _Run(string _Text, _RunStyle _Style);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [enum] _RunStyle                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This enumeration defines the styles of runs.</summary>
	internal enum _RunStyle
	{
		/// <summary>Normal text.</summary>
		NORMAL = 0,

		/// <summary>Bold text.</summary>
		BOLD = 1,

		/// <summary>Code in the text.</summary>
		CODE = 2,

		/// <summary>Heading.</summary>
		HEADING = 3
	}
}
