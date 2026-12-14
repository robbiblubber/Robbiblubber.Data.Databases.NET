namespace Robbiblubber.Data.Databases;

using System.Globalization;



/// <summary>This class provides options for <see cref="TextResultWriter"/>.</summary>
public sealed class TextResultOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if statements are written before their results.</summary>
	/// <remarks>The default is FALSE. The caller usually sets it when the script has more than one statement.</remarks>
	public bool EchoStatements
	{
		get; set;
	} = false;


	/// <summary>Gets or sets if the columns of tables are separated by vertical lines.</summary>
	/// <remarks>The default is TRUE. Otherwise the columns are separated by spaces.</remarks>
	public bool ColumnSeparators
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if tables have a header with the column names.</summary>
	/// <remarks>The default is TRUE.</remarks>
	public bool ColumnNames
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if execution times are written.</summary>
	/// <remarks>The default is TRUE.</remarks>
	public bool ShowElapsed
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the text for NULL values.</summary>
	/// <remarks>The default is <c>NULL</c>.</remarks>
	public string NullText
	{
		get; set;
	} = "NULL";


	/// <summary>Gets or sets the maximum column width in characters; longer values are cut.</summary>
	/// <remarks>The default is 60. Zero or less means no limit: values are never cut.</remarks>
	public int MaxColumnWidth
	{
		get; set;
	} = 60;


	/// <summary>Gets or sets the number of rows read ahead to determine the column widths of a streamed result set.</summary>
	/// <remarks>The default is 100. Later rows use the same widths; a wider value grows its column from that row on, up to
	///          <see cref="MaxColumnWidth"/>. Collected tables (<see cref="SqlTable"/>) take their widths from all rows.</remarks>
	public int WidthRows
	{
		get; set;
	} = 100;


	/// <summary>Gets or sets the culture for numbers and dates.</summary>
	/// <remarks>The default is the current culture.</remarks>
	public CultureInfo Culture
	{
		get; set;
	} = CultureInfo.CurrentCulture;
}
