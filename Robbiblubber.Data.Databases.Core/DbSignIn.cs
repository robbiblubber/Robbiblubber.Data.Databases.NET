namespace Robbiblubber.Data.Databases;



/// <summary>This class connects providers that sign in interactively with the application that shows the sign-in.</summary>
/// <remarks><para>Some providers sign in to a cloud service when they open a connection, for example with a browser window or with a
///          code the user enters on another device. Connections are opened on the thread pool, so a provider cannot show anything
///          itself; the application sets the handlers once at startup, and the providers use them.</para>
///          <para>The client sets <see cref="ParentWindow"/> and <see cref="MessageHandler"/>; the shell sets
///          <see cref="MessageHandler"/>, which writes the message to the console.</para></remarks>
public static class DbSignIn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets a function that returns the handle of the window that owns sign-in windows.</summary>
	/// <remarks>The function can be called on any thread. NULL, or a function that returns zero, lets the provider choose, for
	///          example the foreground window.</remarks>
	public static Func<nint>? ParentWindow
	{
		get; set;
	}


	/// <summary>Gets or sets a function that shows a sign-in message to the user, for example a device code and the address
	///          where to enter it.</summary>
	/// <remarks><para>The function is called on any thread with the message and a cancellation token. It must not wait until the
	///          user has signed in: the provider waits for the sign-in after the function has returned.</para>
	///          <para>NULL lets the provider show the message in its own way, for example on the standard error stream.</para></remarks>
	public static Func<string, CancellationToken, Task>? MessageHandler
	{
		get; set;
	}
}
