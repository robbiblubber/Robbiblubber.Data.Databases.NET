namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;

using System.Globalization;
using System.Text;



/// <summary>This class writes tables as CSV (RFC 4180).</summary>
/// <remarks><para>Values that contain the delimiter, quotes, line breaks or leading or trailing spaces are quoted; optionally all
///          texts or all values are quoted (<see cref="_CsvQuoting"/>). Quotes are doubled. Lines end with CR LF. NULL is written as
///          an empty value without quotes.</para>
///          <para>Dates are written as <c>yyyy-MM-dd</c> or <c>yyyy-MM-dd HH:mm:ss</c> with fractions of seconds if there are any,
///          binary values as <c>0x</c> followed by hexadecimal digits, Boolean values as <c>true</c> and <c>false</c>. Numbers are
///          written invariant (<c>1234.5</c>) or in the format of the current language.</para></remarks>
internal static class _CsvWriter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a character can be used as delimiter.</summary>
	/// <param name="c">Character.</param>
	/// <returns>Returns TRUE for comma, semicolon and tab.</returns>
	internal static bool _IsDelimiter(char c)
	{
		return (c is ',' or ';' or '\t');
	}


	/// <summary>Formats a value.</summary>
	/// <param name="value">Value.</param>
	/// <param name="regional">Determines if numbers are formatted for the current language.</param>
	/// <returns>Returns the text, unquoted.</returns>
	internal static string _Format(object? value, bool regional)
	{
		CultureInfo culture = (regional ? CultureInfo.CurrentCulture : CultureInfo.InvariantCulture);
		return value switch
		{
			null or DBNull => string.Empty,
			string s => s,
			bool b => (b ? "true" : "false"),
			byte[] bytes => "0x" + Convert.ToHexString(bytes),
			DateTime d => d.ToString(((d.TimeOfDay == TimeSpan.Zero) ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm:ss.FFFFFFF"), CultureInfo.InvariantCulture),
			DateTimeOffset d => d.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture),
			DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
			TimeOnly t => t.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture),
			TimeSpan t => t.ToString("c", CultureInfo.InvariantCulture),
			Guid g => g.ToString("D"),
			IFormattable f => f.ToString(null, culture),
			_ => (value.ToString() ?? string.Empty)
		};
	}


	/// <summary>Quotes a value if necessary.</summary>
	/// <param name="text">Text.</param>
	/// <param name="delimiter">Delimiter.</param>
	/// <param name="always">Determines if the value is quoted in any case.</param>
	/// <returns>Returns the text for the file.</returns>
	internal static string _Quote(string text, char delimiter, bool always = false)
	{
		bool quote = (always || ((text.Length > 0) && (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1]))) ||
					  (text.IndexOfAny([delimiter, '"', '\r', '\n']) >= 0));
		return (quote ? ("\"" + text.Replace("\"", "\"\"") + "\"") : text);
	}


	/// <summary>Writes rows.</summary>
	/// <param name="writer">Writer.</param>
	/// <param name="columns">Column names.</param>
	/// <param name="rows">Rows.</param>
	/// <param name="options">Options; the encoding is not used.</param>
	/// <returns>Returns the number of rows written, without the row of column names.</returns>
	/// <exception cref="ArgumentException">Thrown when the delimiter is not valid.</exception>
	internal static int _Write(TextWriter writer, IReadOnlyList<string> columns, IEnumerable<object?[]> rows, _CsvOptions options)
	{
		ArgumentNullException.ThrowIfNull(writer);
		ArgumentNullException.ThrowIfNull(columns);
		ArgumentNullException.ThrowIfNull(rows);
		ArgumentNullException.ThrowIfNull(options);
		if(!_IsDelimiter(options._Delimiter)) { throw new ArgumentException("The delimiter must be a comma, a semicolon or a tab.", nameof(options)); }

		StringBuilder line = new();
		if(options._ColumnNames)
		{
			_WriteLine(writer, line, columns.Select(m => _Quote(m, options._Delimiter, (options._Quoting != _CsvQuoting.AS_NEEDED))), options._Delimiter);
		}

		int rval = 0;
		foreach(object?[] i in rows)
		{
			_WriteLine(writer, line, i.Select(m => _Field(m, options)), options._Delimiter);
			rval++;
		}
		return rval;
	}


	/// <summary>Writes a table.</summary>
	/// <param name="writer">Writer.</param>
	/// <param name="table">Table.</param>
	/// <param name="options">Options; the encoding is not used.</param>
	/// <returns>Returns the number of rows written, without the row of column names.</returns>
	/// <exception cref="ArgumentException">Thrown when the delimiter is not valid.</exception>
	internal static int _Write(TextWriter writer, SqlTable table, _CsvOptions options)
	{
		ArgumentNullException.ThrowIfNull(table);
		return _Write(writer, table.Columns.Select(m => m.Name).ToArray(), table.Rows, options);
	}


	/// <summary>Writes a table to a file.</summary>
	/// <param name="fileName">File name.</param>
	/// <param name="table">Table.</param>
	/// <param name="options">Options.</param>
	/// <returns>Returns the number of rows written, without the row of column names.</returns>
	/// <exception cref="ArgumentException">Thrown when the delimiter is not valid.</exception>
	internal static int _Write(string fileName, SqlTable table, _CsvOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		if(!_IsDelimiter(options._Delimiter)) { throw new ArgumentException("The delimiter must be a comma, a semicolon or a tab.", nameof(options)); }

		using StreamWriter writer = new(fileName, false, _CsvOptions._GetEncoding(options._Encoding)) { NewLine = "\r\n" };
		return _Write(writer, table, options);
	}



	/// <summary>Writes the rows of a reader.</summary>
	/// <param name="writer">Writer.</param>
	/// <param name="reader">Reader of the application.</param>
	/// <param name="options">Options; the encoding is not used.</param>
	/// <param name="progress">Receives the number of rows written every 1,000 rows, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of rows written, without the row of column names.</returns>
	/// <exception cref="ArgumentException">Thrown when the delimiter is not valid.</exception>
	internal static async Task<int> _WriteAsync(TextWriter writer, ISqlRowReader reader, _CsvOptions options, IProgress<int>? progress,
												CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(writer);
		ArgumentNullException.ThrowIfNull(reader);
		ArgumentNullException.ThrowIfNull(options);
		if(!_IsDelimiter(options._Delimiter)) { throw new ArgumentException("The delimiter must be a comma, a semicolon or a tab.", nameof(options)); }

		StringBuilder line = new();
		if(options._ColumnNames)
		{
			IEnumerable<string> names = reader.Columns.Select(m => m.Name);
			_WriteLine(writer, line, names.Select(m => _Quote(m, options._Delimiter, (options._Quoting != _CsvQuoting.AS_NEEDED))), options._Delimiter);
		}

		int rval = 0;
		while(await reader.ReadAsync(cancellationToken).ConfigureAwait(false) is object?[] values)
		{
			cancellationToken.ThrowIfCancellationRequested();
			_WriteLine(writer, line, values.Select(m => _Field(m, options)), options._Delimiter);
			rval++;
			if((rval % 1000) == 0) { progress?.Report(rval); }
		}
		return rval;
	}


	/// <summary>Writes all rows of a table or view to a file: it opens a reader of the context for the query of the item, on a
	///          connection of its own. A file that has not been written completely is deleted.</summary>
	/// <param name="fileName">File name.</param>
	/// <param name="context">Context.</param>
	/// <param name="item">Catalog item.</param>
	/// <param name="options">Options.</param>
	/// <param name="progress">Receives the number of rows written every 1,000 rows, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of rows written, without the row of column names.</returns>
	/// <exception cref="ArgumentException">Thrown when the delimiter is not valid or the item has no query.</exception>
	internal static async Task<int> _WriteAsync(string fileName, IPlugInContext context, ICatalogItem item, _CsvOptions options, IProgress<int>? progress,
												CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(item);
		ArgumentNullException.ThrowIfNull(options);
		if(!_IsDelimiter(options._Delimiter)) { throw new ArgumentException("The delimiter must be a comma, a semicolon or a tab.", nameof(options)); }
		if(string.IsNullOrWhiteSpace(item.Query)) { throw new ArgumentException("The item has no data.", nameof(item)); }

		await using ISqlRowReader reader = await context.OpenReaderAsync(item.Query, PlugInConnection.SEPARATE, cancellationToken).ConfigureAwait(false);

		StreamWriter writer = new(fileName, false, _CsvOptions._GetEncoding(options._Encoding)) { NewLine = "\r\n" };
		bool done = false;
		try
		{
			int rval = await _WriteAsync(writer, reader, options, progress, cancellationToken).ConfigureAwait(false);
			await writer.DisposeAsync().ConfigureAwait(false);
			done = true;
			return rval;
		}
		finally
		{
			if(!done)
			{
				try
				{
					await writer.DisposeAsync().ConfigureAwait(false);
					File.Delete(fileName);
				}
				catch(Exception) {}
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats and quotes a value.</summary>
	/// <param name="value">Value.</param>
	/// <param name="options">Options.</param>
	/// <returns>Returns the text for the file.</returns>
	private static string _Field(object? value, _CsvOptions options)
	{
		if((value is null) || (value is DBNull)) { return string.Empty; }

		bool always = ((options._Quoting == _CsvQuoting.ALL) || ((options._Quoting == _CsvQuoting.TEXTS) && (value is string or char)));
		return _Quote(_Format(value, options._RegionalFormat), options._Delimiter, always);
	}


	/// <summary>Writes a line.</summary>
	/// <param name="writer">Writer.</param>
	/// <param name="line">Buffer.</param>
	/// <param name="values">Values, quoted.</param>
	/// <param name="delimiter">Delimiter.</param>
	private static void _WriteLine(TextWriter writer, StringBuilder line, IEnumerable<string> values, char delimiter)
	{
		line.Clear();
		bool first = true;
		foreach(string i in values)
		{
			if(!first) { line.Append(delimiter); }
			line.Append(i);
			first = false;
		}
		writer.Write(line);
		writer.Write("\r\n");
	}
}
