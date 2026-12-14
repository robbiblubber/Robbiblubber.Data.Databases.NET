namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class provides the arguments for events of a <see cref="ConnectionTreeView"/> that concern a connection.</summary>
public sealed class ConnectionTreeProviderEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="newWindow">Determines if the connection is to be opened in a new window.</param>
	public ConnectionTreeProviderEventArgs(IDbProvider provider, bool newWindow = false)
	{
		ArgumentNullException.ThrowIfNull(provider);
		Provider = provider;
		NewWindow = newWindow;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider.</summary>
	public IDbProvider Provider
	{
		get;
	}


	/// <summary>Gets if the connection is to be opened in a new window (<see cref="ConnectionTreeCommand.CONNECT_NEW_WINDOW"/>, Ctrl+Enter,
	///          Ctrl+double-click). Applications without windows per connection can ignore it.</summary>
	public bool NewWindow
	{
		get;
	}
}
