namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;



/// <summary>This class defines how CSV files are read for an import (delimiter, encoding, column names and number format) and how
///          the rows are assigned and committed.</summary>
internal sealed class _CsvImportOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the delimiter: comma, semicolon or tab, <c>\0</c> to detect it from the first line.</summary>
	internal char _Delimiter
	{
		get; set;
	} = '\0';


	/// <summary>Gets or sets the encoding, NULL to detect it: UTF-8 with or without byte order mark, otherwise ANSI.</summary>
	/// <remarks><see cref="_CsvEncoding.UTF8_BOM"/> and <see cref="_CsvEncoding.UTF8"/> read the same.</remarks>
	internal _CsvEncoding? _Encoding
	{
		get; set;
	} = null;


	/// <summary>Gets or sets if the first row has the column names.</summary>
	internal bool _ColumnNames
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if numbers are read in the format of the current language; otherwise invariant (1234.5).</summary>
	internal bool _RegionalFormat
	{
		get; set;
	} = false;


	/// <summary>Gets or sets the number of rows after which the import commits, 0 to import all rows in one transaction.</summary>
	/// <remarks>Only used if the import has begun the transaction itself (see <see cref="ISqlBulkInsert.OwnsTransaction"/>).</remarks>
	internal int _CommitInterval
	{
		get; set;
	} = 0;


	/// <summary>Gets or sets if the columns of a file with column names are assigned by position instead of by name.</summary>
	internal bool _ByPosition
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if the import leaves its transaction open, so that the user commits or rolls it back; the commit
	///          interval is not used then.</summary>
	internal bool _ExplicitCommit
	{
		get; set;
	} = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Copies the options to other options.</summary>
	/// <param name="target">Target.</param>
	internal void _CopyTo(_CsvImportOptions target)
	{
		target._Delimiter = _Delimiter;
		target._Encoding = _Encoding;
		target._ColumnNames = _ColumnNames;
		target._RegionalFormat = _RegionalFormat;
		target._CommitInterval = _CommitInterval;
		target._ByPosition = _ByPosition;
		target._ExplicitCommit = _ExplicitCommit;
	}
}
