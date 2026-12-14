namespace Robbiblubber.Data.Databases.Client;

using System.Globalization;
using System.Text;



/// <summary>This class implements a SQL script file: its path, its encoding and its line breaks.</summary>
/// <remarks>Scripts are read in their encoding: UTF-8 or UTF-16 if they have a byte order mark, otherwise UTF-8 if they are valid
///          UTF-8, otherwise the ANSI code page of the current culture. They are written in the same encoding (with a byte order mark
///          if they had one) and with the same line breaks. New scripts are written as UTF-8 without byte order mark and with CRLF
///          line breaks. The text of a script always has LF line breaks.</remarks>
internal sealed class _ScriptFile
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Registers the code page encodings.</summary>
	static _ScriptFile()
	{
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
	}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="path">Full path.</param>
	/// <param name="encoding">Encoding, NULL for UTF-8 without byte order mark.</param>
	/// <param name="newLine">Line break, NULL for CRLF.</param>
	internal _ScriptFile(string path, Encoding? encoding = null, string? newLine = null)
	{
		_Path = path;
		_Encoding = (encoding ?? new UTF8Encoding(false));
		_NewLine = (newLine ?? "\r\n");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the full path.</summary>
	internal string _Path
	{
		get;
	}


	/// <summary>Gets the file name.</summary>
	internal string _Name
	{
		get { return Path.GetFileName(_Path); }
	}


	/// <summary>Gets the encoding.</summary>
	internal Encoding _Encoding
	{
		get;
	}


	/// <summary>Gets the line break.</summary>
	internal string _NewLine
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Reads a script.</summary>
	/// <param name="path">Path.</param>
	/// <param name="text">Text, with LF line breaks.</param>
	/// <returns>Returns the script file.</returns>
	/// <exception cref="IOException">Thrown when the file cannot be read.</exception>
	/// <exception cref="UnauthorizedAccessException">Thrown when the file cannot be accessed.</exception>
	internal static _ScriptFile _Read(string path, out string text)
	{
		path = Path.GetFullPath(path);
		byte[] data = File.ReadAllBytes(path);
		Encoding encoding;
		int skip = 0;

		if((data.Length >= 3) && (data[0] == 0xEF) && (data[1] == 0xBB) && (data[2] == 0xBF))
		{
			encoding = new UTF8Encoding(true);
			skip = 3;
		}
		else if((data.Length >= 2) && (data[0] == 0xFF) && (data[1] == 0xFE))
		{
			encoding = new UnicodeEncoding(false, true);
			skip = 2;
		}
		else if((data.Length >= 2) && (data[0] == 0xFE) && (data[1] == 0xFF))
		{
			encoding = new UnicodeEncoding(true, true);
			skip = 2;
		}
		else
		{
			try
			{
				_ = new UTF8Encoding(false, true).GetCharCount(data);
				encoding = new UTF8Encoding(false);
			}
			catch(DecoderFallbackException) { encoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage); }
		}

		string raw = encoding.GetString(data, skip, data.Length - skip);
		string newLine = (raw.Contains("\r\n") ? "\r\n" : (raw.Contains('\n') ? "\n" : "\r\n"));
		text = raw.ReplaceLineEndings("\n");

		return new _ScriptFile(path, encoding, newLine);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Returns a script file with another path and the same encoding and line breaks.</summary>
	/// <param name="path">Path.</param>
	/// <returns>Returns the script file.</returns>
	internal _ScriptFile _WithPath(string path)
	{
		return new _ScriptFile(Path.GetFullPath(path), _Encoding, _NewLine);
	}


	/// <summary>Writes a script.</summary>
	/// <param name="text">Text; its line breaks are written as <see cref="_NewLine"/>.</param>
	/// <exception cref="IOException">Thrown when the file cannot be written.</exception>
	/// <exception cref="UnauthorizedAccessException">Thrown when the file cannot be accessed.</exception>
	internal void _Write(string text)
	{
		File.WriteAllText(_Path, text.ReplaceLineEndings("\n").Replace("\n", _NewLine), _Encoding);
	}
}
