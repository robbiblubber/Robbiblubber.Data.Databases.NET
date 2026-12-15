namespace Robbiblubber.Data.Databases;

using System.Reflection;



/// <summary>This class provides error messages for exceptions.</summary>
/// <remarks>Some exceptions only say that something else went wrong, for example
///          <see cref="TypeInitializationException"/> ("The type initializer for … threw an exception."). Their message
///          alone does not help, so <see cref="GetMessage(Exception, string)"/> adds the messages of the exceptions that caused
///          them.</remarks>
public static class DbErrors
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of exceptions whose messages are combined.</summary>
	private const int _MAX_DEPTH = 8;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the message of an exception needs the message of the exception that caused it.</summary>
	/// <param name="ex">Exception.</param>
	/// <returns>Returns TRUE if the inner exception is added, otherwise returns FALSE.</returns>
	private static bool _AddsInner(Exception ex)
	{
		return ((ex is TypeInitializationException) || (ex is FileLoadException) || (ex is TypeLoadException) ||
				(ex is MissingMemberException));
	}


	/// <summary>Gets if an exception only wraps the exception that caused it and its own message can be left out.</summary>
	/// <param name="ex">Exception.</param>
	/// <param name="inner">Exception that caused it.</param>
	/// <returns>Returns TRUE if the exception is skipped, otherwise returns FALSE.</returns>
	private static bool _IsWrapper(Exception ex, out Exception? inner)
	{
		inner = null;
		if(ex is TargetInvocationException) { inner = ex.InnerException; }
		else if(ex is AggregateException a)
		{
			a = a.Flatten();
			if(a.InnerExceptions.Count == 1) { inner = a.InnerExceptions[0]; }
		}
		else if(ex is ReflectionTypeLoadException r) { inner = r.LoaderExceptions.FirstOrDefault(m => m is not null); }

		return (inner is not null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the message of an exception, including the messages of the exceptions that caused it where its own message
	///          does not say what went wrong.</summary>
	/// <param name="ex">Exception.</param>
	/// <param name="separator">Separator between the messages, a line break by default.</param>
	/// <returns>Returns the message.</returns>
	/// <remarks><see cref="TargetInvocationException"/>, an <see cref="AggregateException"/> with one inner exception and
	///          <see cref="ReflectionTypeLoadException"/> are replaced by the exception they wrap. The messages of the exceptions
	///          that caused a <see cref="TypeInitializationException"/>, a <see cref="FileLoadException"/>, a
	///          <see cref="TypeLoadException"/> or a <see cref="MissingMemberException"/> are added. Other messages, for example
	///          errors of a database server, are returned as they are.</remarks>
	public static string GetMessage(Exception ex, string separator = "\n")
	{
		ArgumentNullException.ThrowIfNull(ex);
		ArgumentNullException.ThrowIfNull(separator);

		List<string> rval = [];
		Exception? current = ex;
		for(int n = 0; ((current is not null) && (n < _MAX_DEPTH)); n++)
		{
			if(_IsWrapper(current, out Exception? inner)) { current = inner; continue; }

			string message = current.Message.Trim();
			if((message.Length > 0) && (!rval.Contains(message))) { rval.Add(message); }
			if(!_AddsInner(current)) break;

			current = current.InnerException;
		}

		return ((rval.Count == 0) ? ex.Message : string.Join(separator, rval));
	}
}
