namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Runtime.CompilerServices;
using System.Runtime.Versioning;

using Robbiblubber.Localization;



/// <summary>This class implements the client command <c>/ai &lt;question&gt;</c>: it asks Joey a question in the panel of the
///          window that runs the script.</summary>
/// <remarks>The command does not wait for the answer: it appears in the panel, with everything the panel offers (asking for the
///          structure, tools, code blocks). The script goes on.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _AiCommand: ISqlClientCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Shared state.</summary>
	private readonly _AiState _State;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="state">Shared state.</param>
	/// <param name="prefix">Client command prefix.</param>
	internal _AiCommand(_AiState state, string prefix)
	{
		_State = state;
		Syntax = prefix + "ai <question>";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the question of the arguments of the command.</summary>
	/// <param name="arguments">Arguments.</param>
	/// <returns>Returns the question without a closing semicolon, empty if there is none.</returns>
	internal static string _GetQuestion(IReadOnlyList<string> arguments)
	{
		return string.Join(' ', arguments).Trim().TrimEnd(';').Trim();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlClientCommand                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	public string Name
	{
		get { return "ai"; }
	}


	/// <inheritdoc/>
	public string Syntax
	{
		get;
	}


	/// <inheritdoc/>
	public string Description
	{
		get { return "dbai:command.description".LookUp("Asks Joey a question. The answer appears in Joey's panel."); }
	}


	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when there is no question.</exception>
	/// <exception cref="InvalidOperationException">Thrown when AI support is disabled, the script does not run in a window or Joey is
	///                                              still answering.</exception>
	public async IAsyncEnumerable<SqlResult> ExecuteAsync(ISqlInterpreter interpreter, SqlStatement statement, IReadOnlyList<string> arguments,
														  [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(interpreter);
		ArgumentNullException.ThrowIfNull(statement);
		ArgumentNullException.ThrowIfNull(arguments);

		string question = _GetQuestion(arguments);
		if(question.Length == 0) { throw new ArgumentException("dbai:command.syntax".LookUp("Invalid syntax. Use: $syntax", ("syntax", Syntax))); }
		if(!_State._Options.Enabled) { throw new InvalidOperationException("dbai:error.disabled".LookUp("AI support is disabled. Enable it in Tools > Settings > Joey (AI).")); }

		IPlugInWindow window = (_State._FindWindow(interpreter) ?? throw new InvalidOperationException("dbai:command.nowindow".LookUp("Joey can only be asked in a SQL window.")));
		bool asked = ((window.Owner is Control owner) && owner.InvokeRequired) ? (bool) owner.Invoke(() => _Ask(window, question)) : _Ask(window, question);
		if(!asked) { throw new InvalidOperationException("dbai:command.busy".LookUp("Joey is still answering. Ask again when the answer is complete.")); }

		await Task.CompletedTask.ConfigureAwait(false);
		yield return new SqlMessage(statement, SqlMessageSeverity.INFO, "dbai:command.asked".LookUp("Asked Joey. The answer appears in Joey's panel."));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Shows the panel of a window and asks the question there.</summary>
	/// <param name="window">Window.</param>
	/// <param name="question">Question.</param>
	/// <returns>Returns TRUE if the question has been asked, FALSE if Joey is still answering.</returns>
	private static bool _Ask(IPlugInWindow window, string question)
	{
		return ((window.ShowPanel(_AiState._PANEL_KEY) is _ChatPanel panel) && panel._Ask(question));
	}
}
