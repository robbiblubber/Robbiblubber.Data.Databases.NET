namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This class represents a message of the chat: a question of the user or an answer of the assistant.</summary>
/// <param name="role">Role, <see cref="_USER"/> or <see cref="_ASSISTANT"/>.</param>
/// <param name="text">Text; answers are Markdown.</param>
internal sealed class _ChatEntry(string role, string text)
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Role of the user.</summary>
	internal const string _USER = "user";

	/// <summary>Role of the assistant.</summary>
	internal const string _ASSISTANT = "assistant";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the role.</summary>
	internal string _Role
	{
		get;
	} = role;


	/// <summary>Gets or sets the text.</summary>
	internal string _Text
	{
		get; set;
	} = text;


	/// <summary>Gets or sets the context that rqoon has sent with a question (current statement, structure, help), empty if
	///          none.</summary>
	/// <remarks>The context is kept, so that the conversation is sent the same way again and a model that keeps it (GitHub
	///          Copilot) can continue it.</remarks>
	internal string _Context
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the qualified name of the table or view that an answer documents ("Documentation" in the
	///          explorer), empty if the answer is no documentation.</summary>
	/// <remarks>Documentation can be copied as Markdown and saved; its code blocks are examples and have no actions but
	///          "Copy".</remarks>
	internal string _Document
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the message has been summarized (<see cref="_ConnectionData._Summary"/>); it is still shown, but
	///          no longer sent to the model.</summary>
	internal bool _Summarized
	{
		get; set;
	}


	/// <summary>Gets if the answer is documentation of a table or view (<see cref="_Document"/>).</summary>
	internal bool _IsDocument
	{
		get { return (_Document.Length > 0); }
	}


	/// <summary>Gets the text sent to the model: the context in a <c>&lt;context&gt;</c> block, then the text.</summary>
	internal string _SentText
	{
		get { return ((_Context.Length == 0) ? _Text : ("<context>\n" + _Context.TrimEnd('\n') + "\n</context>\n\n" + _Text)); }
	}


	/// <summary>Gets if the message is a question of the user.</summary>
	internal bool _IsUser
	{
		get { return (_Role == _USER); }
	}
}
