namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using MongoDB.Bson;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class provides methods for the editors of the export, the import, the dump and the restore.</summary>
[SupportedOSPlatform("windows")]
internal static class _MongoDbTransfers
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static members                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Formats in the order of the combo boxes.</summary>
	internal static readonly MongoDbFileFormat[] _Formats = [MongoDbFileFormat.JSON, MongoDbFileFormat.JSON_ARRAY, MongoDbFileFormat.CSV, MongoDbFileFormat.TSV,
															 MongoDbFileFormat.BSON];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the collections, time series and views of a database.</summary>
	/// <param name="database">Database.</param>
	/// <param name="views">Determines if views are included.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names in order; system collections are left out.</returns>
	internal static async Task<List<string>> _GetCollectionsAsync(MongoDbDatabaseItem database, bool views, CancellationToken cancellationToken)
	{
		List<BsonDocument> list = await database.Catalog.UseConnectionAsync((m, n) => MongoDbCatalog._ListCollectionsAsync(m, database.Name, null, n), cancellationToken);
		return list.Where(m => views || (MongoDbCatalog._String(m, "type") != "view")).Select(m => MongoDbCatalog._String(m, "name") ?? string.Empty)
				   .Where(m => (m.Length > 0) && (!m.StartsWith("system.", StringComparison.Ordinal))).ToList();
	}


	/// <summary>Gets the text of a format.</summary>
	/// <param name="format">Format.</param>
	/// <param name="import">Determines if the text is for the import, where JSON also reads arrays.</param>
	/// <returns>Returns the text.</returns>
	internal static string _GetText(MongoDbFileFormat format, bool import = false)
	{
		return format switch
		{
			MongoDbFileFormat.JSON_ARRAY => "mongodb:transfer.format.jsonarray".LookUp("JSON array"),
			MongoDbFileFormat.CSV => "mongodb:transfer.format.csv".LookUp("CSV (comma separated)"),
			MongoDbFileFormat.TSV => "mongodb:transfer.format.tsv".LookUp("TSV (tab separated)"),
			MongoDbFileFormat.BSON => "mongodb:transfer.format.bson".LookUp("BSON (like mongodump)"),
			_ => (import ? "mongodb:transfer.format.jsonimport".LookUp("JSON (one document per line or array)")
						 : "mongodb:transfer.format.json".LookUp("JSON (one document per line)"))
		};
	}


	/// <summary>Creates the combo box of the formats.</summary>
	/// <param name="import">Determines if the combo box is for the import, which has no JSON array.</param>
	/// <returns>Returns the combo box.</returns>
	internal static ComboBox _CreateFormatCombo(bool import)
	{
		return _MongoDbEditors._CreateCombo(_GetFormats(import).Select(m => _GetText(m, import)));
	}


	/// <summary>Gets the formats of the combo box.</summary>
	/// <param name="import">Determines if the formats are those of the import.</param>
	/// <returns>Returns the formats.</returns>
	internal static MongoDbFileFormat[] _GetFormats(bool import)
	{
		return (import ? _Formats.Where(m => m != MongoDbFileFormat.JSON_ARRAY).ToArray() : _Formats);
	}


	/// <summary>Gets the filter of the file dialogs for a format.</summary>
	/// <param name="format">Format.</param>
	/// <returns>Returns the filter, with all files as the second choice.</returns>
	internal static string _GetFilter(MongoDbFileFormat format)
	{
		string files = format switch
		{
			MongoDbFileFormat.CSV => "mongodb:transfer.filter.csv".LookUp("CSV Files (*.csv)|*.csv"),
			MongoDbFileFormat.TSV => "mongodb:transfer.filter.tsv".LookUp("TSV Files (*.tsv;*.tab)|*.tsv;*.tab"),
			MongoDbFileFormat.BSON => "mongodb:transfer.filter.bson".LookUp("BSON Files (*.bson)|*.bson"),
			_ => "mongodb:transfer.filter.json".LookUp("JSON Files (*.json;*.jsonl;*.ndjson)|*.json;*.jsonl;*.ndjson")
		};
		return (files + "|" + "mongodb:transfer.filter.all".LookUp("All Files (*.*)|*.*"));
	}


	/// <summary>Replaces the extension of a file name with the extension of a format if the file has the extension of another
	///          format.</summary>
	/// <param name="box">Field of the file name.</param>
	/// <param name="format">Format.</param>
	internal static void _SetExtension(TextBox box, MongoDbFileFormat format)
	{
		string text = box.Text.Trim();
		if((text.Length == 0) || (MongoDbExporter.GetFormat(text) is not MongoDbFileFormat current) || (current == format) ||
		   ((current == MongoDbFileFormat.JSON) && (format == MongoDbFileFormat.JSON_ARRAY))) { return; }

		box.Text = Path.ChangeExtension(text, MongoDbExporter.GetExtension(format));
	}


	/// <summary>Asks the user a question, after the pending messages: when Enter has clicked the button, its character message
	///          would otherwise answer it.</summary>
	/// <param name="owner">Control of the dialog.</param>
	/// <param name="text">Question.</param>
	/// <param name="title">Title.</param>
	/// <param name="warning">Determines if the question warns of a change that cannot be undone.</param>
	/// <param name="answerForTest">Function that answers instead of the user, for tests; NULL asks the user.</param>
	/// <returns>Returns TRUE if the user has answered yes.</returns>
	internal static async Task<bool> _ConfirmAsync(Control owner, string text, string title, bool warning, Func<string, bool>? answerForTest)
	{
		if(answerForTest is not null) { return answerForTest(text); }

		await Task.Yield();
		return (ThemedMessageBox.Show(owner.FindForm(), text, title, MessageBoxButtons.YesNo, (warning ? MessageBoxIcon.Warning : MessageBoxIcon.Question),
									  MessageBoxDefaultButton.Button2) == DialogResult.Yes);
	}


	/// <summary>Creates a progress that reports a number of documents as text.</summary>
	/// <param name="progress">Progress of the dialog.</param>
	/// <param name="symbol">Symbol of the text, with <c>$COUNT</c>.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the progress.</returns>
	internal static IProgress<long> _CountProgress(IProgress<string> progress, string symbol, string text)
	{
		return new Progress<long>(m => progress.Report(symbol.LookUp(text, ("COUNT", m.ToString("N0", System.Globalization.CultureInfo.CurrentCulture)))));
	}
}
