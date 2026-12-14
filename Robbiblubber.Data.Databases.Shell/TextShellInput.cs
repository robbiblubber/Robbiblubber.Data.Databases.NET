namespace Robbiblubber.Data.Databases.Shell;



/// <summary>This class reads the input of the shell from a text reader, for example redirected standard input.</summary>
/// <remarks>The input is not interactive: prompts are not shown and the history is ignored.</remarks>
public sealed class TextShellInput: IShellInput
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reader.</summary>
	private readonly TextReader _Reader;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="reader">Reader.</param>
	public TextShellInput(TextReader reader)
	{
		ArgumentNullException.ThrowIfNull(reader);
		_Reader = reader;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IShellInput                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public bool IsInteractive
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public string? ReadLine(string prompt)
	{
		return _Reader.ReadLine();
	}


	/// <inheritdoc/>
	public string? ReadSecret(string prompt)
	{
		return _Reader.ReadLine();
	}


	/// <inheritdoc/>
	public void AddHistory(string text)
	{}
}
