namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This class tests copying Joey's conversation as Markdown.</summary>
[TestFixture]
public class JoeyConversationTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a conversation.</summary>
	/// <returns>Returns the messages.</returns>
	private static List<_ChatEntry> _Conversation()
	{
		return [new(_ChatEntry._USER, "What is a view?"), new(_ChatEntry._ASSISTANT, "A stored query.\r\n\r\n```sql\nSELECT 1\n```"),
				new(_ChatEntry._USER, "  "), new(_ChatEntry._USER, "Thanks"), new(_ChatEntry._ASSISTANT, "You're welcome.")];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The whole conversation contains every message with text in order, separated by rules, with line feeds only.</summary>
	[Test]
	public void Conversation_ContainsAllMessages()
	{
		string text = _Prompts._GetConversationText(_Conversation(), 0);

		Assert.That(text, Does.StartWith("**"));
		Assert.That(text, Does.Not.Contain("\r"));
		Assert.That(text.Split("\n\n---\n\n"), Has.Length.EqualTo(4));
		Assert.That(text.IndexOf("What is a view?"), Is.LessThan(text.IndexOf("```sql\nSELECT 1\n```")));
		Assert.That(text.IndexOf("```sql"), Is.LessThan(text.IndexOf("Thanks")));
		Assert.That(text, Does.EndWith("You're welcome."));
	}


	/// <summary>The conversation from a message leaves out the earlier messages.</summary>
	[Test]
	public void Conversation_FromMessage()
	{
		string text = _Prompts._GetConversationText(_Conversation(), 3);

		Assert.That(text, Does.Not.Contain("What is a view?"));
		Assert.That(text.Split("\n\n---\n\n"), Has.Length.EqualTo(2));
		Assert.That(text, Does.Contain("Thanks"));
	}


	/// <summary>An empty conversation or a start behind the end gives an empty text.</summary>
	[Test]
	public void Conversation_Empty()
	{
		Assert.That(_Prompts._GetConversationText([], 0), Is.Empty);
		Assert.That(_Prompts._GetConversationText(_Conversation(), 5), Is.Empty);
	}
}
