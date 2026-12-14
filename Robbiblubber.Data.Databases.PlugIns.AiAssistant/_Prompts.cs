namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class builds what is sent to the model: the instructions and the context of a question.</summary>
/// <remarks><para>The instructions are in English and stay the same during a chat as long as the connection and the notes do
///          not change, so that a model that keeps the conversation (GitHub Copilot) can continue it. What changes with every
///          question (the current statement, the structure of the tables it uses, help excerpts) is sent as context in front of
///          the question (<see cref="_ChatEntry._SentText"/>).</para>
///          <para>Context lines that have been sent before in the same chat are left out (<see cref="_GetContext"/>).</para></remarks>
internal static class _Prompts
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum length of the current statement in the context.</summary>
	internal const int _MAX_STATEMENT_LENGTH = 8000;

	/// <summary>Maximum length of the execution plans of a question.</summary>
	internal const int _MAX_PLAN_LENGTH = 12000;

	/// <summary>Maximum length of a message in the text to summarize; longer messages are shortened.</summary>
	internal const int _MAX_SUMMARY_MESSAGE_LENGTH = 6000;

	/// <summary>Instructions for summarizing the earlier part of a chat.</summary>
	internal const string _SUMMARY_INSTRUCTIONS = "You summarize the earlier part of a conversation between a user and Joey, the SQL assistant of the database "
		+ "client rqoon, so that the conversation can go on without it. Keep what the user wants to achieve, the tables, columns and relations that "
		+ "were found, SQL statements that were agreed on or worked (verbatim, in sql blocks), facts learned from results, decisions and open "
		+ "questions. Leave out greetings and explanations that are no longer needed. Write at most about 400 words, in the language of the "
		+ "conversation, as notes without an introduction.";

	/// <summary>Instructions to pick what Joey remembers from a conversation for later chats.</summary>
	internal const string _MEMORY_INSTRUCTIONS = "You pick what is worth remembering from a conversation between a user and Joey, the SQL assistant of the "
		+ "database client rqoon, for later conversations about the same database. Keep only lasting facts: what tables, columns and relations "
		+ "mean, naming conventions, units and codes, business rules, the user's preferences, and short statements that proved useful. Leave "
		+ "out anything that only mattered for this conversation, results that will change, and greetings. Write one fact per line, each a "
		+ "short, self-contained sentence starting with \"- \", at most 15 lines, in the language of the conversation. Write nothing else. "
		+ "If points already remembered from this conversation are given, your answer replaces them: write the complete, updated list for "
		+ "this conversation, keep the points that are still true, merge duplicates, correct what has changed and add new facts. Never repeat "
		+ "what is already remembered from other conversations. If there is nothing worth remembering, write nothing.";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the instructions.</summary>
	/// <param name="providerName">Name of the database provider, NULL if not connected.</param>
	/// <param name="serverVersion">Server version, NULL if not known.</param>
	/// <param name="dialect">Name of the SQL dialect, NULL if not known.</param>
	/// <param name="notes">Notes of the user for the connection.</param>
	/// <param name="structure">Determines if the structure of the database may be sent; if not, the model is told that it does
	///                         not know which objects exist.</param>
	/// <param name="tools">Determines if the model can look up the structure (<see cref="_ChatTools"/>).</param>
	/// <param name="queries">Determines if the model can run read-only queries.</param>
	/// <returns>Returns the instructions.</returns>
	internal static string _GetInstructions(string? providerName, string? serverVersion, string? dialect, string notes, bool structure = true, bool tools = false,
											 bool queries = false)
	{
		StringBuilder rval = new();
		rval.Append("You are Joey, the AI assistant of rqoon, a SQL client for databases such as PostgreSQL, Oracle, MySQL, MariaDB, ")
			.Append("SQLite and ODBC data sources. You help the user to write, understand and improve SQL for the connected database ")
			.Append("and answer questions about rqoon.\n\n");

		rval.Append("Rules:\n");
		rval.Append("- Answer in the language of the user's last message.\n");
		rval.Append("- Be concise. Use Markdown: short paragraphs, lists, **bold** and `code`.\n");
		rval.Append("- Put SQL in fenced code blocks marked ```sql. Write SQL for the dialect of the connected database.\n");
		if(queries)
		{
			rval.Append("- You can run a read-only query with run_query to look at data, for example values, counts or whether rows exist. The user ")
				.Append("confirms the queries, they run on a separate connection and you see at most ").Append(_ChatTools._MAX_ROWS).Append(" rows. ")
				.Append("Use it only when the answer needs data, and keep queries small (filter the rows and limit them as the dialect allows). ")
				.Append("You cannot run anything else. Never claim that you have run other statements or know their results.\n");
			rval.Append("- When the user wants data changed, write the statement for the user to execute; you cannot execute it. Look up the ")
				.Append("table first and identify the rows by the columns that fit the user's words (for example a name, not an id). Run a ")
				.Append("query to check which rows match, say how many, and name rows of other tables that refer to them.\n");
			rval.Append("- Check results before you answer: no rows, only zeros or only NULLs where data is expected usually mean a wrong join ")
				.Append("or filter. Then look at the structure again and try another query instead of answering with the doubtful result. ")
				.Append("Give the answer, then the query that produced it in a sql block.\n");
		}
		else { rval.Append("- You cannot execute SQL and you do not see any data. Never claim that you have run a statement or know its result.\n"); }
		rval.Append("- The user executes SQL. For statements that change data or structure (INSERT, UPDATE, DELETE, MERGE, CREATE, ALTER, DROP, ")
			.Append("TRUNCATE, GRANT, ...), point out what they change.\n");
		if(tools)
		{
			rval.Append("- Before you write a statement for a table that is not described in the context, look it up with describe_tables.\n");
			rval.Append("- Use the tables and columns of the structure you are given. If you need others, look them up with find_objects, ")
				.Append("describe_tables and get_definition instead of guessing names. If something does not exist, say so.\n");
			rval.Append("- Before you write a query that joins tables, describe all tables it needs, also the tables in between that connect ")
				.Append("them (for example calloffs -> contracts -> suppliers). Join on declared references, or on columns whose names point ")
				.Append("to another table (marked \"name suggests a reference to\", for example kcontract or contract_id -> contracts.id). ")
				.Append("Never join columns only because their values might look alike, such as a name to a code.\n");
		}
		else { rval.Append("- Use the tables and columns of the structure you are given. If something is not in it, say so instead of guessing names.\n"); }
		rval.Append("- A message can start with a <context> block that rqoon adds: the current statement in the editor, the structure of ")
			.Append("tables and excerpts of the help of rqoon. The user has not written it and may not see it. Use it, but do not repeat it.\n");
		rval.Append("- To improve a statement, give the improved statement in one sql block, then list the changes briefly.\n");
		rval.Append("- To complete a statement, give the whole completed statement in one sql block.\n");
		rval.Append("- To explain an error, say briefly what causes it, then give the corrected statement in one sql block if it can be ")
			.Append("corrected. If the cause is outside the statement (permissions, connection, missing objects), say what to check.\n");
		rval.Append("- To analyze an execution plan, name the costly steps (for example full scans of large tables, sorts, nested loops) ")
			.Append("and suggest indexes or a rewritten statement in sql blocks. Plans are estimates; say so where it matters.\n");
		rval.Append("- In rqoon, Ctrl+Enter executes the current statement and F5 the whole script. Bind variables are written like :name ")
			.Append("(the prefixes depend on the database) and set with the client command /set name = value.\n\n");

		if(string.IsNullOrWhiteSpace(providerName))
		{
			rval.Append("rqoon is not connected to a database.\n");
		}
		else
		{
			rval.Append("Connected database: ").Append(providerName);
			if(!string.IsNullOrWhiteSpace(serverVersion)) { rval.Append(", server version ").Append(serverVersion); }
			rval.Append('\n');
			if(!string.IsNullOrWhiteSpace(dialect)) { rval.Append("SQL dialect: ").Append(dialect).Append('\n'); }
			if(!structure)
			{
				rval.Append("The user has not allowed you to see the structure of this database. You do not know which tables, views, functions ")
					.Append("or other objects exist, so never say that an object exists or does not exist. To explain an object, ask the user ")
					.Append("for its definition; or mention that the structure can be allowed in Tools > Settings > Joey (AI).\n");
			}
		}

		if(!string.IsNullOrWhiteSpace(notes))
		{
			rval.Append("\nNotes of the user about this database (follow them):\n").Append(notes.Trim()).Append('\n');
		}
		return rval.ToString();
	}


	/// <summary>Adds what Joey remembers from earlier chats to the instructions.</summary>
	/// <param name="instructions">Instructions.</param>
	/// <param name="memory">Memory, one entry per line (<see cref="_ConnectionData._GetMemoryText"/>), empty if there is none.</param>
	/// <returns>Returns the instructions.</returns>
	internal static string _AddMemory(string instructions, string memory)
	{
		if(memory.Trim().Length == 0) { return instructions; }
		return (instructions.TrimEnd() + "\n\nWhat you remember from earlier chats about this database (use it, but the notes of the user and the " +
				"current structure take precedence):\n" + memory.Trim() + "\n");
	}


	/// <summary>Adds the sources of the connection to the instructions.</summary>
	/// <param name="instructions">Instructions.</param>
	/// <param name="sources">Sources, one per line (<see cref="_SourceFiles._Describe"/>), empty if there are none.</param>
	/// <returns>Returns the instructions.</returns>
	internal static string _AddSources(string instructions, string sources)
	{
		if(sources.Trim().Length == 0) { return instructions; }
		return (instructions.TrimEnd() + "\n\nSources that the user has added for this connection, for example source code of applications " +
				"that use the database. When they can help, for example to find out how a table or column is used, look at them with " +
				"list_files, search_files and read_file; the user may have to allow it first. Name the files you have used.\n" + sources.Trim() + "\n");
	}


	/// <summary>Gets the entries Joey has picked to remember from the answer to <see cref="_MEMORY_INSTRUCTIONS"/>.</summary>
	/// <param name="text">Answer.</param>
	/// <returns>Returns the entries without list markers; empty lines are left out.</returns>
	internal static List<string> _ParseMemory(string text)
	{
		List<string> rval = [];
		foreach(string i in text.Replace("\r\n", "\n").Split('\n'))
		{
			string line = i.Trim();
			if(line.StartsWith("```", StringComparison.Ordinal)) { continue; }
			line = line.TrimStart('-', '*', '•', ' ', '\t');
			if(line.Length > 0) { rval.Add(line); }
		}
		return rval;
	}


	/// <summary>Gets the request to pick what to remember from a conversation (<see cref="_MEMORY_INSTRUCTIONS"/>).</summary>
	/// <param name="messages">Messages, the oldest first.</param>
	/// <param name="current">Points remembered from this conversation so far; the answer replaces them.</param>
	/// <param name="other">Points remembered from other conversations; the answer must not repeat them.</param>
	/// <returns>Returns the text.</returns>
	internal static string _GetMemoryRequest(IEnumerable<_ChatEntry> messages, IEnumerable<string> current, IEnumerable<string> other)
	{
		StringBuilder rval = new();
		_AppendPoints(rval, "Already remembered from other conversations (do not repeat these):", other);
		_AppendPoints(rval, "Remembered from this conversation so far (your answer replaces these):", current);

		rval.Append("Conversation:\n\n");
		foreach(_ChatEntry i in messages)
		{
			rval.Append(i._IsUser ? "User: " : "Joey: ").Append(_Truncate(i._Text.Trim(), _MAX_SUMMARY_MESSAGE_LENGTH)).Append("\n\n");
		}
		return rval.ToString().TrimEnd('\n');
	}


	/// <summary>Gets the text to summarize: the summary so far and the messages that are summarized now.</summary>
	/// <param name="summary">Summary so far, empty if there is none.</param>
	/// <param name="messages">Messages, the oldest first.</param>
	/// <returns>Returns the text; long messages are shortened (<see cref="_MAX_SUMMARY_MESSAGE_LENGTH"/>), the context sent with
	///          questions is left out.</returns>
	internal static string _GetSummaryText(string summary, IEnumerable<_ChatEntry> messages)
	{
		StringBuilder rval = new();
		if(summary.Trim().Length > 0) { rval.Append("Summary of the conversation before:\n").Append(summary.Trim()).Append("\n\n"); }

		rval.Append("Conversation to summarize:\n\n");
		foreach(_ChatEntry i in messages)
		{
			rval.Append(i._IsUser ? "User: " : "Joey: ").Append(_Truncate(i._Text.Trim(), _MAX_SUMMARY_MESSAGE_LENGTH)).Append("\n\n");
		}
		return rval.ToString().TrimEnd('\n');
	}


	/// <summary>Adds the summary of the earlier part of the chat to the instructions.</summary>
	/// <param name="instructions">Instructions (<see cref="_GetInstructions"/>).</param>
	/// <param name="summary">Summary, empty if there is none.</param>
	/// <returns>Returns the instructions with the summary at the end.</returns>
	internal static string _AddSummary(string instructions, string summary)
	{
		if(summary.Trim().Length == 0) { return instructions; }
		return (instructions.TrimEnd() + "\n\nSummary of the earlier part of this conversation (the messages themselves are no longer sent):\n" + summary.Trim());
	}


	/// <summary>Gets the context of a question; lines sent before in the chat are left out.</summary>
	/// <param name="statement">Current statement in the editor, NULL or empty if there is none.</param>
	/// <param name="schema">Description of the structure (<see cref="_SchemaContext._DescribeAsync"/>), NULL if it is not sent.</param>
	/// <param name="help">Help excerpts, NULL if there are none.</param>
	/// <param name="previous">Messages of the chat so far.</param>
	/// <returns>Returns the context, empty if there is nothing new.</returns>
	internal static string _GetContext(string? statement, string? schema, string? help, IEnumerable<_ChatEntry> previous)
	{
		string sent = string.Join("\n", previous.Where(m => m._Context.Length > 0).Select(m => m._Context));
		StringBuilder rval = new();

		if(!string.IsNullOrWhiteSpace(statement))
		{
			string text = statement.Trim();
			if(text.Length > _MAX_STATEMENT_LENGTH) { text = text[.._MAX_STATEMENT_LENGTH] + "\n..."; }
			string block = "Current statement in the editor:\n```sql\n" + text + "\n```\n";
			if(!sent.Contains(block, StringComparison.Ordinal)) { rval.Append(block); }
		}

		if(!string.IsNullOrWhiteSpace(schema))
		{
			string[] lines = schema.Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(m => !sent.Contains(m, StringComparison.Ordinal)).ToArray();
			if(lines.Length > 0)
			{
				rval.Append("Structure of the database:\n");
				foreach(string i in lines) { rval.Append(i).Append('\n'); }
			}
		}

		if(!string.IsNullOrWhiteSpace(help))
		{
			string text = help.Trim();
			if(!sent.Contains(text, StringComparison.Ordinal)) { rval.Append("From the help of rqoon:\n").Append(text).Append('\n'); }
		}
		return rval.ToString();
	}


	/// <summary>Gets the question of an action on a table or view of the explorer, in the language of the user interface.</summary>
	/// <param name="action">Action.</param>
	/// <param name="name">Qualified name of the table or view.</param>
	/// <param name="view">Determines if it is a view.</param>
	/// <returns>Returns the question.</returns>
	internal static string _GetCatalogText(_CatalogAction action, string name, bool view)
	{
		return (action, view) switch
		{
			(_CatalogAction.QUERIES, _) => "dbai:prompt.queries".LookUp("Write a few useful example queries for $NAME: typical selections, filters, joins with related tables and aggregations. Give each query in its own sql block with one line about what it does.", ("NAME", name)),
			(_CatalogAction.DOCUMENT, false) => "dbai:prompt.documenttable".LookUp("Write documentation of the table $NAME in Markdown: its purpose, a table of the columns (name, type, meaning), keys, relations to other tables and indexes. Mark what you guess from names as a guess. Answer only with the document, without an introduction or closing remarks, so that it can be saved as a file.", ("NAME", name)),
			(_CatalogAction.DOCUMENT, true) => "dbai:prompt.documentview".LookUp("Write documentation of the view $NAME in Markdown: its purpose, a table of the columns (name, type, meaning) and the tables it reads from. Mark what you guess from names as a guess. Answer only with the document, without an introduction or closing remarks, so that it can be saved as a file.", ("NAME", name)),
			(_, true) => "dbai:prompt.describeview".LookUp("Describe the view $NAME: what it is probably for, what it shows and which tables it reads from.", ("NAME", name)),
			_ => "dbai:prompt.describetable".LookUp("Describe the table $NAME: what it is probably for, its columns, keys and relations to other tables.", ("NAME", name))
		};
	}


	/// <summary>Gets the name of a Markdown file for a message.</summary>
	/// <param name="name">Name, for example the qualified name of the table that the message documents.</param>
	/// <returns>Returns the name with the characters that are not allowed in file names replaced by underscores, with the
	///          extension ".md".</returns>
	internal static string _GetFileName(string name)
	{
		StringBuilder rval = new();
		foreach(char i in name.Trim()) { rval.Append((char.IsControl(i) || ("\\/:*?\"<>|".IndexOf(i) >= 0)) ? '_' : i); }
		if(rval.Length == 0) { rval.Append("joey"); }
		return rval.Append(".md").ToString();
	}


	/// <summary>Gets a conversation as Markdown: each message under the name of its author, separated by rules.</summary>
	/// <param name="messages">Messages of the chat.</param>
	/// <param name="start">Index of the first message.</param>
	/// <returns>Returns the text with line feeds, an empty string if there is no message.</returns>
	internal static string _GetConversationText(IReadOnlyList<_ChatEntry> messages, int start)
	{
		StringBuilder rval = new();
		for(int i = Math.Max(0, start); i < messages.Count; i++)
		{
			string text = messages[i]._Text.Replace("\r\n", "\n").Trim();
			if(text.Length == 0) { continue; }

			if(rval.Length > 0) { rval.Append("\n\n---\n\n"); }
			rval.Append("**").Append(messages[i]._IsUser ? "dbai:chat.you".LookUp("You") : "dbai:panel".LookUp("Joey")).Append(":**\n\n").Append(text);
		}
		return rval.ToString();
	}


	/// <summary>Gets the text of a Markdown file for a message.</summary>
	/// <param name="text">Text of the message.</param>
	/// <returns>Returns the text with Windows line breaks and a line break at the end.</returns>
	internal static string _ToFileText(string text)
	{
		return (text.Replace("\r\n", "\n").Trim('\n').Replace("\n", "\r\n") + "\r\n");
	}


	/// <summary>Gets the question about a result table, in the language of the user interface.</summary>
	/// <param name="table">Result table.</param>
	/// <param name="rows">Rows for the model (<see cref="_ChatTools._FormatTable"/>), NULL if they may not be sent.</param>
	/// <returns>Returns the question.</returns>
	internal static string _GetResultText(SqlTable table, string? rows)
	{
		StringBuilder rval = new("dbai:prompt.result".LookUp("Explain this result: what it shows, and what is notable (for example totals, extremes, trends, duplicates, missing values)."));
		rval.Append("\n\n");
		if(table.Statement is not null) { rval.Append("```sql\n").Append(table.Statement.Text.Trim()).Append("\n```\n\n"); }
		rval.Append("dbai:prompt.resultcolumns".LookUp("Columns:")).Append(' ').Append(string.Join(", ", table.Columns.Select(m => m.Name + " " + m.DataTypeName))).Append("\n\n");
		if(rows is null)
		{
			rval.Append("dbai:prompt.resultnorows".LookUp("The rows have not been sent. Explain what the result contains from the statement and the columns."));
		}
		else
		{
			rval.Append("dbai:prompt.resultrows".LookUp("Rows:")).Append('\n').Append(rows.TrimEnd());
		}
		return rval.ToString();
	}


	/// <summary>Gets the question of an action on a statement, in the language of the user interface.</summary>
	/// <param name="action">Action.</param>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the question.</returns>
	internal static string _GetActionText(_ChatAction action, string sql)
	{
		string request = action switch
		{
			_ChatAction.IMPROVE => "dbai:prompt.improve".LookUp("Improve this statement: make it correct, clearer and faster where possible."),
			_ChatAction.COMPLETE => "dbai:prompt.complete".LookUp("Complete this statement."),
			_ => "dbai:prompt.explain".LookUp("Explain what this statement does.")
		};
		return request + "\n\n```sql\n" + sql.Trim() + "\n```";
	}


	/// <summary>Gets the question about the errors of a run, in the language of the user interface.</summary>
	/// <param name="errors">Errors.</param>
	/// <returns>Returns the question.</returns>
	internal static string _GetErrorText(IReadOnlyList<_RunRecord._Error> errors)
	{
		StringBuilder rval = new();
		rval.Append((errors.Count > 1) ? "dbai:prompt.errors".LookUp("Explain these errors and how to fix them.")
									   : "dbai:prompt.error".LookUp("Explain this error and how to fix it."));

		string? last = null;
		foreach(_RunRecord._Error i in errors)
		{
			rval.Append("\n\n");
			string? statement = i._Statement?.Trim();
			if((!string.IsNullOrEmpty(statement)) && (statement != last))
			{
				rval.Append("```sql\n").Append(_Truncate(statement, _MAX_STATEMENT_LENGTH)).Append("\n```\n\n");
				last = statement;
			}

			string label = "dbai:prompt.message".LookUp("Error message");
			if((i._Position is int position) && (i._Statement is not null))
			{
				(int line, int column) = _RunRecord._GetLineColumn(i._Statement, position);
				label += " (" + "dbai:prompt.position".LookUp("line $LINE, column $COLUMN", ("LINE", line.ToString()), ("COLUMN", column.ToString())) + ")";
			}
			rval.Append(label).Append(":\n```text\n").Append(_Fence(i._Message.Trim())).Append("\n```");
		}
		return rval.ToString();
	}


	/// <summary>Gets the question about execution plans, in the language of the user interface.</summary>
	/// <param name="plans">Execution plans with their statements.</param>
	/// <returns>Returns the question.</returns>
	/// <remarks>The plans share <see cref="_MAX_PLAN_LENGTH"/>; longer plans are shortened.</remarks>
	internal static string _GetPlanText(IReadOnlyList<_RunRecord._Plan> plans)
	{
		StringBuilder rval = new();
		rval.Append((plans.Count > 1) ? "dbai:prompt.plans".LookUp("Analyze the execution plans of these statements: which steps are costly, and which indexes or changes would help?")
									  : "dbai:prompt.plan".LookUp("Analyze the execution plan of this statement: which steps are costly, and which indexes or changes would help?"));

		int length = (_MAX_PLAN_LENGTH / Math.Max(1, plans.Count));
		foreach(_RunRecord._Plan i in plans)
		{
			rval.Append("\n\n");
			if(!string.IsNullOrWhiteSpace(i._Statement)) { rval.Append("```sql\n").Append(_Truncate(i._Statement.Trim(), _MAX_STATEMENT_LENGTH)).Append("\n```\n\n"); }
			rval.Append("dbai:prompt.plantext".LookUp("Execution plan")).Append(":\n```text\n").Append(_Fence(_Truncate(i._Text.TrimEnd(), length))).Append("\n```");
		}
		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Appends a list of points with a heading, if there are any.</summary>
	/// <param name="text">Text.</param>
	/// <param name="heading">Heading.</param>
	/// <param name="points">Points.</param>
	private static void _AppendPoints(StringBuilder text, string heading, IEnumerable<string> points)
	{
		List<string> lines = points.Select(m => m.Replace("\r\n", "\n").Replace('\n', ' ').Trim()).Where(m => m.Length > 0).ToList();
		if(lines.Count == 0) return;

		text.Append(heading).Append('\n');
		foreach(string i in lines) { text.Append("- ").Append(i).Append('\n'); }
		text.Append('\n');
	}


	/// <summary>Shortens a text to a maximum length.</summary>
	/// <param name="text">Text.</param>
	/// <param name="length">Maximum length.</param>
	/// <returns>Returns the text, with "..." in a line of its own if it has been shortened.</returns>
	private static string _Truncate(string text, int length)
	{
		return ((text.Length > length) ? (text[..length] + "\n...") : text);
	}


	/// <summary>Makes a text safe for a code block: three backticks would end the block.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Fence(string text)
	{
		return text.Replace("\r\n", "\n").Replace("```", "'''");
	}
}



/// <summary>This enumeration defines the actions on the current statement.</summary>
internal enum _ChatAction
{
	/// <summary>Explain the statement.</summary>
	EXPLAIN = 0,

	/// <summary>Improve the statement.</summary>
	IMPROVE = 1,

	/// <summary>Complete the statement.</summary>
	COMPLETE = 2
}
