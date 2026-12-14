namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using Microsoft.Extensions.AI;

using Robbiblubber.Localization;



/// <summary>This class writes the documentation of tables and views without the chat, for "Document Tables…"
///          (<see cref="_DocumentWindow"/>).</summary>
/// <remarks>Every table or view is asked about on its own, with the question of "Documentation" in the explorer, its structure
///          with indexes and the tools that look up the structure; queries are not allowed.</remarks>
internal static class _Documenter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the tables and views of a schema or database, also those in schemas of a database.</summary>
	/// <param name="cache">Catalog cache.</param>
	/// <param name="container">Schema or database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tables and views without system tables, ordered by their qualified names.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _GetRelationsAsync(SqlCatalogCache cache, ICatalogItem container, CancellationToken cancellationToken)
	{
		await cache.GetObjectsAsync(container, cancellationToken).ConfigureAwait(false);

		bool inside(ICatalogItem item)
		{
			for(ICatalogItem? i = item.Parent; i is not null; i = i.Parent)
			{
				if(ReferenceEquals(i, container)) { return true; }
			}
			return false;
		}

		return (await cache.GetObjectsAsync(cancellationToken).ConfigureAwait(false)).Where(m => SqlCatalogCache.IsRelation(m) && (!m.Flags.HasFlag(CatalogItemFlag.SYSTEM)) && inside(m))
																					   .OrderBy(m => m.QualifiedName, StringComparer.OrdinalIgnoreCase).ToList();
	}


	/// <summary>Gets the file of the documentation of a table or view.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="item">Table or view.</param>
	/// <returns>Returns the path, for example <c>ix2.assets.md</c> in the folder.</returns>
	internal static string _GetPath(string folder, ICatalogItem item)
	{
		return Path.Combine(folder, _Prompts._GetFileName(item.QualifiedName));
	}


	/// <summary>Removes a code fence around the whole answer, which some models put around Markdown.</summary>
	/// <param name="text">Answer.</param>
	/// <returns>Returns the text without the fence.</returns>
	internal static string _Unwrap(string text)
	{
		string rval = text.Trim();
		string[] lines = rval.Replace("\r\n", "\n").Split('\n');
		if((lines.Length >= 2) && lines[0].StartsWith("```", StringComparison.Ordinal) && (lines[0].Trim('`').Trim().ToLowerInvariant() is "" or "markdown" or "md") &&
		   (lines[^1].Trim() == "```"))
		{
			rval = string.Join("\n", lines[1..^1]).Trim();
		}
		return rval;
	}


	/// <summary>Asks the model for the documentation of a table or view.</summary>
	/// <param name="client">Chat client.</param>
	/// <param name="schema">Structure of the database; it may be sent.</param>
	/// <param name="item">Table or view.</param>
	/// <param name="instructions">Instructions (<see cref="_Prompts._GetInstructions"/>).</param>
	/// <param name="tools">Determines if the tools that look up the structure are offered.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the documentation in Markdown.</returns>
	/// <remarks>If the model does not support tools, the question is asked again without them.</remarks>
	/// <exception cref="InvalidOperationException">Thrown when the model has not answered.</exception>
	internal static async Task<string> _DocumentAsync(IChatClient client, _SchemaContext schema, ICatalogItem item, string instructions, bool tools,
													  CancellationToken cancellationToken)
	{
		_ChatEntry question = new(_ChatEntry._USER, _Prompts._GetCatalogText(_CatalogAction.DOCUMENT, item.QualifiedName, SqlCatalogCache.IsView(item)))
		{
			_Context = _Prompts._GetContext(null, await schema._DescribeAsync([item], true, cancellationToken).ConfigureAwait(false), null, [])
		};
		List<ChatMessage> messages = [new ChatMessage(ChatRole.User, question._SentText)];

		string text;
		using(_ChatTools? functions = (tools ? new _ChatTools(schema, null) : null))
		{
			try
			{
				text = (await client.GetResponseAsync(messages, new ChatOptions { Instructions = instructions, Tools = functions?._Create() }, cancellationToken).ConfigureAwait(false)).Text;
			}
			catch(Exception ex) when ((functions is not null) && (!cancellationToken.IsCancellationRequested) && _IsToolError(ex))
			{
				text = (await client.GetResponseAsync(messages, new ChatOptions { Instructions = instructions }, cancellationToken).ConfigureAwait(false)).Text;
			}
		}

		text = _Unwrap(text);
		if(text.Length == 0) { throw new InvalidOperationException("dbai:error.empty".LookUp("The model has not answered.")); }
		return text;
	}


	/// <summary>Gets if an error means that the model does not support tools.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns TRUE if the error is about tools, otherwise returns FALSE.</returns>
	internal static bool _IsToolError(Exception exception)
	{
		string message = exception.Message;
		return (message.Contains("tool", StringComparison.OrdinalIgnoreCase) || message.Contains("function", StringComparison.OrdinalIgnoreCase));
	}
}
