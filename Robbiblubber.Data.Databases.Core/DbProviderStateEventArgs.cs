namespace Robbiblubber.Data.Databases;



/// <summary>This class provides data for the <see cref="IDbProvider.StateChanged"/> event.</summary>
public class DbProviderStateEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="oldState">State before the change.</param>
	/// <param name="newState">State after the change.</param>
	public DbProviderStateEventArgs(DbProviderState oldState, DbProviderState newState): base()
	{
		OldState = oldState;
		NewState = newState;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the state before the change.</summary>
	public DbProviderState OldState
	{
		get;
	}


	/// <summary>Gets the state after the change.</summary>
	public DbProviderState NewState
	{
		get;
	}
}
