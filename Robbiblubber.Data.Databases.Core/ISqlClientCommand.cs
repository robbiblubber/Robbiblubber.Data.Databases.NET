namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface provide a client command, such as <c>/transactions on</c>.</summary>
/// <remarks>Client commands are executed by the interpreter, not by the database. The interpreter matches a command by the first word
///          after <see cref="ISqlLanguage.ClientCommandPrefix"/>, case-insensitively, and passes the remaining words as
///          arguments.</remarks>
public interface ISqlClientCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the command, for example <c>transactions</c>.</summary>
	public string Name { get; }


	/// <summary>Gets the syntax of the command for the help text, for example <c>/transactions [on|off]</c>.</summary>
	public string Syntax { get; }


	/// <summary>Gets the description of the command in the current locale.</summary>
	public string Description { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes the command.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="statement">Statement.</param>
	/// <param name="arguments">Arguments.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the results, usually messages.</returns>
	public IAsyncEnumerable<SqlResult> ExecuteAsync(ISqlInterpreter interpreter, SqlStatement statement, IReadOnlyList<string> arguments,
													CancellationToken cancellationToken = default);
}
