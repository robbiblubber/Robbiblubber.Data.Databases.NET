namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>This class provides data for the <see cref="PlugInHost.Error"/> event.</summary>
public sealed class PlugInErrorEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="exception">Exception.</param>
	/// <param name="context">Short description of where the exception has occurred, for example the name of an event.</param>
	/// <param name="entry">Entry of the plug-in that has caused the exception, NULL if it is not known.</param>
	public PlugInErrorEventArgs(Exception exception, string context, PlugInEntry? entry)
	{
		ArgumentNullException.ThrowIfNull(exception);
		ArgumentNullException.ThrowIfNull(context);

		Exception = exception;
		Context = context;
		Entry = entry;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the exception.</summary>
	public Exception Exception
	{
		get;
	}


	/// <summary>Gets a short description of where the exception has occurred.</summary>
	public string Context
	{
		get;
	}


	/// <summary>Gets the entry of the plug-in that has caused the exception, NULL if it is not known.</summary>
	public PlugInEntry? Entry
	{
		get;
	}
}
