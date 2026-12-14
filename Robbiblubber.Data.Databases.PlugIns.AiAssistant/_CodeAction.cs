namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This enumeration defines what can be done with a code block of the chat.</summary>
internal enum _CodeAction
{
	/// <summary>Copy the code to the clipboard.</summary>
	COPY = 0,

	/// <summary>Insert the code at the cursor of the editor.</summary>
	INSERT = 1,

	/// <summary>Replace the current statement of the editor.</summary>
	REPLACE = 2,

	/// <summary>Open the code in a new script tab.</summary>
	NEW_TAB = 3,

	/// <summary>Execute the code in the current script tab, after a confirmation.</summary>
	RUN = 4,

	/// <summary>Copy the text of a whole message to the clipboard, as it is shown.</summary>
	COPY_TEXT = 5,

	/// <summary>Copy a whole message to the clipboard as Markdown.</summary>
	COPY_MARKDOWN = 6,

	/// <summary>Save a whole message as a Markdown file.</summary>
	SAVE = 7,

	/// <summary>Copy the whole conversation to the clipboard as Markdown.</summary>
	COPY_CONVERSATION = 8,

	/// <summary>Copy the conversation from a message to the end to the clipboard as Markdown.</summary>
	COPY_CONVERSATION_FROM = 9,

	/// <summary>Save the whole conversation as a Markdown file.</summary>
	SAVE_CONVERSATION = 10,

	/// <summary>Let Joey pick what to remember from a message (and the question before an answer).</summary>
	REMEMBER = 11
}
