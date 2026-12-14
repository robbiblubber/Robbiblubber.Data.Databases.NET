namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using MongoDB.Bson;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class implements the row command Edit Document… for edited results of collections.</summary>
[SupportedOSPlatform("windows")]
[SqlRowCommand(MongoDbProviderDescriptor.KEY)]
internal sealed class _EditDocumentCommand: _DocumentCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _EditDocumentCommand(): base("edit.document", "mongodb:command.edit.document", "Edit &Document…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DocumentCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Only for rows that exist in the database and have no changes that have not been applied.</remarks>
	public override string? GetDisabledText(SqlRowCommandContext context)
	{
		if(base.GetDisabledText(context) is string rval) { return rval; }

		if((context.Row is not SqlEditRow row) || (row.Original is null))
		{
			return "mongodb:document.disabled.new".LookUp("Only documents that have been written can be edited; apply the new row first.");
		}
		if(row.HasChanges || (row.State == SqlEditRowState.DELETED))
		{
			return "mongodb:document.disabled.changes".LookUp("Apply or discard the changes of the row first.");
		}
		return null;
	}


	/// <inheritdoc/>
	public override async Task<SqlRowCommandResult> ExecuteAsync(SqlRowCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MongoDbDocumentTarget target = (MongoDbDocumentTarget.FromTarget(context.Target) ?? throw new InvalidOperationException("The result is no collection."));
		SqlEditRow row = (context.Row ?? throw new InvalidOperationException("There is no current row."));

		BsonDocument? original = await target.LoadAsync(context.Interpreter, row, context.CancellationToken);
		if(original is null)
		{
			ThemedMessageBox.Show(context.Owner, "mongodb:document.error.missing".LookUp("The document does not exist anymore; it is removed from the result."),
								  Text.Replace("&", string.Empty).TrimEnd('…'), MessageBoxButtons.OK, MessageBoxIcon.Information);
			return SqlRowCommandResult.Refresh(null);
		}
		return _Show(context, target, original);
	}
}
