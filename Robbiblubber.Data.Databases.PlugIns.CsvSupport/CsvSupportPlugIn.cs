namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;



/// <summary>This class implements the plug-in CSV Support: it exports result tables, tables and views as CSV.</summary>
/// <remarks><para>Data &gt; Export &gt; CSV... and "Export to CSV…" in the context menus of the result tables and of tables and
///          views in the explorer export a result table or all rows of a table or view. Data &gt; Export &gt; CSV... exports the
///          table or view selected in the explorer while the explorer has the focus (another item of the explorer disables it),
///          otherwise the table of the selected result tab.</para>
///          <para>The window has the file, the delimiter (comma, semicolon or tab), which values are quoted, the encoding, column
///          names in the first row and the number format. The choices are saved. Values are quoted as in RFC 4180.</para>
///          <para>Data &gt; Import &gt; CSV... and "Import CSV…" in the context menu of a table in the explorer import a CSV file
///          into the table (<see cref="_CsvImporter"/>).</para>
///          <para>The windows and the commands are in the extension of the plug-in for rqoon
///          (<c>Robbiblubber.Data.Databases.PlugIns.CsvSupport.Controls</c>); the plug-in itself has the settings and the CSV
///          reader, writer and importer.</para></remarks>
[PlugIn("CSV Support", "robbiblubber.org", Description = "Exports result tables, tables and views as CSV and imports CSV files into tables: Data > Export > CSV, Data > Import > CSV.",
			HelpPage = "plugins#csv")]
public sealed class CsvSupportPlugIn: IPlugIn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the settings, NULL before the plug-in has been initialized.</summary>
	internal _CsvSettings? _Settings
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a context has something to export: the table or view of the explorer if it refers to a catalog item,
	///          otherwise the result table.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns TRUE if there is something to export, otherwise FALSE.</returns>
	internal static bool _CanExport(IPlugInContext context)
	{
		return ((context.CatalogItem is null) ? (context.Table is not null) : (_GetItem(context) is not null));
	}


	/// <summary>Gets the table of the explorer that a context refers to, for an import.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns the table, NULL if the context does not refer to a table that can be changed or is not connected.</returns>
	internal static ICatalogItem? _GetTable(IPlugInContext context)
	{
		ICatalogItem? rval = context.CatalogItem;
		if((rval is null) || (!context.IsConnected) || string.IsNullOrWhiteSpace(rval.QualifiedName)) { return null; }
		if((rval is ITableItem table) && (!table.IsUpdatable)) { return null; }

		return (((rval.Kind.Base ?? rval.Kind) == CatalogKind.Table) ? rval : null);
	}


	/// <summary>Gets the table or view of the explorer that a context refers to.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns the item, NULL if the context does not refer to a table or view with data or is not connected.</returns>
	internal static ICatalogItem? _GetItem(IPlugInContext context)
	{
		ICatalogItem? rval = context.CatalogItem;
		if((rval is null) || (!context.IsConnected) || string.IsNullOrWhiteSpace(rval.Query)) { return null; }

		CatalogKind kind = (rval.Kind.Base ?? rval.Kind);
		return (((kind == CatalogKind.Table) || (kind == CatalogKind.View) || (kind == CatalogKind.MaterializedView)) ? rval : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IPlugIn                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Initialize(IPlugInHost host)
	{
		ArgumentNullException.ThrowIfNull(host);

		_Settings = new(host.ConfigurationDirectory);
	}
}
