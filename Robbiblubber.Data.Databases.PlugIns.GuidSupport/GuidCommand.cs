namespace Robbiblubber.Data.Databases.PlugIns.GuidSupport;

using System.Globalization;
using System.Runtime.CompilerServices;

using Robbiblubber.Localization;



/// <summary>This class implements the client command <c>/guid [count]</c>: it writes new GUIDs, one per line.</summary>
public sealed class GuidCommand: ISqlClientCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of GUIDs.</summary>
	private const int _MAX_COUNT = 1000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="prefix">Client command prefix.</param>
	public GuidCommand(string prefix)
	{
		Syntax = prefix + "guid [count]";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlClientCommand                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Name
	{
		get { return "guid"; }
	}


	/// <inheritdoc/>
	public string Syntax
	{
		get;
	}


	/// <inheritdoc/>
	public string Description
	{
		get { return "dbguid:command.description".LookUp("Writes new GUIDs."); }
	}


	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when the count is not a number from 1 to 1000.</exception>
	public async IAsyncEnumerable<SqlResult> ExecuteAsync(ISqlInterpreter interpreter, SqlStatement statement, IReadOnlyList<string> arguments,
														  [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(statement);
		ArgumentNullException.ThrowIfNull(arguments);

		int count = 1;
		string text = string.Join(' ', arguments).Trim().TrimEnd(';').Trim();
		if((text.Length > 0) && ((!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count)) || (count < 1) || (count > _MAX_COUNT)))
		{
			throw new ArgumentException("dbguid:command.syntax".LookUp("Invalid syntax. Use: $syntax (count from 1 to $max)", ("syntax", Syntax),
																		 ("max", _MAX_COUNT.ToString(CultureInfo.InvariantCulture))));
		}

		await Task.CompletedTask.ConfigureAwait(false);
		for(int i = 0; i < count; i++)
		{
			cancellationToken.ThrowIfCancellationRequested();
			yield return new SqlMessage(statement, SqlMessageSeverity.INFO, Guid.NewGuid().ToString("D"));
		}
	}
}
