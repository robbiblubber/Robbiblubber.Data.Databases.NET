namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class reads the head of the statement of a module (<c>CREATE VIEW</c>, <c>CREATE PROCEDURE</c>,
///          <c>CREATE FUNCTION</c>, <c>CREATE TRIGGER</c>), as SQL Server stores it in <c>sys.sql_modules</c>.</summary>
internal sealed class _SqlServerModule
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="text">Text of the statement.</param>
	/// <param name="tokens">Tokens without white space and comments.</param>
	private _SqlServerModule(string text, List<SqlToken> tokens)
	{
		Text = text;
		Tokens = tokens;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the head of a statement.</summary>
	/// <param name="text">Text of the statement.</param>
	/// <returns>Returns the head, NULL if the statement is no <c>CREATE</c>, <c>CREATE OR ALTER</c> or <c>ALTER</c> of a module
	///          with a name.</returns>
	internal static _SqlServerModule? _Read(string text)
	{
		List<SqlToken> tokens = SqlServerDefinitions._Tokens(text);
		_SqlServerModule rval = new(text, tokens);

		int i = 0;
		string w = rval._Word(i);
		if(w == "CREATE")
		{
			rval.CreateStart = tokens[0].Start;
			rval.CreateEnd = tokens[0].Start + tokens[0].Length;
			i++;
			if((rval._Word(i) == "OR") && (rval._Word(i + 1) == "ALTER"))
			{
				rval.IsCreateOrAlter = true;
				rval.CreateEnd = tokens[i + 1].Start + tokens[i + 1].Length;
				i += 2;
			}
		}
		else if(w == "ALTER")
		{
			rval.IsAlter = true;
			rval.CreateStart = tokens[0].Start;
			rval.CreateEnd = tokens[0].Start + tokens[0].Length;
			i++;
		}
		else { return null; }

		rval.Kind = rval._Word(i) switch
		{
			"PROC" or "PROCEDURE" => "PROCEDURE",
			"FUNCTION" => "FUNCTION",
			"VIEW" => "VIEW",
			"TRIGGER" => "TRIGGER",
			_ => string.Empty
		};
		if(rval.Kind.Length == 0) { return null; }
		i++;

		if(SqlServerDefinitions._ReadName(tokens, text, ref i) is not { } name) { return null; }
		rval.Schema = name.Schema;
		rval.Name = name.Name;
		rval.Index = i;
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of the statement.</summary>
	internal string Text
	{
		get;
	}


	/// <summary>Gets the tokens without white space and comments.</summary>
	internal List<SqlToken> Tokens
	{
		get;
	}


	/// <summary>Gets the kind: <c>PROCEDURE</c>, <c>FUNCTION</c>, <c>VIEW</c> or <c>TRIGGER</c>.</summary>
	internal string Kind
	{
		get; private set;
	} = string.Empty;


	/// <summary>Gets the schema of the name, NULL if the name has none.</summary>
	internal string? Schema
	{
		get; private set;
	}


	/// <summary>Gets the name.</summary>
	internal string Name
	{
		get; private set;
	} = string.Empty;


	/// <summary>Gets or sets the index of the token after the name; the parsers of the kinds move it on.</summary>
	internal int Index
	{
		get; set;
	}


	/// <summary>Gets if the statement starts with <c>CREATE OR ALTER</c>.</summary>
	internal bool IsCreateOrAlter
	{
		get; private set;
	}


	/// <summary>Gets if the statement starts with <c>ALTER</c>.</summary>
	internal bool IsAlter
	{
		get; private set;
	}


	/// <summary>Gets the position of <c>CREATE</c> or <c>ALTER</c>.</summary>
	internal int CreateStart
	{
		get; private set;
	}


	/// <summary>Gets the position after <c>CREATE</c>, <c>CREATE OR ALTER</c> or <c>ALTER</c>.</summary>
	internal int CreateEnd
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a word of the statement in upper case.</summary>
	/// <param name="index">Index of the token.</param>
	/// <returns>Returns the word, empty if there is no such token.</returns>
	internal string _Word(int index)
	{
		return SqlServerDefinitions._Word(Tokens, Text, index);
	}


	/// <summary>Gets the statement with <c>CREATE OR ALTER</c> instead of <c>CREATE</c> or <c>ALTER</c>.</summary>
	/// <returns>Returns the statement.</returns>
	internal string _AsCreateOrAlter()
	{
		if(IsCreateOrAlter) { return Text; }
		return (Text[..CreateStart] + "CREATE OR ALTER" + Text[CreateEnd..]);
	}


	/// <summary>Reads a list in parentheses, for example the columns of a view.</summary>
	/// <returns>Returns the text between the parentheses, NULL if the token at <see cref="Index"/> is no opening parenthesis.</returns>
	internal string? _ReadParentheses()
	{
		if((Index >= Tokens.Count) || (Tokens[Index].GetText(Text) != "(")) { return null; }

		int start = (Tokens[Index].Start + 1), depth = 0;
		for(; Index < Tokens.Count; Index++)
		{
			string t = Tokens[Index].GetText(Text);
			if(t == "(") { depth++; }
			else if((t == ")") && (--depth == 0))
			{
				string rval = Text[start..Tokens[Index].Start].Trim();
				Index++;
				return rval;
			}
		}
		return null;
	}


	/// <summary>Reads the options after <c>WITH</c>, up to the next word that is no option.</summary>
	/// <param name="stop">Words that end the options, in upper case, for example <c>AS</c>.</param>
	/// <returns>Returns the text of the options, NULL if the token at <see cref="Index"/> is no <c>WITH</c>.</returns>
	internal string? _ReadWith(params string[] stop)
	{
		if(_Word(Index) != "WITH") { return null; }

		Index++;
		int start = ((Index < Tokens.Count) ? Tokens[Index].Start : Text.Length), end = start, depth = 0;
		for(; Index < Tokens.Count; Index++)
		{
			string t = Tokens[Index].GetText(Text);
			if(t == "(") { depth++; }
			else if(t == ")") { depth--; }
			else if((depth == 0) && stop.Contains(t.ToUpperInvariant())) { break; }
			end = (Tokens[Index].Start + Tokens[Index].Length);
		}
		return Text[start..end].Trim();
	}


	/// <summary>Gets the text after the token at <see cref="Index"/>, which must be <c>AS</c>.</summary>
	/// <returns>Returns the text, trimmed; NULL if the token is no <c>AS</c>.</returns>
	internal string? _ReadBody()
	{
		if(_Word(Index) != "AS") { return null; }

		SqlToken t = Tokens[Index];
		return Text[(t.Start + t.Length)..].Trim();
	}
}
