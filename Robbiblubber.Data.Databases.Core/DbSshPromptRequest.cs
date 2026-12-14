namespace Robbiblubber.Data.Databases;



/// <summary>This class describes questions of the SSH server during a keyboard-interactive sign-in, for example for a one-time
///          code (see <see cref="DbSsh.PromptHandler"/>).</summary>
public sealed class DbSshPromptRequest
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the settings of the tunnel.</summary>
	public required DbSshTunnelSettings Settings
	{
		get; init;
	}


	/// <summary>Gets the title the server has sent, empty for none.</summary>
	public string Name
	{
		get; init;
	} = string.Empty;


	/// <summary>Gets the instruction the server has sent, empty for none.</summary>
	public string Instruction
	{
		get; init;
	} = string.Empty;


	/// <summary>Gets the prompts: the text and if the answer may be shown while it is typed.</summary>
	public required IReadOnlyList<(string Text, bool Echo)> Prompts
	{
		get; init;
	}
}
