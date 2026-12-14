namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Shell;



/// <summary>This class implements a scripted shell input for tests.</summary>
public sealed class TestShellInput: IShellInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Remaining lines.</summary>
	private readonly Queue<string> _Lines;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="interactive">Determines if the input is interactive.</param>
	/// <param name="lines">Lines; secrets are taken from the same lines.</param>
	public TestShellInput(bool interactive, params string[] lines)
	{
		IsInteractive = interactive;
		_Lines = new(lines);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the prompts that have been shown.</summary>
	public List<string> Prompts
	{
		get;
	} = [];


	/// <summary>Gets the texts added to the history.</summary>
	public List<string> History
	{
		get;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IShellInput                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool IsInteractive
	{
		get;
	}


	/// <inheritdoc/>
	public string? ReadLine(string prompt)
	{
		Prompts.Add(prompt);
		return (_Lines.TryDequeue(out string? rval) ? rval : null);
	}


	/// <inheritdoc/>
	public string? ReadSecret(string prompt)
	{
		return ReadLine(prompt);
	}


	/// <inheritdoc/>
	public void AddHistory(string text)
	{
		History.Add(text);
	}
}
