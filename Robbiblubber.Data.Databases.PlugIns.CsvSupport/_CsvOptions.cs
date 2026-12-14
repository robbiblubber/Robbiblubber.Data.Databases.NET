namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;

using System.Globalization;
using System.Text;



/// <summary>This class defines how CSV files are written: delimiter, column names, number format, quotes and encoding.</summary>
internal class _CsvOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the delimiter: comma, semicolon or tab.</summary>
	internal char _Delimiter
	{
		get; set;
	} = ',';


	/// <summary>Gets or sets if the first row has the column names.</summary>
	internal bool _ColumnNames
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if numbers are written in the format of the current language; otherwise invariant (1234.5).</summary>
	internal bool _RegionalFormat
	{
		get; set;
	} = false;


	/// <summary>Gets or sets which values are written in quotes.</summary>
	internal _CsvQuoting _Quoting
	{
		get; set;
	} = _CsvQuoting.AS_NEEDED;


	/// <summary>Gets or sets the encoding.</summary>
	internal _CsvEncoding _Encoding
	{
		get; set;
	} = _CsvEncoding.UTF8_BOM;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the ANSI code page of the current language.</summary>
	/// <returns>Returns the code page, for example 1252.</returns>
	internal static int _GetAnsiCodePage()
	{
		int rval = CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
		return ((rval > 0) ? rval : 1252);
	}


	/// <summary>Gets an encoding.</summary>
	/// <param name="encoding">Encoding.</param>
	/// <returns>Returns the encoding.</returns>
	internal static Encoding _GetEncoding(_CsvEncoding encoding)
	{
		switch(encoding)
		{
			case _CsvEncoding.UTF8: return new UTF8Encoding(false);
			case _CsvEncoding.ANSI:
				Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
				return Encoding.GetEncoding(_GetAnsiCodePage(), new EncoderReplacementFallback("?"), DecoderFallback.ReplacementFallback);
			default: return new UTF8Encoding(true);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Copies the options to other options.</summary>
	/// <param name="target">Target.</param>
	internal void _CopyTo(_CsvOptions target)
	{
		target._Delimiter = _Delimiter;
		target._ColumnNames = _ColumnNames;
		target._RegionalFormat = _RegionalFormat;
		target._Quoting = _Quoting;
		target._Encoding = _Encoding;
	}
}
