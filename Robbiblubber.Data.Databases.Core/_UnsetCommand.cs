namespace Robbiblubber.Data.Databases;

using System.Runtime.CompilerServices;

using Robbiblubber.Localization;



/// <summary>This class implements the client command <c>/unset name … | *</c>.</summary>
/// <remarks>The command removes the bind variables with the given names, <c>*</c> removes all. Names may be written with a bind
///          prefix and separated by spaces or commas.</remarks>
internal sealed class _UnsetCommand: ISqlClientCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="prefix">Client command prefix.</param>
	public _UnsetCommand(string prefix)
	{
		Syntax = prefix + "unset name …|*";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads an <c>/unset</c> statement.</summary>
	/// <param name="language">Language.</param>
	/// <param name="text">Statement text, with the client command prefix.</param>
	/// <param name="names">Receives the names of the variables, without prefix; NULL for all variables.</param>
	/// <returns>Returns TRUE if the statement is valid, otherwise FALSE.</returns>
	internal static bool _TryParse(ISqlLanguage language, string text, out IReadOnlyList<string>? names)
	{
		names = null;

		string[] words = _SetCommand._GetArguments(language, text, "unset").Split([' ', '\t', ','], StringSplitOptions.RemoveEmptyEntries);
		if(words.Length == 0) { return false; }
		if((words.Length == 1) && (words[0] == "*")) { return true; }

		List<string> list = [];
		foreach(string i in words)
		{
			string name = _SetCommand._StripPrefix(language, i);
			if(!SqlBindVariable.IsValidName(name)) { return false; }
			list.Add(name);
		}
		names = list;
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlClientCommand                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Name
	{
		get { return "unset"; }
	}


	/// <inheritdoc/>
	public string Syntax
	{
		get;
	}


	/// <inheritdoc/>
	public string Description
	{
		get { return "databases:cmd.unset.description".LookUp("Removes bind variables, * removes all."); }
	}


	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when the syntax is invalid.</exception>
	public async IAsyncEnumerable<SqlResult> ExecuteAsync(ISqlInterpreter interpreter, SqlStatement statement, IReadOnlyList<string> arguments,
														  [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(interpreter);
		ArgumentNullException.ThrowIfNull(statement);

		if(!_TryParse(interpreter.Language, statement.Text, out IReadOnlyList<string>? names))
		{
			throw new ArgumentException("databases:error.bind.syntax".LookUp("Invalid syntax. Use: $syntax", ("syntax", Syntax)));
		}

		int count;
		if(names is null)
		{
			count = interpreter.BindVariables.Count;
			interpreter.BindVariables.Clear();
		}
		else { count = interpreter.BindVariables.Remove(names); }

		await Task.CompletedTask.ConfigureAwait(false);
		yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "databases:cmd.unset.done".LookUp("Bind variables removed: $count", ("count", count)));
	}
}
