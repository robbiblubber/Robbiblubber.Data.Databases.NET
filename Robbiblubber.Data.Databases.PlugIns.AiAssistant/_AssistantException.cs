namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This class represents an error that the assistant shows in the chat as it is, for example a missing configuration.</summary>
internal sealed class _AssistantException: Exception
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="message">Message in the current language.</param>
	internal _AssistantException(string message): base(message)
	{}
}
