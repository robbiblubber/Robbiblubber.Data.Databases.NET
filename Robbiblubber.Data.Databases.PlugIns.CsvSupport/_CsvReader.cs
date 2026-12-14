namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;

using System.Text;



/// <summary>This class reads CSV files (RFC 4180).</summary>
/// <remarks><para>Fields in quotes may contain the delimiter, quotes (doubled) and line breaks. Lines end with CR LF, LF or CR;
///          empty lines are skipped. A quote within a field without quotes is read as it is.</para>
///          <para>An empty field without quotes is NULL, an empty field in quotes (<c>""</c>) is an empty text, as
///          <see cref="_CsvWriter"/> writes them.</para></remarks>
internal sealed class _CsvReader: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reader.</summary>
	private readonly TextReader _Reader;

	/// <summary>Delimiter.</summary>
	private readonly char _Delimiter;

	/// <summary>Buffer of a field.</summary>
	private readonly StringBuilder _Field = new();

	/// <summary>Number of the current line, from 1.</summary>
	private int _Line = 1;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="reader">Reader; it is disposed with this instance.</param>
	/// <param name="delimiter">Delimiter.</param>
	internal _CsvReader(TextReader reader, char delimiter)
	{
		ArgumentNullException.ThrowIfNull(reader);

		_Reader = reader;
		_Delimiter = delimiter;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the number of the line in the file where the record read last starts, from 1.</summary>
	internal int _RecordLine
	{
		get; private set;
	} = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Detects the delimiter of a line: the comma, semicolon or tab that occurs most often outside quotes.</summary>
	/// <param name="line">First line of the file.</param>
	/// <returns>Returns the delimiter; a comma if the line has none of them.</returns>
	internal static char _DetectDelimiter(string line)
	{
		ArgumentNullException.ThrowIfNull(line);

		int comma = 0, semicolon = 0, tab = 0;
		bool quoted = false;
		foreach(char i in line)
		{
			if(i == '"') { quoted = !quoted; }
			else if(!quoted)
			{
				if(i == ',') { comma++; }
				else if(i == ';') { semicolon++; }
				else if(i == '\t') { tab++; }
			}
		}

		if((tab > comma) && (tab > semicolon)) { return '\t'; }
		return ((semicolon > comma) ? ';' : ',');
	}


	/// <summary>Detects the encoding of a file: UTF-8 if it starts with a byte order mark or its beginning is valid UTF-8,
	///          otherwise ANSI.</summary>
	/// <param name="head">First bytes of the file.</param>
	/// <returns>Returns the encoding.</returns>
	internal static _CsvEncoding _DetectEncoding(ReadOnlySpan<byte> head)
	{
		if(head.StartsWith(new byte[] { 0xEF, 0xBB, 0xBF })) { return _CsvEncoding.UTF8_BOM; }

		// a multi-byte character may be cut at the end of the head
		int end = head.Length;
		for(int i = 1; (i <= 3) && (i <= head.Length); i++)
		{
			byte b = head[^i];
			if((b & 0xC0) == 0xC0) { end = head.Length - i; break; }
			if((b & 0x80) == 0) break;
		}

		try
		{
			new UTF8Encoding(false, true).GetCharCount(head[..end]);
			return _CsvEncoding.UTF8;
		}
		catch(DecoderFallbackException) { return _CsvEncoding.ANSI; }
	}


	/// <summary>Opens a file with the delimiter and encoding of the options, detecting them if they are not set.</summary>
	/// <param name="fileName">File name.</param>
	/// <param name="options">Options.</param>
	/// <returns>Returns the reader, the delimiter and the encoding.</returns>
	internal static (_CsvReader Reader, char Delimiter, _CsvEncoding Encoding) _Open(string fileName, _CsvImportOptions options)
	{
		ArgumentNullException.ThrowIfNull(fileName);
		ArgumentNullException.ThrowIfNull(options);

		_CsvEncoding encoding;
		if(options._Encoding is _CsvEncoding e) { encoding = e; }
		else
		{
			using FileStream f = new(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			byte[] head = new byte[65536];
			int n = f.ReadAtLeast(head, head.Length, false);
			encoding = _DetectEncoding(head.AsSpan(0, n));
		}

		Encoding enc = ((encoding == _CsvEncoding.ANSI) ? _CsvOptions._GetEncoding(_CsvEncoding.ANSI) : new UTF8Encoding(false));
		char delimiter = options._Delimiter;
		if(!_CsvWriter._IsDelimiter(delimiter))
		{
			using StreamReader first = new(new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), enc, true);
			delimiter = _DetectDelimiter(first.ReadLine() ?? string.Empty);
		}

		StreamReader reader = new(new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), enc, true);
		return (new _CsvReader(reader, delimiter), delimiter, encoding);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a record.</summary>
	/// <returns>Returns the fields, NULL for an empty field without quotes; NULL at the end of the file.</returns>
	internal string?[]? _Read()
	{
		List<string?> rval = [];
		int c = _Reader.Read();
		while((c == '\r') || (c == '\n'))
		{
			_ReadLineEnd(c);
			c = _Reader.Read();
		}
		if(c < 0) { return null; }

		_RecordLine = _Line;
		while(true)
		{
			_Field.Clear();
			bool quoted = false;
			if(c == '"')
			{
				quoted = true;
				while(true)
				{
					c = _Reader.Read();
					if(c < 0) break;
					if(c == '"')
					{
						if(_Reader.Peek() == '"') { _Reader.Read(); _Field.Append('"'); continue; }
						c = _Reader.Read();
						break;
					}
					if(c == '\r')
					{
						_Line++;
						if(_Reader.Peek() == '\n')
						{
							_Field.Append('\r');
							c = _Reader.Read();
						}
					}
					else if(c == '\n') { _Line++; }
					_Field.Append((char) c);
				}
			}

			while((c >= 0) && (c != _Delimiter) && (c != '\r') && (c != '\n'))
			{
				_Field.Append((char) c);
				c = _Reader.Read();
			}

			rval.Add(((_Field.Length == 0) && (!quoted)) ? null : _Field.ToString());

			if(c == _Delimiter)
			{
				c = _Reader.Read();
				continue;
			}
			if((c == '\r') || (c == '\n')) { _ReadLineEnd(c); }
			return rval.ToArray();
		}
	}




	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the rest of a line end.</summary>
	/// <param name="c">Character read: CR or LF.</param>
	private void _ReadLineEnd(int c)
	{
		if((c == '\r') && (_Reader.Peek() == '\n')) { _Reader.Read(); }
		_Line++;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Dispose()
	{
		_Reader.Dispose();
	}
}
