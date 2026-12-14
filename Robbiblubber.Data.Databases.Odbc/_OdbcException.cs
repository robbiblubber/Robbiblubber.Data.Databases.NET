namespace Robbiblubber.Data.Databases.Odbc;

using System.Data.Common;
using System.Data.Odbc;
using System.Text;



/// <summary>This class wraps an exception of the ODBC driver, so that each message is shown once and the SQL state is known.</summary>
/// <remarks>Some drivers report the same error twice, and <see cref="Exception.Message"/> of <see cref="OdbcException"/> joins all of them; some messages
///          even contain their text twice. The wrapped exception is <see cref="Exception.InnerException"/>.</remarks>
internal sealed class _OdbcException: DbException
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="exception">Exception of the driver.</param>
	public _OdbcException(OdbcException exception): base(_GetMessage(exception), exception)
	{
		HResult = exception.HResult;
		SqlState = ((exception.Errors.Count > 0) ? exception.Errors[0].SQLState : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Builds the message of an exception from its errors, without duplicates.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns the message.</returns>
	private static string _GetMessage(OdbcException exception)
	{
		HashSet<string> seen = new(StringComparer.Ordinal);
		StringBuilder rval = new();

		foreach(OdbcError i in exception.Errors)
		{
			string text = _Undouble((i.Message ?? string.Empty).Trim());
			if(text.Length == 0) { continue; }

			string line = (string.IsNullOrEmpty(i.SQLState) ? text : $"[{i.SQLState}] {text}");
			if(!seen.Add(line)) { continue; }

			if(rval.Length > 0) { rval.AppendLine(); }
			rval.Append(line);
		}
		return ((rval.Length > 0) ? rval.ToString() : exception.Message);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Calls a function of the driver and wraps its exceptions.</summary>
	/// <typeparam name="T">Type of the result.</typeparam>
	/// <param name="function">Function.</param>
	/// <returns>Returns the result of the function.</returns>
	/// <exception cref="_OdbcException">Thrown when the driver reports an error.</exception>
	internal static T _Wrap<T>(Func<T> function)
	{
		try { return function(); }
		catch(OdbcException ex) { throw new _OdbcException(ex); }
	}


	/// <summary>Removes the repetition from a text that consists of the same text twice.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text once.</returns>
	internal static string _Undouble(string text)
	{
		if((text.Length < 2) || ((text.Length % 2) != 0)) { return text; }

		int n = (text.Length / 2);
		return (string.Equals(text[..n], text[n..], StringComparison.Ordinal) ? text[..n] : text);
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
