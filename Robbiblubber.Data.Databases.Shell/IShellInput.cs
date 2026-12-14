namespace Robbiblubber.Data.Databases.Shell;



/// <summary>Classes that implement this interface read the input of the shell.</summary>
public interface IShellInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the input is interactive, so prompts are shown.</summary>
	public bool IsInteractive { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a line.</summary>
	/// <param name="prompt">Prompt.</param>
	/// <returns>Returns the line, NULL at the end of the input.</returns>
	public string? ReadLine(string prompt);


	/// <summary>Reads a secret without showing it.</summary>
	/// <param name="prompt">Prompt.</param>
	/// <returns>Returns the secret, NULL at the end of the input.</returns>
	public string? ReadSecret(string prompt);


	/// <summary>Adds an entry to the input history, so it can be recalled with the arrow keys.</summary>
	/// <param name="text">Text.</param>
	public void AddHistory(string text);
}
