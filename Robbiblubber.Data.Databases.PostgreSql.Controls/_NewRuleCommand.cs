namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command New › Rule… on tables and views and on their folder "Rules": it opens a script with
///          a template of <c>CREATE RULE</c> for the table or view.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewRuleCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the table or view of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the table or view if it can have rules, otherwise NULL.</returns>
	private static PostgreSqlTableItem? _GetTable(ICatalogItem item)
	{
		PostgreSqlTableItem? rval = _PostgreSqlEditors._GetTable(item, PostgreSqlKinds.Rule);
		return (((rval is not null) && (rval.RelationKind is "r" or "p" or "v") && (!rval.Flags.HasFlag(CatalogItemFlag.SYSTEM))) ? rval : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the script of a rule.</summary>
	/// <param name="table">Table or view.</param>
	/// <returns>Returns the script.</returns>
	internal static string _CreateScript(PostgreSqlTableItem table)
	{
		string name = table.QualifiedName;
		if(table.RelationKind == "v")
		{
			return ("CREATE OR REPLACE RULE new_rule AS\n" +
					"    ON INSERT TO " + name + "\n" +
					"    DO INSTEAD\n" +
					"    INSERT INTO table_name (column_name) VALUES (NEW.column_name);\n" +
					"\n" +
					"-- Events: SELECT, INSERT, UPDATE, DELETE; DO ALSO adds the commands, DO INSTEAD replaces the statement.\n" +
					"-- NEW is the new row (INSERT, UPDATE), OLD the old row (UPDATE, DELETE).\n");
		}
		return ("CREATE OR REPLACE RULE new_rule AS\n" +
				"    ON DELETE TO " + name + "\n" +
				"    WHERE OLD.column_name IS NOT NULL\n" +
				"    DO INSTEAD NOTHING;\n" +
				"\n" +
				"-- Events: INSERT, UPDATE, DELETE; DO ALSO adds the commands, DO INSTEAD replaces the statement.\n" +
				"-- NEW is the new row (INSERT, UPDATE), OLD the old row (UPDATE, DELETE). Triggers are usually the better choice.\n");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "new.rule"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.NEW; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "postgresql:command.new.rule".LookUp("&Rule…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 60; }
	}


	/// <inheritdoc/>
	public bool IsAvailable(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);
		return (_GetTable(item) is not null);
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlTableItem table = (_GetTable(context.Item) ?? throw new InvalidOperationException("The item has no table."));
		Action<string> open = (context.OpenScript ?? context.CopyToEditor ?? throw new InvalidOperationException("The application cannot open scripts."));
		open(_CreateScript(table));
		return Task.FromResult(CatalogCommandResult.None);
	}
}
