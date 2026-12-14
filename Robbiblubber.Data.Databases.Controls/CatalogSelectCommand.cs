namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Localization;



/// <summary>This class implements the explorer commands "Query › SELECT" and "Query › SELECT with Joins" for tables and views.</summary>
/// <remarks><para>The command writes the statement of <see cref="SqlSelectScript"/> into a new script tab
///          (<see cref="CatalogCommandContext.OpenScript"/>), or into the editor if the application has no tabs
///          (<see cref="CatalogCommandContext.CopyToEditor"/>); it does not run it.</para>
///          <para>The command works for every provider with <see cref="ITableItem"/>; a provider registers it with
///          <see cref="CatalogCommands.Register"/> or derives a class with <see cref="CatalogCommandAttribute"/>.</para></remarks>
[SupportedOSPlatform("windows")]
public class CatalogSelectCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="joins">Determines if the tables that the foreign keys refer to are joined.</param>
	public CatalogSelectCommand(bool joins)
	{
		Joins = joins;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the tables that the foreign keys refer to are joined.</summary>
	public bool Joins
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>"select" or "select.joins".</remarks>
	public string Key
	{
		get { return (Joins ? "select.joins" : "select"); }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.QUERY; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return (Joins ? "dbclient:command.select.joins".LookUp("SELECT with &Joins") : "dbclient:command.select".LookUp("&SELECT")); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return (Joins ? 20 : 10); }
	}


	/// <inheritdoc/>
	/// <remarks>Available for tables and views; with joins only for tables with foreign keys (<see cref="ITableItem.HasForeignKeys"/>;
	///          if the provider does not know it, for all tables), because otherwise the result is the same as without joins.</remarks>
	public virtual bool IsAvailable(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		if(item is not ITableItem table) { return false; }

		return (Joins ? (SqlCatalogCache.IsTable(item) && (table.HasForeignKeys != false)) : SqlCatalogCache.IsRelation(item));
	}


	/// <inheritdoc/>
	public virtual async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		ITableItem table = ((context.Item as ITableItem) ?? throw new InvalidOperationException("The item has no columns."));

		string script = await SqlSelectScript.CreateAsync(table, context.Language, Joins, context.CancellationToken);

		if(context.OpenScript is not null) { context.OpenScript(script); }
		else if(context.CopyToEditor is not null) { context.CopyToEditor(script); }
		else { Clipboard.SetText(script); }

		return CatalogCommandResult.None;
	}
}
