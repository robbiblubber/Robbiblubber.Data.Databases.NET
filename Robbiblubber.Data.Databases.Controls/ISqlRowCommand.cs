namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>Commands for rows of edited results implement this interface.</summary>
/// <remarks><para>Row commands appear in the context menu of a result table (<see cref="SqlResultView"/>) while the table is edited,
///          for example "Edit Document…" of MongoDB. They belong to a provider and are registered with
///          <see cref="SqlRowCommands.Register"/> or found by <see cref="SqlRowCommands.Discover(System.Reflection.Assembly)"/>
///          through <see cref="SqlRowCommandAttribute"/>.</para>
///          <para>A command writes to the database itself, on the interpreter of the context, and tells the result view in its
///          result how the row has changed (<see cref="SqlRowCommandResult"/>).</para></remarks>
[SupportedOSPlatform("windows")]
public interface ISqlRowCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of the command; it is unique among the row commands of a provider, for example "edit.document".</summary>
	public string Key { get; }


	/// <summary>Gets the menu text, in the current locale.</summary>
	public string Text { get; }


	/// <summary>Gets the position of the command in the menu; lower values come first.</summary>
	public int Order { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the command is shown for a result.</summary>
	/// <param name="context">Context with the edited result and the current row.</param>
	/// <returns>Returns TRUE if the command is shown, otherwise returns FALSE.</returns>
	public bool IsAvailable(SqlRowCommandContext context);


	/// <summary>Gets why a shown command cannot be executed now, for example because the row has changes that have not been
	///          applied.</summary>
	/// <param name="context">Context with the edited result and the current row.</param>
	/// <returns>Returns the text, shown as tool tip of the disabled menu item; NULL if the command can be executed.</returns>
	public string? GetDisabledText(SqlRowCommandContext context);


	/// <summary>Executes the command, usually by showing a window.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns the result: how the rows of the result have changed.</returns>
	public Task<SqlRowCommandResult> ExecuteAsync(SqlRowCommandContext context);
}
