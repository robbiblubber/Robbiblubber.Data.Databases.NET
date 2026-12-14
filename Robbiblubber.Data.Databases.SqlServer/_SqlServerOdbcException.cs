namespace Robbiblubber.Data.Databases.SqlServer;

using System.Data.Common;
using System.Text.RegularExpressions;



/// <summary>This class wraps an error of the ODBC driver for SQL Server, so that its message reads like a message of
///          SqlClient.</summary>
/// <remarks>The driver puts the SQL state and its name before each message of the server
///          (<c>[42S02] [Microsoft][ODBC Driver 18 for SQL Server][SQL Server]Invalid object name 'x'.</c>) and reports some
///          errors twice, the second time together with the following message. The wrapped exception is
///          <see cref="Exception.InnerException"/>.</remarks>
internal sealed partial class _SqlServerOdbcException: DbException
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="exception">Exception of the driver.</param>
	private _SqlServerOdbcException(DbException exception): base(_GetText(exception.Message), exception)
	{
		HResult = exception.HResult;
		SqlState = exception.SqlState;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the pattern of the SQL state and the name of the driver before a message of the server.</summary>
	/// <returns>Returns the pattern.</returns>
	[GeneratedRegex(@"(\[[0-9A-Z]{5}\]\s*)?\[Microsoft\]\[(ODBC Driver [^\]]*|SQL Server Native Client [^\]]*|ODBC SQL Server Driver)\]\[SQL Server\]",
					RegexOptions.CultureInvariant)]
	private static partial Regex _Prefix();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes the SQL states and the names of the driver from the messages of the server, and the repetitions of
	///          messages.</summary>
	/// <param name="text">Text of the driver, one message per line.</param>
	/// <returns>Returns the messages, one per line; messages of the driver itself (without <c>[SQL Server]</c>) are kept as
	///          they are.</returns>
	internal static string _GetText(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		List<string> rval = [];
		foreach(string i in _Prefix().Replace(text.Replace("\r\n", "\n"), "\n").Split('\n'))
		{
			string line = i.Trim();
			if(line.Length == 0) { continue; }

			// the driver repeats an error together with the following message: keep the message only
			string? known = rval.FirstOrDefault(m => line.StartsWith(m, StringComparison.Ordinal));
			if(known is not null) { line = line[known.Length..].Trim(); }
			if((line.Length > 0) && (!rval.Contains(line))) { rval.Add(line); }
		}
		return ((rval.Count > 0) ? string.Join(Environment.NewLine, rval) : text);
	}


	/// <summary>Wraps an exception of the ODBC driver.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns the wrapped exception; other exceptions and exceptions whose message has no prefix of the driver
	///          are returned as they are.</returns>
	internal static Exception _Wrap(Exception exception)
	{
		ArgumentNullException.ThrowIfNull(exception);
		if((exception is not DbException db) || (exception is Microsoft.Data.SqlClient.SqlException) || (exception is _SqlServerOdbcException)) { return exception; }
		if(!_Prefix().IsMatch(db.Message)) { return exception; }

		return new _SqlServerOdbcException(db);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbException                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string? SqlState
	{
		get;
	}
}
