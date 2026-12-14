namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;



/// <summary>This enum defines the encodings of CSV files.</summary>
internal enum _CsvEncoding
{
	/// <summary>UTF-8 with byte order mark; Excel recognizes it.</summary>
	UTF8_BOM = 0,

	/// <summary>UTF-8 without byte order mark.</summary>
	UTF8 = 1,

	/// <summary>The Windows code page of the current language, for example Windows-1252; characters that it does not have are
	///          written as <c>?</c>.</summary>
	ANSI = 2
}
