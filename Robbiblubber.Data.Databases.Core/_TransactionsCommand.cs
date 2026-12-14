namespace Robbiblubber.Data.Databases;

using System.Runtime.CompilerServices;

using Robbiblubber.Localization;



/// <summary>This class implements the client command <c>/transactions [on|off]</c>.</summary>
/// <remarks>Without argument, the command shows the transaction mode. <c>on</c> switches to manual transactions, <c>off</c> to
///          auto-commit.</remarks>
internal sealed class _TransactionsCommand: ISqlClientCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="prefix">Client command prefix.</param>
	public _TransactionsCommand(string prefix)
	{
		Syntax = prefix + "transactions [on|off]";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the message for a transaction mode.</summary>
	/// <param name="mode">Transaction mode.</param>
	/// <returns>Returns the message.</returns>
	private static string _GetModeText(SqlTransactionMode mode)
	{
		return ((mode == SqlTransactionMode.MANUAL) ? "databases:cmd.transactions.manual".LookUp("Manual transactions are on.")
													: "databases:cmd.transactions.auto".LookUp("Auto-commit is on."));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlClientCommand                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Name
	{
		get { return "transactions"; }
	}


	/// <inheritdoc/>
	public string Syntax
	{
		get;
	}


	/// <inheritdoc/>
	public string Description
	{
		get { return "databases:cmd.transactions.description".LookUp("Shows the transaction mode or switches manual transactions on or off."); }
	}


	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when the argument is invalid.</exception>
	/// <exception cref="NotSupportedException">Thrown when the interpreter does not derive from <see cref="SqlInterpreter"/>.</exception>
	public async IAsyncEnumerable<SqlResult> ExecuteAsync(ISqlInterpreter interpreter, SqlStatement statement, IReadOnlyList<string> arguments,
														  [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(interpreter);
		ArgumentNullException.ThrowIfNull(arguments);

		if(arguments.Count > 0)
		{
			if(interpreter is not SqlInterpreter ip) { throw new NotSupportedException("The interpreter does not support this command."); }

			switch(arguments[0].ToLowerInvariant())
			{
				case "on":
					ip._SetTransactionMode(SqlTransactionMode.MANUAL);
					break;
				case "off":
					ip._SetTransactionMode(SqlTransactionMode.AUTO_COMMIT);
					break;
				default:
					throw new ArgumentException("databases:error.argument".LookUp("Invalid argument: $arg", ("arg", arguments[0])));
			}
		}

		await Task.CompletedTask.ConfigureAwait(false);
		yield return new SqlMessage(statement, SqlMessageSeverity.INFO, _GetModeText(interpreter.TransactionMode));
	}
}
