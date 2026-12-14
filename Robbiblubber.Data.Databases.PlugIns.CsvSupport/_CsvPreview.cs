namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;



/// <summary>This class holds the beginning of a CSV file: the delimiter and encoding it is read with, the column names and the
///          first rows.</summary>
/// <param name="delimiter">Delimiter.</param>
/// <param name="encoding">Encoding.</param>
/// <param name="columns">Column names: from the first row, otherwise <c>Column 1</c>, <c>Column 2</c> and so on.</param>
/// <param name="rows">First rows, without the row of column names.</param>
internal sealed class _CsvPreview(char delimiter, _CsvEncoding encoding, IReadOnlyList<string> columns, IReadOnlyList<string?[]> rows)
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the delimiter.</summary>
	internal char _Delimiter
	{
		get;
	} = delimiter;


	/// <summary>Gets the encoding.</summary>
	internal _CsvEncoding _Encoding
	{
		get;
	} = encoding;


	/// <summary>Gets the column names.</summary>
	internal IReadOnlyList<string> _Columns
	{
		get;
	} = columns;


	/// <summary>Gets the first rows, without the row of column names.</summary>
	internal IReadOnlyList<string?[]> _Rows
	{
		get;
	} = rows;
}
