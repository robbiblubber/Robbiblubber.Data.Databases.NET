namespace Robbiblubber.Data.Databases;

using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class writes results of an interpreter as text.</summary>
/// <remarks><para>Result sets are written as tables with column widths and multi-line cells, row counts and messages as
///          localized sentences ("3 rows inserted."), errors with their message. Used by the shell and by the text view of the
///          client.</para>
///          <para>Streamed result sets (<see cref="SqlResultSet"/>) are written while they are read; the column widths are taken
///          from the first <see cref="TextResultOptions.WidthRows"/> rows. A later value that is wider grows its column from
///          that row on, up to <see cref="TextResultOptions.MaxColumnWidth"/>, so it is not cut; the rows above keep their
///          widths. Collected tables (<see cref="SqlTable"/>) take their widths from all rows.</para></remarks>
public class TextResultWriter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Column separator.</summary>
	private const string _SEPARATOR = " | ";

	/// <summary>Column separator in the line under the header.</summary>
	private const string _HEADER_SEPARATOR = "-+-";

	/// <summary>Column separator without lines.</summary>
	private const string _SPACE = "  ";

	/// <summary>Marker for cut values.</summary>
	private const char _ELLIPSIS = '…';

	/// <summary>Maximum number of bytes written for binary values.</summary>
	private const int _MAX_BYTES = 64;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="writer">Text writer.</param>
	/// <param name="options">Options, NULL for the defaults.</param>
	/// <exception cref="ArgumentNullException">Thrown when the writer is NULL.</exception>
	public TextResultWriter(TextWriter writer, TextResultOptions? options = null)
	{
		ArgumentNullException.ThrowIfNull(writer);

		Writer = writer;
		Options = (options ?? new());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a type is numeric.</summary>
	/// <param name="type">Type.</param>
	/// <returns>Returns TRUE if the type is numeric, otherwise returns FALSE.</returns>
	private static bool _IsNumeric(Type type)
	{
		type = (Nullable.GetUnderlyingType(type) ?? type);

		switch(Type.GetTypeCode(type))
		{
			case TypeCode.Byte: case TypeCode.SByte: case TypeCode.Int16: case TypeCode.UInt16: case TypeCode.Int32: case TypeCode.UInt32:
			case TypeCode.Int64: case TypeCode.UInt64: case TypeCode.Single: case TypeCode.Double: case TypeCode.Decimal:
				return true;
		}
		return false;
	}


	/// <summary>Splits a text into lines.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the lines.</returns>
	private static string[] _Lines(string text)
	{
		return text.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\t", "    ").Split('\n');
	}


	/// <summary>Fits a text into a width.</summary>
	/// <param name="text">Text.</param>
	/// <param name="width">Width.</param>
	/// <param name="right">Determines if the text is aligned right.</param>
	/// <returns>Returns the text.</returns>
	private static string _Fit(string text, int width, bool right)
	{
		if(text.Length > width) { return ((width > 1) ? (text[..(width - 1)] + _ELLIPSIS) : _ELLIPSIS.ToString()); }

		return (right ? text.PadLeft(width) : text.PadRight(width));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats the cells of a row.</summary>
	/// <param name="columns">Columns.</param>
	/// <param name="row">Row.</param>
	/// <returns>Returns the lines of each cell.</returns>
	private string[][] _FormatRow(IReadOnlyList<SqlColumn> columns, object?[] row)
	{
		string[][] rval = new string[columns.Count][];

		for(int i = 0; i < columns.Count; i++)
		{
			rval[i] = _Lines((i < row.Length) ? _FormatValue(row[i], columns[i]) : string.Empty);
		}
		return rval;
	}


	/// <summary>Calculates the column widths.</summary>
	/// <param name="columns">Columns.</param>
	/// <param name="rows">Formatted rows.</param>
	/// <returns>Returns the widths.</returns>
	private int[] _GetWidths(IReadOnlyList<SqlColumn> columns, IEnumerable<string[][]> rows)
	{
		int max = ((Options.MaxColumnWidth > 0) ? Options.MaxColumnWidth : int.MaxValue);
		int[] rval = columns.Select(m => (Options.ColumnNames ? Math.Min(_Lines(m.Name).Max(n => n.Length), max) : 1)).ToArray();

		foreach(string[][] i in rows)
		{
			for(int j = 0; j < rval.Length; j++)
			{
				rval[j] = Math.Min(Math.Max(rval[j], i[j].Max(m => m.Length)), max);
			}
		}
		return rval;
	}


	/// <summary>Grows the column widths of a streamed result set to the cells of a row, up to the maximum column width.</summary>
	/// <param name="widths">Column widths.</param>
	/// <param name="cells">Formatted cells.</param>
	private void _GrowWidths(int[] widths, string[][] cells)
	{
		int max = ((Options.MaxColumnWidth > 0) ? Options.MaxColumnWidth : int.MaxValue);

		for(int i = 0; i < widths.Length; i++)
		{
			widths[i] = Math.Max(widths[i], Math.Min(cells[i].Max(m => m.Length), max));
		}
	}


	/// <summary>Writes a row.</summary>
	/// <param name="columns">Columns.</param>
	/// <param name="cells">Formatted cells.</param>
	/// <param name="widths">Column widths.</param>
	/// <param name="header">Determines if the row is the header.</param>
	private void _WriteRow(IReadOnlyList<SqlColumn> columns, string[][] cells, int[] widths, bool header)
	{
		int height = cells.Max(m => m.Length);

		for(int i = 0; i < height; i++)
		{
			StringBuilder line = new();

			for(int j = 0; j < cells.Length; j++)
			{
				if(j > 0) { line.Append(Options.ColumnSeparators ? _SEPARATOR : _SPACE); }
				line.Append(_Fit((i < cells[j].Length) ? cells[j][i] : string.Empty, widths[j], ((!header) && _IsNumeric(columns[j].Type))));
			}
			Writer.WriteLine(line.ToString().TrimEnd());
		}
	}


	/// <summary>Writes the header of a table, if the options ask for one.</summary>
	/// <param name="columns">Columns.</param>
	/// <param name="widths">Column widths.</param>
	private void _WriteHeader(IReadOnlyList<SqlColumn> columns, int[] widths)
	{
		if(!Options.ColumnNames) return;

		_WriteRow(columns, columns.Select(m => _Lines(m.Name)).ToArray(), widths, true);
		Writer.WriteLine(string.Join((Options.ColumnSeparators ? _HEADER_SEPARATOR : _SPACE), widths.Select(m => new string('-', m))));
	}


	/// <summary>Writes the footer of a table.</summary>
	/// <param name="count">Number of rows.</param>
	/// <param name="hasMoreRows">Determines if rows have been discarded.</param>
	private void _WriteFooter(long count, bool hasMoreRows)
	{
		string text = ((count == 1) ? "databases:text.rows.1".LookUp("($n row)", ("n", count)) : "databases:text.rows.n".LookUp("($n rows)", ("n", count)));

		if(hasMoreRows) { text += " " + "databases:text.more".LookUp("More rows are available."); }
		Writer.WriteLine(text);
	}


	/// <summary>Writes a table.</summary>
	/// <param name="table">Table.</param>
	private void _WriteTable(SqlTable table)
	{
		List<string[][]> rows = table.Rows.Select(m => _FormatRow(table.Columns, m)).ToList();
		int[] widths = _GetWidths(table.Columns, rows);

		_WriteHeader(table.Columns, widths);
		foreach(string[][] i in rows) { _WriteRow(table.Columns, i, widths, false); }
		_WriteFooter(rows.Count, table.HasMoreRows);
	}


	/// <summary>Writes a streamed result set.</summary>
	/// <param name="resultSet">Result set.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the result set has been written.</returns>
	private async Task _WriteResultSetAsync(SqlResultSet resultSet, CancellationToken cancellationToken)
	{
		List<string[][]> buffer = new();
		int[]? widths = null;
		long count = 0;

		await foreach(object?[] i in resultSet.Rows.WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			string[][] cells = _FormatRow(resultSet.Columns, i);
			count++;

			if(widths is null)
			{
				buffer.Add(cells);
				if(buffer.Count < Math.Max(Options.WidthRows, 1)) { continue; }

				widths = _GetWidths(resultSet.Columns, buffer);
				_WriteHeader(resultSet.Columns, widths);
				foreach(string[][] j in buffer) { _WriteRow(resultSet.Columns, j, widths, false); }
				buffer.Clear();
			}
			else
			{
				_GrowWidths(widths, cells);
				_WriteRow(resultSet.Columns, cells, widths, false);
			}
		}

		if(widths is null)
		{
			widths = _GetWidths(resultSet.Columns, buffer);
			_WriteHeader(resultSet.Columns, widths);
			foreach(string[][] j in buffer) { _WriteRow(resultSet.Columns, j, widths, false); }
		}
		_WriteFooter(count, resultSet.HasMoreRows);
	}


	/// <summary>Writes a result that is not a result set.</summary>
	/// <param name="result">Result.</param>
	private void _WriteResult(SqlResult result)
	{
		switch(result)
		{
			case SqlStatementStarted:
				if(Options.EchoStatements && (result.Statement is not null))
				{
					Writer.WriteLine(result.Statement.Text.Trim());
					Writer.WriteLine();
				}
				break;
			case SqlTable t:
				_WriteTable(t);
				break;
			case SqlRowsAffected r:
				Writer.WriteLine(_GetRowsAffectedText(r));
				break;
			case SqlPlan p:
				Writer.Write(p.ToText(m => ((m is IFormattable f) ? f.ToString(null, Options.Culture) : (m?.ToString() ?? Options.NullText))));
				break;
			case SqlMessage m:
				Writer.WriteLine(m.Severity switch
				{
					SqlMessageSeverity.WARNING => "databases:text.warning".LookUp("Warning") + ": " + m.Text,
					SqlMessageSeverity.NOTICE => "databases:text.notice".LookUp("Notice") + ": " + m.Text,
					_ => m.Text
				});
				break;
			case SqlError e:
				Writer.WriteLine("databases:text.error".LookUp("Error") + ": " + e.Message +
								 ((e.Position is null) ? string.Empty : (" (" + "databases:text.position".LookUp("position $n", ("n", e.Position.Value + 1)) + ")")));
				break;
			case SqlStatementFinished f:
				if(Options.ShowElapsed) { Writer.WriteLine("(" + f.Elapsed.TotalSeconds.ToString("0.000", Options.Culture) + " s)"); }
				Writer.WriteLine();
				break;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats a value.</summary>
	/// <param name="value">Value, NULL for database NULL.</param>
	/// <param name="column">Column.</param>
	/// <returns>Returns the text; it can contain line breaks.</returns>
	protected virtual string _FormatValue(object? value, SqlColumn column)
	{
		switch(value)
		{
			case null:
			case DBNull:
				return Options.NullText;
			case string s:
				return s;
			case byte[] bytes:
				return ("0x" + Convert.ToHexString(bytes, 0, Math.Min(bytes.Length, _MAX_BYTES)) + ((bytes.Length > _MAX_BYTES) ? _ELLIPSIS.ToString() : string.Empty));
			case bool flag:
				return (flag ? "true" : "false");
			case DateTime d:
				return d.ToString(((d.TimeOfDay == TimeSpan.Zero) ? "d" : "G"), Options.Culture);
			case DateOnly da:
				return da.ToString("d", Options.Culture);
			case TimeOnly ti:
				return ti.ToString("T", Options.Culture);
			case IFormattable f:
				return f.ToString(null, Options.Culture);
		}
		return (value.ToString() ?? string.Empty);
	}


	/// <summary>Gets the sentence for a number of affected rows.</summary>
	/// <param name="result">Result.</param>
	/// <returns>Returns the sentence in the current locale, for example "3 rows inserted." or "Statement executed."</returns>
	protected virtual string _GetRowsAffectedText(SqlRowsAffected result)
	{
		if(result.Count < 0) { return "databases:text.executed".LookUp("Statement executed."); }

		string verb = ((result.Statement?.Kind == SqlStatementKind.DML) ? result.Statement.Verb.ToUpperInvariant() : string.Empty);
		string word = verb switch
		{
			"INSERT" => "inserted",
			"UPDATE" => "updated",
			"DELETE" => "deleted",
			_ => "affected"
		};

		if(result.Count == 1) { return ("databases:text." + word + ".1").LookUp("$n row " + word + ".", ("n", result.Count)); }
		return ("databases:text." + word + ".n").LookUp("$n rows " + word + ".", ("n", result.Count));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text writer.</summary>
	public TextWriter Writer
	{
		get;
	}


	/// <summary>Gets the options.</summary>
	public TextResultOptions Options
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes a stream of results.</summary>
	/// <param name="results">Results.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when all results have been written.</returns>
	public async Task WriteAsync(IAsyncEnumerable<SqlResult> results, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(results);

		await foreach(SqlResult i in results.WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			if(i is SqlResultSet rs)
			{
				await _WriteResultSetAsync(rs, cancellationToken).ConfigureAwait(false);
			}
			else { _WriteResult(i); }
		}
	}


	/// <summary>Writes collected results, for example of a <see cref="SqlRun"/>.</summary>
	/// <param name="results">Results.</param>
	/// <exception cref="NotSupportedException">Thrown when the results contain a streamed result set; use
	///                                         <see cref="WriteAsync"/> for streams.</exception>
	public void Write(IEnumerable<SqlResult> results)
	{
		ArgumentNullException.ThrowIfNull(results);

		foreach(SqlResult i in results)
		{
			if(i is SqlResultSet) { throw new NotSupportedException("Streamed result sets cannot be written synchronously."); }
			_WriteResult(i);
		}
	}
}
