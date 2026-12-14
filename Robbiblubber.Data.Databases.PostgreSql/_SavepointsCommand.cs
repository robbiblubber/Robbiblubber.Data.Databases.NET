namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Runtime.CompilerServices;

using Robbiblubber.Localization;



/// <summary>This class implements the client command <c>/savepoints [on|off]</c>.</summary>
/// <remarks>Without argument, the command shows if statements in an open transaction are protected by a savepoint
///          (<see cref="PostgreSqlInterpreter.StatementSavepoints"/>). <c>on</c> switches the savepoints on, <c>off</c> off.</remarks>
internal sealed class _SavepointsCommand: ISqlClientCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="prefix">Client command prefix.</param>
	public _SavepointsCommand(string prefix)
	{
		Syntax = prefix + "savepoints [on|off]";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlClientCommand                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Name
	{
		get { return "savepoints"; }
	}


	/// <inheritdoc/>
	public string Syntax
	{
		get;
	}


	/// <inheritdoc/>
	public string Description
	{
		get { return "postgresql:cmd.savepoints.description".LookUp("Shows or switches if an error in a transaction undoes only the failed statement."); }
	}


	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when the argument is invalid.</exception>
	/// <exception cref="NotSupportedException">Thrown when the interpreter is no <see cref="PostgreSqlInterpreter"/>.</exception>
	public async IAsyncEnumerable<SqlResult> ExecuteAsync(ISqlInterpreter interpreter, SqlStatement statement, IReadOnlyList<string> arguments,
														  [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(interpreter);
		ArgumentNullException.ThrowIfNull(arguments);
		if(interpreter is not PostgreSqlInterpreter ip) { throw new NotSupportedException("The interpreter does not support this command."); }

		if(arguments.Count > 0)
		{
			ip.StatementSavepoints = (arguments[0].ToLowerInvariant() switch
			{
				"on" => true,
				"off" => false,
				_ => throw new ArgumentException("databases:error.argument".LookUp("Invalid argument: $arg", ("arg", arguments[0])))
			});
		}

		await Task.CompletedTask.ConfigureAwait(false);
		yield return new SqlMessage(statement, SqlMessageSeverity.INFO,
									(ip.StatementSavepoints ? "postgresql:cmd.savepoints.on".LookUp("An error in a transaction undoes only the failed statement.")
															: "postgresql:cmd.savepoints.off".LookUp("An error aborts the transaction; roll it back to go on.")));
	}
}
