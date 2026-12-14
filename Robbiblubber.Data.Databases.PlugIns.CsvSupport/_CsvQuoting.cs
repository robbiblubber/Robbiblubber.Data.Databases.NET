namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;



/// <summary>This enum defines which values are written in quotes.</summary>
/// <remarks>NULL is always written as an empty value without quotes, so that it can be told from an empty text.</remarks>
internal enum _CsvQuoting
{
	/// <summary>Values that contain the delimiter, quotes, line breaks or leading or trailing spaces.</summary>
	AS_NEEDED = 0,

	/// <summary>Texts and column names, and other values as needed.</summary>
	TEXTS = 1,

	/// <summary>All values and column names.</summary>
	ALL = 2
}
