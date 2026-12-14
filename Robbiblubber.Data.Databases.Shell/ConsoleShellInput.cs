namespace Robbiblubber.Data.Databases.Shell;

using System.Text;



/// <summary>This class reads the input of the shell from the console with a small line editor.</summary>
/// <remarks><para>Keys: left and right arrows, Home and End move the cursor; Backspace and Delete delete; up and down arrows
///          recall the history; Escape clears the line; Ctrl+D or Ctrl+Z on an empty line ends the input.</para>
///          <para>Multi-line history entries are recalled as one line, with line breaks replaced by spaces.</para></remarks>
public sealed class ConsoleShellInput: IShellInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>History, oldest first.</summary>
	private readonly List<string> _History = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Redraws the line.</summary>
	/// <param name="left">Column of the start of the text.</param>
	/// <param name="top">Row of the start of the text.</param>
	/// <param name="text">Text.</param>
	/// <param name="cursor">Cursor position in the text.</param>
	/// <param name="previousLength">Length of the text drawn before.</param>
	private static void _Redraw(int left, int top, string text, int cursor, int previousLength)
	{
		int width = Math.Max(Console.BufferWidth, 1);

		Console.SetCursorPosition(left, top);
		Console.Write(text + new string(' ', Math.Max(previousLength - text.Length, 0)));

		int pos = left + cursor;
		Console.SetCursorPosition(pos % width, Math.Min(top + (pos / width), Console.BufferHeight - 1));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the maximum number of history entries.</summary>
	public int MaxHistory
	{
		get; set;
	} = 500;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IShellInput                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool IsInteractive
	{
		get { return true; }
	}


	/// <inheritdoc/>
	public string? ReadLine(string prompt)
	{
		Console.Write(prompt);

		StringBuilder text = new();
		int cursor = 0;
		int index = _History.Count;
		int drawn = 0;
		int left = Console.CursorLeft;
		int top = Console.CursorTop;

		while(true)
		{
			ConsoleKeyInfo key = Console.ReadKey(true);
			bool ctrl = key.Modifiers.HasFlag(ConsoleModifiers.Control);

			switch(key.Key)
			{
				case ConsoleKey.Enter:
					_Redraw(left, top, text.ToString(), text.Length, drawn);
					Console.WriteLine();
					return text.ToString();
				case ConsoleKey.Backspace:
					if(cursor > 0) { text.Remove(--cursor, 1); }
					break;
				case ConsoleKey.Delete:
					if(cursor < text.Length) { text.Remove(cursor, 1); }
					break;
				case ConsoleKey.LeftArrow:
					cursor = Math.Max(cursor - 1, 0);
					break;
				case ConsoleKey.RightArrow:
					cursor = Math.Min(cursor + 1, text.Length);
					break;
				case ConsoleKey.Home:
					cursor = 0;
					break;
				case ConsoleKey.End:
					cursor = text.Length;
					break;
				case ConsoleKey.Escape:
					text.Clear();
					cursor = 0;
					break;
				case ConsoleKey.UpArrow:
				case ConsoleKey.DownArrow:
					int next = index + ((key.Key == ConsoleKey.UpArrow) ? -1 : 1);
					if((next < 0) || (next > _History.Count)) { break; }

					index = next;
					text.Clear().Append((index == _History.Count) ? string.Empty : _History[index]);
					cursor = text.Length;
					break;
				case ConsoleKey.D:
				case ConsoleKey.Z:
					if(ctrl)
					{
						if(text.Length == 0)
						{
							Console.WriteLine();
							return null;
						}
						break;
					}
					goto default;
				default:
					if(char.IsControl(key.KeyChar)) { break; }
					text.Insert(cursor++, key.KeyChar);
					break;
			}

			_Redraw(left, top, text.ToString(), cursor, drawn);
			drawn = text.Length;
		}
	}


	/// <inheritdoc/>
	public string? ReadSecret(string prompt)
	{
		Console.Write(prompt);

		StringBuilder rval = new();
		while(true)
		{
			ConsoleKeyInfo key = Console.ReadKey(true);

			if(key.Key == ConsoleKey.Enter)
			{
				Console.WriteLine();
				return rval.ToString();
			}
			if((key.Key is ConsoleKey.D or ConsoleKey.Z) && key.Modifiers.HasFlag(ConsoleModifiers.Control))
			{
				if(rval.Length > 0) { continue; }
				Console.WriteLine();
				return null;
			}
			if((key.Key == ConsoleKey.Backspace) && (rval.Length > 0)) { rval.Length--; }
			else if(!char.IsControl(key.KeyChar)) { rval.Append(key.KeyChar); }
		}
	}


	/// <inheritdoc/>
	public void AddHistory(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		string line = text.ReplaceLineEndings(" ").Trim();
		if((line.Length == 0) || ((_History.Count > 0) && (_History[^1] == line))) { return; }

		_History.Add(line);
		if(_History.Count > MaxHistory) { _History.RemoveAt(0); }
	}
}
