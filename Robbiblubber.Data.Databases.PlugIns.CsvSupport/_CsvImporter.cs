namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;

using System.Globalization;
using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class imports CSV files into tables.</summary>
/// <remarks><para>The import inserts the rows with a bulk insert of the application (<see cref="IPlugInContext.BeginBulkInsertAsync"/>)
///          on a connection of its own: in one transaction or committed every so many rows; if a row fails, the transaction is
///          rolled back and the error names the line of the file. With explicit commit, the transaction stays open after the
///          last row and the caller commits or rolls it back.</para>
///          <para>The texts are converted to the types of the columns of the table: numbers invariant (<c>1234.5</c>) or in the
///          format of the current language, dates as <c>yyyy-MM-dd</c> or <c>yyyy-MM-dd HH:mm:ss</c> (also in the format of the
///          current language), binary values as <c>0x</c> followed by hexadecimal digits, Boolean values as <c>true</c>,
///          <c>false</c>, <c>1</c> or <c>0</c>. An empty value without quotes is NULL, an empty value in quotes is an empty text
///          (NULL for columns that are not texts). Columns of the table that no column of the file is assigned to are not
///          inserted, so they get their default values.</para></remarks>
internal static class _CsvImporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats of dates.</summary>
	private static readonly string[] _DATE_FORMATS = [ "yyyy-MM-dd", "yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss.FFFFFFF",
													   "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ss.FFFFFFF" ];

	/// <summary>Pattern of a time with hours, minutes and seconds and no days, for example <c>100:00:01</c>.</summary>
	private static readonly Regex _LongTimePattern = new(@"^-?(?<h>\d+):\d{1,2}:\d{1,2}(?:\.\d+)?$", RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the beginning of a file.</summary>
	/// <param name="fileName">File name.</param>
	/// <param name="options">Options.</param>
	/// <param name="maxRows">Maximum number of rows.</param>
	/// <returns>Returns the preview.</returns>
	internal static _CsvPreview _Preview(string fileName, _CsvImportOptions options, int maxRows = 10)
	{
		(_CsvReader reader, char delimiter, _CsvEncoding encoding) = _CsvReader._Open(fileName, options);
		using(reader)
		{
			List<string?[]> rows = [];
			string?[]? header = (options._ColumnNames ? reader._Read() : null);
			while(rows.Count < maxRows)
			{
				string?[]? row = reader._Read();
				if(row is null) break;
				rows.Add(row);
			}

			int count = Math.Max(header?.Length ?? 0, ((rows.Count == 0) ? 0 : rows.Max(m => m.Length)));
			string[] columns = new string[count];
			for(int i = 0; i < count; i++)
			{
				string? name = (((header is not null) && (i < header.Length)) ? header[i]?.Trim() : null);
				columns[i] = (string.IsNullOrEmpty(name) ? "dbcsv:import.column".LookUp("Column $N", ("N", (i + 1).ToString(CultureInfo.CurrentCulture))) : name);
			}
			return new _CsvPreview(delimiter, encoding, columns, rows);
		}
	}


	/// <summary>Assigns columns of a file to columns of a table: by name if the file has column names, otherwise by position.</summary>
	/// <param name="tableColumns">Columns of the table.</param>
	/// <param name="preview">Preview of the file.</param>
	/// <param name="columnNames">Determines if the file has column names.</param>
	/// <returns>Returns the index of the column of the file for every column of the table, -1 for none.</returns>
	internal static int[] _Map(IReadOnlyList<string> tableColumns, _CsvPreview preview, bool columnNames)
	{
		ArgumentNullException.ThrowIfNull(tableColumns);
		ArgumentNullException.ThrowIfNull(preview);

		int[] rval = new int[tableColumns.Count];
		for(int i = 0; i < rval.Length; i++)
		{
			if(columnNames)
			{
				string name = tableColumns[i];
				rval[i] = Array.FindIndex(preview._Columns.ToArray(), m => string.Equals(m, name, StringComparison.OrdinalIgnoreCase));
			}
			else { rval[i] = ((i < preview._Columns.Count) ? i : -1); }
		}
		return rval;
	}


	/// <summary>Gets the columns of a table and their types.</summary>
	/// <param name="context">Context.</param>
	/// <param name="item">Table.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the columns, with the .NET types of the driver.</returns>
	internal static async Task<IReadOnlyList<(string Name, Type Type)>> _GetColumnsAsync(IPlugInContext context, ICatalogItem item, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(item);

		await using ISqlRowReader reader = await context.OpenReaderAsync("SELECT * FROM " + item.QualifiedName + " WHERE 1 = 0", PlugInConnection.SEPARATE, cancellationToken).ConfigureAwait(false);
		return reader.Columns.Select(m => (m.Name, m.Type)).ToList();
	}


	/// <summary>Converts a text of a file to the type of a column.</summary>
	/// <param name="text">Text, NULL for an empty value without quotes.</param>
	/// <param name="type">Type of the column.</param>
	/// <param name="regional">Determines if numbers and dates are read in the format of the current language.</param>
	/// <returns>Returns the value, <see cref="DBNull"/> for NULL. Times with more than 23 hours, like <c>100:00:01</c> of the type
	///          <c>TIME</c> of MySQL, stay texts, which the server converts; .NET would read them as days.</returns>
	/// <exception cref="FormatException">Thrown when the text cannot be converted.</exception>
	internal static object _Convert(string? text, Type type, bool regional)
	{
		if(text is null) { return DBNull.Value; }
		if((type == typeof(string)) || (type == typeof(object))) { return text; }
		if(text.Trim().Length == 0) { return DBNull.Value; }

		CultureInfo culture = (regional ? CultureInfo.CurrentCulture : CultureInfo.InvariantCulture);
		string t = text.Trim();
		try
		{
			if(type == typeof(long)) { return long.Parse(t, NumberStyles.Integer, culture); }
			if(type == typeof(int)) { return int.Parse(t, NumberStyles.Integer, culture); }
			if(type == typeof(short)) { return short.Parse(t, NumberStyles.Integer, culture); }
			if(type == typeof(byte)) { return byte.Parse(t, NumberStyles.Integer, culture); }
			if(type == typeof(ulong)) { return ulong.Parse(t, NumberStyles.Integer, culture); }
			if(type == typeof(uint)) { return uint.Parse(t, NumberStyles.Integer, culture); }
			if(type == typeof(ushort)) { return ushort.Parse(t, NumberStyles.Integer, culture); }
			if(type == typeof(sbyte)) { return sbyte.Parse(t, NumberStyles.Integer, culture); }
			if(type == typeof(decimal)) { return decimal.Parse(t, NumberStyles.Number | NumberStyles.AllowExponent, culture); }
			if(type == typeof(double)) { return double.Parse(t, NumberStyles.Float | NumberStyles.AllowThousands, culture); }
			if(type == typeof(float)) { return float.Parse(t, NumberStyles.Float | NumberStyles.AllowThousands, culture); }
			if(type == typeof(bool)) { return _ParseBool(t); }
			if(type == typeof(Guid)) { return Guid.Parse(t); }
			if(type == typeof(TimeSpan))
			{
				if(_LongTimePattern.Match(t) is Match m && m.Success && (int.Parse(m.Groups["h"].Value, CultureInfo.InvariantCulture) > 23)) { return text; }
				return TimeSpan.Parse(t, CultureInfo.InvariantCulture);
			}
			if(type == typeof(byte[])) { return _ParseBytes(t); }
			if(type == typeof(DateTime))
			{
				if(DateTime.TryParseExact(t, _DATE_FORMATS, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime d)) { return d; }
				return DateTime.Parse(t, CultureInfo.CurrentCulture);
			}
			if(type == typeof(DateTimeOffset))
			{
				return DateTimeOffset.Parse(t, (regional ? CultureInfo.CurrentCulture : CultureInfo.InvariantCulture));
			}
		}
		catch(OverflowException ex) { throw new FormatException(ex.Message, ex); }
		return text;
	}


	/// <summary>Imports a file into a table.</summary>
	/// <param name="fileName">File name.</param>
	/// <param name="context">Context.</param>
	/// <param name="item">Table.</param>
	/// <param name="options">Options; the delimiter and encoding must be set or are detected.</param>
	/// <param name="mapping">Columns of the table and the indexes of the columns of the file assigned to them.</param>
	/// <param name="progress">Receives the number of rows imported every 1,000 rows, NULL for none.</param>
	/// <param name="result">Receives the state of the import, also if it fails, and with explicit commit the open bulk insert
	///                      (<see cref="_CsvImportResult._Pending"/>); NULL for none, then the import commits.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of rows imported.</returns>
	/// <exception cref="ArgumentException">Thrown when no column is assigned.</exception>
	/// <exception cref="_CsvImportException">Thrown when a row cannot be imported; the rows that have not been committed have
	///                                       been rolled back.</exception>
	internal static async Task<int> _ImportAsync(string fileName, IPlugInContext context, ICatalogItem item, _CsvImportOptions options,
												 IReadOnlyList<(string Column, int Index)> mapping, IProgress<int>? progress,
												 _CsvImportResult? result = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(fileName);
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(item);
		ArgumentNullException.ThrowIfNull(options);
		ArgumentNullException.ThrowIfNull(mapping);
		(string Column, int Index)[] map = mapping.Where(m => m.Index >= 0).ToArray();
		if(map.Length == 0) { throw new ArgumentException("No column is assigned.", nameof(mapping)); }

		(_CsvReader reader, _, _) = _CsvReader._Open(fileName, options);
		using(reader)
		{
			SqlBulkOptions bulkOptions = new() { CommitInterval = (options._ExplicitCommit ? 0 : Math.Max(0, options._CommitInterval)) };
			ISqlBulkInsert bulk = await context.BeginBulkInsertAsync(item.QualifiedName, map.Select(m => m.Column).ToArray(), bulkOptions, PlugInConnection.SEPARATE,
																	 cancellationToken).ConfigureAwait(false);
			bool pending = false;
			Type[] types = bulk.Columns.Select(m => m.Type).ToArray();

			// lines of the rows that have been written but not sent yet, so that an error of the database names the line
			Queue<int> lines = new();
			long first = 0;
			void sent()
			{
				while((first < bulk.RowCount) && (lines.Count > 0))
				{
					lines.Dequeue();
					first++;
				}
				if(result is not null)
				{
					result._Rows = bulk.RowCount;
					result._Committed = bulk.CommittedCount;
				}
			}

			object?[] values = new object?[map.Length];
			int rval = 0;
			try
			{
				if(options._ColumnNames) { reader._Read(); }
				while(reader._Read() is string?[] row)
				{
					cancellationToken.ThrowIfCancellationRequested();
					for(int i = 0; i < map.Length; i++)
					{
						string? text = ((map[i].Index < row.Length) ? row[map[i].Index] : null);
						try
						{
							object value = _Convert(text, types[i], options._RegionalFormat);
							values[i] = ((value is DBNull) ? null : value);
						}
						catch(FormatException)
						{
							throw new _CsvImportException(reader._RecordLine, "dbcsv:import.invalid".LookUp("Line $LINE, column $COLUMN: \"$VALUE\" is not a valid value.",
																					("LINE", reader._RecordLine.ToString(CultureInfo.CurrentCulture)), ("COLUMN", map[i].Column), ("VALUE", text ?? string.Empty)));
						}
					}

					lines.Enqueue(reader._RecordLine);
					await bulk.WriteAsync(values, cancellationToken).ConfigureAwait(false);
					sent();
					rval++;
					if((rval % 1000) == 0) { progress?.Report(rval); }
				}
				if(options._ExplicitCommit && (result is not null))
				{
					await bulk.FlushAsync(cancellationToken).ConfigureAwait(false);
					sent();
					result._Pending = bulk;
					pending = true;
				}
				else
				{
					await bulk.CompleteAsync(cancellationToken).ConfigureAwait(false);
					sent();
				}
				return rval;
			}
			catch(SqlBulkInsertException ex)
			{
				int line = ((lines.Count > 0) ? lines.Peek() : reader._RecordLine);
				string text = ((ex.Count <= 1) ? line.ToString(CultureInfo.CurrentCulture)
											   : (line.ToString(CultureInfo.CurrentCulture) + "–" + lines.Take(ex.Count).Last().ToString(CultureInfo.CurrentCulture)));
				throw new _CsvImportException(line, "dbcsv:import.failed".LookUp("Line $LINE: $MESSAGE", ("LINE", text), ("MESSAGE", ex.Message)), ex);
			}
			finally
			{
				sent();
				if(!pending) { await bulk.DisposeAsync().ConfigureAwait(false); }
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Parses a Boolean value.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the value.</returns>
	/// <exception cref="FormatException">Thrown when the text is not a Boolean value.</exception>
	private static bool _ParseBool(string text)
	{
		return text.ToLowerInvariant() switch
		{
			"true" or "1" or "yes" => true,
			"false" or "0" or "no" => false,
			_ => throw new FormatException($"\"{text}\" is not a Boolean value.")
		};
	}


	/// <summary>Parses a binary value written as <c>0x</c> followed by hexadecimal digits.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the bytes.</returns>
	/// <exception cref="FormatException">Thrown when the text is not a binary value.</exception>
	private static byte[] _ParseBytes(string text)
	{
		if(!text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) { throw new FormatException($"\"{text}\" is not a binary value."); }
		return Convert.FromHexString(text.AsSpan(2));
	}
}
