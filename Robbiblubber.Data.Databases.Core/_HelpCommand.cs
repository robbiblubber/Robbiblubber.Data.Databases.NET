namespace Robbiblubber.Data.Databases;

using System.Runtime.CompilerServices;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class implements the client command <c>/help</c>.</summary>
/// <remarks>The command lists the client commands of the interpreter with their syntax and description.</remarks>
internal sealed class _HelpCommand: ISqlClientCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="prefix">Client command prefix.</param>
	public _HelpCommand(string prefix)
	{
		Syntax = prefix + "help";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlClientCommand                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Name
	{
		get { return "help"; }
	}


	/// <inheritdoc/>
	public string Syntax
	{
		get;
	}


	/// <inheritdoc/>
	public string Description
	{
		get { return "databases:cmd.help.description".LookUp("Lists the client commands."); }
	}


	/// <inheritdoc/>
	public async IAsyncEnumerable<SqlResult> ExecuteAsync(ISqlInterpreter interpreter, SqlStatement statement, IReadOnlyList<string> arguments,
														  [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(interpreter);

		StringBuilder text = new();
		int width = interpreter.ClientCommands.Max(m => m.Syntax.Length);

		text.Append("databases:cmd.help.header".LookUp("Client commands:"));
		foreach(ISqlClientCommand i in interpreter.ClientCommands.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase))
		{
			text.AppendLine();
			text.Append("  ").Append(i.Syntax.PadRight(width)).Append("  ").Append(i.Description);
		}

		await Task.CompletedTask.ConfigureAwait(false);
		yield return new SqlMessage(statement, SqlMessageSeverity.INFO, text.ToString());
	}
}
