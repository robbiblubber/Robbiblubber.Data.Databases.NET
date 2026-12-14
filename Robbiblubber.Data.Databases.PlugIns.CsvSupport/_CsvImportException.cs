namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;



/// <summary>This class represents an error of a CSV import in a line of the file; a transaction of the import has been rolled back.</summary>
internal sealed class _CsvImportException: Exception
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="line">Number of the line, from 1.</param>
	/// <param name="message">Message.</param>
	/// <param name="inner">Exception that has caused the error, NULL for none.</param>
	internal _CsvImportException(int line, string message, Exception? inner = null): base(message, inner)
	{
		_Line = line;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the number of the line, from 1.</summary>
	internal int _Line
	{
		get;
	}
}
