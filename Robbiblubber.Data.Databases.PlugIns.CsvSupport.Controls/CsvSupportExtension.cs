namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport.Controls;

using System.Runtime.Versioning;



/// <summary>This class extends the plug-in CSV Support in rqoon with its windows: Data &gt; Export &gt; CSV..., Data &gt;
///          Import &gt; CSV... and the commands of the context menus (<see cref="_CsvExportWindow"/>,
///          <see cref="_CsvImportWindow"/>).</summary>
[SupportedOSPlatform("windows")]
[PlugInExtension(typeof(CsvSupportPlugIn))]
public sealed class CsvSupportExtension: IPlugInExtension
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IPlugInExtension                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Initialize(IPlugIn plugIn, IPlugInHost host)
	{
		ArgumentNullException.ThrowIfNull(plugIn);
		ArgumentNullException.ThrowIfNull(host);

		_CsvSettings settings = ((CsvSupportPlugIn) plugIn)._Settings!;

		host.AddMenuCommand(PlugInMenuPaths.DATA_EXPORT, new PlugInCommand("&CSV…", m => _CsvExportWindow._Show(settings, m))
		{
			Symbol = "dbcsv:menu.export",
			Enabled = (m => CsvSupportPlugIn._CanExport(m))
		});

		PlugInCommand context = new("&Export to CSV…", m => _CsvExportWindow._Show(settings, m))
		{
			Symbol = "dbcsv:menu.exportresult",
			Visible = (m => CsvSupportPlugIn._CanExport(m))
		};
		host.AddMenuCommand(PlugInMenuPaths.RESULT, context);
		host.AddMenuCommand(PlugInMenuPaths.EXPLORER_TABLE, context);
		host.AddMenuCommand(PlugInMenuPaths.EXPLORER_VIEW, context);

		host.AddMenuCommand(PlugInMenuPaths.DATA_IMPORT, new PlugInCommand("&CSV…", m => _CsvImportWindow._ShowAsync(settings, m))
		{
			Symbol = "dbcsv:menu.import",
			Enabled = (m => CsvSupportPlugIn._GetTable(m) is not null)
		});
		host.AddMenuCommand(PlugInMenuPaths.EXPLORER_TABLE, new PlugInCommand("&Import CSV…", m => _CsvImportWindow._ShowAsync(settings, m))
		{
			Symbol = "dbcsv:menu.importtable",
			Visible = (m => CsvSupportPlugIn._GetTable(m) is not null)
		});
	}
}
