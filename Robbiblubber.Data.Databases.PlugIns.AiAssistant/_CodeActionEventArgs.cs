namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This class provides the arguments of a click on a link of a code block.</summary>
/// <param name="action">Action.</param>
/// <param name="code">Code of the block.</param>
internal sealed class _CodeActionEventArgs(_CodeAction action, string code): EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the action.</summary>
	internal _CodeAction _Action
	{
		get;
	} = action;


	/// <summary>Gets the code of the block.</summary>
	internal string _Code
	{
		get;
	} = code;
}
