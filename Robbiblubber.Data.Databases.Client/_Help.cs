namespace Robbiblubber.Data.Databases.Client;

using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;



/// <summary>This class shows the user help.</summary>
/// <remarks><para>The help consists of HTML pages in the folder <c>help</c> next to the application, with one subfolder per language,
///          for example <c>help\de\find.html</c>. The page is shown in the language of the application, otherwise in its base language,
///          otherwise in English, and opened in the default browser.</para>
///          <para>Providers and plug-ins name their page with <see cref="DbProviderAttribute.HelpPage"/> and
///          <see cref="PlugInAttribute.HelpPage"/>, for example <c>provider-oracle</c> or <c>plugins#csv</c>. If the help has the
///          page, Help &gt; Help On and "Show Help" in Tools &gt; Plug-Ins show it; otherwise they call <c>ShowHelp</c> of the
///          component, which usually opens its <c>HelpUrl</c>. A page with an anchor is opened through a small redirect page in the
///          temporary folder, because the shell drops the anchor of a file.</para></remarks>
[SupportedOSPlatform("windows")]
internal static class _Help
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Language used when the help is not available in the language of the application.</summary>
	private const string _FALLBACK_LANGUAGE = "en";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Start page of the help; it describes the SQL window.</summary>
	internal const string _START_PAGE = "index";

	/// <summary>Page of the connection dialog.</summary>
	internal const string _CONNECTIONS_PAGE = "connections";

	/// <summary>Address of the robbiblubber.org web site.</summary>
	internal const string _WEB_SITE = "https://robbiblubber.org/";

	/// <summary>File name of the redirect page for pages with an anchor, in the temporary folder.</summary>
	internal const string _REDIRECT_FILE = "rqoon-help.html";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the directory of the help; it has a subdirectory per language.</summary>
	internal static string _Directory
	{
		get { return Path.Combine(PathOp.ApplicationDirectory, "help"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the providers and the loaded plug-ins that have help (<see cref="DbProviderDescriptor.ProvidesHelp"/>,
	///          <see cref="IPlugIn.ProvidesHelp"/>).</summary>
	/// <returns>Returns the names and the functions that show the help: first the providers, then the plug-ins, each sorted by
	///          name.</returns>
	/// <remarks>Components whose <c>ProvidesHelp</c> throws an exception are left out.</remarks>
	internal static IReadOnlyList<(string Name, bool PlugIn, Func<bool> Show)> _GetHelpTopics()
	{
		List<(string Name, bool PlugIn, Func<bool> Show)> rval = [];
		foreach(DbProviderDescriptor i in DbProviders.All.OrderBy(m => m.DisplayName, StringComparer.CurrentCultureIgnoreCase))
		{
			if(_ProvidesHelp(() => ((_FindPage(i.HelpPage) is not null) || i.ProvidesHelp))) { rval.Add((i.DisplayName, false, () => _ShowHelp(i))); }
		}

		List<(string Name, bool PlugIn, Func<bool> Show)> plugins = [];
		foreach(IPlugIn i in _Program._PlugIns.Entries.Where(m => m.State == PlugInState.LOADED).SelectMany(m => m.PlugIns))
		{
			if(!_ProvidesHelp(() => ((_FindPage(_GetHelpPage(i)) is not null) || i.ProvidesHelp))) { continue; }

			string? name = i.GetType().GetCustomAttribute<PlugInAttribute>(false)?.Name;
			plugins.Add((string.IsNullOrWhiteSpace(name) ? i.GetType().Name : name, true, () => _ShowHelp(i)));
		}
		rval.AddRange(plugins.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase));
		return rval;
	}


	/// <summary>Fills the menu Help &gt; Help On with the providers and plug-ins that have help.</summary>
	/// <param name="menu">Menu item Help On.</param>
	/// <param name="owner">Window that shows the menu; error messages are shown over it.</param>
	/// <remarks>The providers and the plug-ins are separated by a line; the menu item is disabled if there is no help.</remarks>
	internal static void _FillHelpOn(ToolStripMenuItem menu, IWin32Window owner)
	{
		foreach(ToolStripItem i in menu.DropDownItems.Cast<ToolStripItem>().ToList()) { i.Dispose(); }
		menu.DropDownItems.Clear();

		bool? plugin = null;
		foreach((string name, bool isPlugIn, Func<bool> show) in _GetHelpTopics())
		{
			if((plugin == false) && isPlugIn) { menu.DropDownItems.Add(new ToolStripSeparator()); }
			plugin = isPlugIn;

			ToolStripMenuItem item = new(name.Replace("&", "&&") + "…");
			item.Click += (s, e) => _ShowHelpOn(owner, name, show);
			menu.DropDownItems.Add(item);
		}
		menu.Enabled = (menu.DropDownItems.Count > 0);
	}


	/// <summary>Shows a page of the help.</summary>
	/// <param name="owner">Window that requested the help; error messages are shown over it.</param>
	/// <param name="page">Page name without extension, optionally with an anchor, for example <c>connections</c> or
	///                    <c>plugins#csv</c>.</param>
	internal static void _Show(IWin32Window owner, string page)
	{
		(string File, string? Anchor)? target = (_FindPage(page) ?? _FindPage(_START_PAGE));
		if(target is not (string file, var anchor))
		{
			ThemedMessageBox.Show(owner, "rqoon:help.missing".LookUp("The help could not be found."), "rqoon:help.caption".LookUp("Help"),
								  MessageBoxButtons.OK, MessageBoxIcon.Error);
			return;
		}

		try
		{
			_Open(file, anchor);
		}
		catch(Exception ex)
		{
			ThemedMessageBox.Show(owner, "rqoon:help.failed".LookUp("The help could not be opened.\n\n$ERROR", ("ERROR", ex.Message)),
								  "rqoon:help.caption".LookUp("Help"), MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}


	/// <summary>Shows the help of a provider: its page in the help (<see cref="DbProviderDescriptor.HelpPage"/>) if the help has it,
	///          otherwise <see cref="DbProviderDescriptor.ShowHelp"/>.</summary>
	/// <param name="provider">Provider descriptor.</param>
	/// <returns>Returns TRUE if the help has been shown, FALSE if the provider has no help.</returns>
	/// <remarks>Exceptions are passed on to the caller, which shows them.</remarks>
	internal static bool _ShowHelp(DbProviderDescriptor provider)
	{
		if(_FindPage(provider.HelpPage) is (string file, var anchor))
		{
			_Open(file, anchor);
			return true;
		}
		return provider.ShowHelp();
	}


	/// <summary>Shows the help of a plug-in: its page in the help (<see cref="PlugInAttribute.HelpPage"/>) if the help has it,
	///          otherwise <see cref="IPlugIn.ShowHelp"/>.</summary>
	/// <param name="plugin">Plug-in.</param>
	/// <returns>Returns TRUE if the help has been shown, FALSE if the plug-in has no help.</returns>
	/// <remarks>Exceptions are passed on to the caller, which shows them.</remarks>
	internal static bool _ShowHelp(IPlugIn plugin)
	{
		if(_FindPage(_GetHelpPage(plugin)) is (string file, var anchor))
		{
			_Open(file, anchor);
			return true;
		}
		return plugin.ShowHelp();
	}


	/// <summary>Gets the help page of a plug-in.</summary>
	/// <param name="plugin">Plug-in.</param>
	/// <returns>Returns <see cref="PlugInAttribute.HelpPage"/>, NULL if the plug-in has none or it is no valid page name
	///          (<see cref="DbProviderDescriptor.IsHelpPage"/>).</returns>
	internal static string? _GetHelpPage(IPlugIn plugin)
	{
		string? rval = plugin.GetType().GetCustomAttribute<PlugInAttribute>(false)?.HelpPage;
		return (DbProviderDescriptor.IsHelpPage(rval) ? rval : null);
	}


	/// <summary>Gets the file of a page in the best available language.</summary>
	/// <param name="page">Page name without extension, optionally with an anchor (<c>plugins#csv</c>); NULL for none.</param>
	/// <param name="folder">Help folder with a subfolder per language.</param>
	/// <returns>Returns the full file name and the anchor, NULL if the page is NULL, no valid page name or does not exist in any of
	///          the languages.</returns>
	internal static (string File, string? Anchor)? _FindPage(string? page, string folder)
	{
		if(!DbProviderDescriptor.IsHelpPage(page)) { return null; }

		string[] parts = page!.Split('#');
		foreach(string? i in new string?[] { Locale.Current?.Key, Locale.Current?.BaseKey, _FALLBACK_LANGUAGE })
		{
			if(string.IsNullOrWhiteSpace(i)) { continue; }

			string file = Path.Combine(folder, i, parts[0] + ".html");
			if(File.Exists(file)) { return (file, ((parts.Length > 1) ? parts[1] : null)); }
		}
		return null;
	}


	/// <summary>Creates the redirect page that opens a page of the help at an anchor.</summary>
	/// <param name="file">Full file name of the page.</param>
	/// <param name="anchor">Anchor.</param>
	/// <param name="folder">Folder of the redirect page.</param>
	/// <returns>Returns the full file name of the redirect page.</returns>
	internal static string _WriteRedirect(string file, string anchor, string folder)
	{
		string url = WebUtility.HtmlEncode(new Uri(file).AbsoluteUri + "#" + anchor);
		string rval = Path.Combine(folder, _REDIRECT_FILE);

		File.WriteAllText(rval, "<!DOCTYPE html>\r\n<html>\r\n<head>\r\n\t<meta charset=\"utf-8\">\r\n" +
								$"\t<meta http-equiv=\"refresh\" content=\"0; url={url}\">\r\n</head>\r\n<body>\r\n" +
								$"\t<p><a href=\"{url}\">{WebUtility.HtmlEncode(Path.GetFileName(file))}</a></p>\r\n</body>\r\n</html>\r\n");
		return rval;
	}


	/// <summary>Opens the robbiblubber.org web site in the default browser.</summary>
	/// <param name="owner">Owner of the error message.</param>
	internal static void _VisitWebSite(IWin32Window owner)
	{
		try
		{
			Process.Start(new ProcessStartInfo(_WEB_SITE) { UseShellExecute = true })?.Dispose();
		}
		catch(Exception ex)
		{
			ThemedMessageBox.Show(owner, "rqoon:help.visitfailed".LookUp("The web site could not be opened.\n\n$ERROR", ("ERROR", ex.Message)),
								  "rqoon:help.caption".LookUp("Help"), MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets if a component has help.</summary>
	/// <param name="get">Function that reads <c>ProvidesHelp</c>.</param>
	/// <returns>Returns the value, FALSE if the function throws an exception.</returns>
	private static bool _ProvidesHelp(Func<bool> get)
	{
		try
		{
			return get();
		}
		catch(Exception) { return false; }
	}


	/// <summary>Shows the help of a provider or plug-in.</summary>
	/// <param name="owner">Window that requested the help; error messages are shown over it.</param>
	/// <param name="name">Name of the provider or plug-in.</param>
	/// <param name="show">Function that shows the help.</param>
	private static void _ShowHelpOn(IWin32Window owner, string name, Func<bool> show)
	{
		try
		{
			if(show()) { return; }
			ThemedMessageBox.Show(owner, "rqoon:plugins.nohelp".LookUp("\"$NAME\" has no help.", ("NAME", name)), "rqoon:help.caption".LookUp("Help"),
								  MessageBoxButtons.OK, MessageBoxIcon.Information);
		}
		catch(Exception ex)
		{
			ThemedMessageBox.Show(owner, "rqoon:plugins.helpfailed".LookUp("The help could not be shown: $MESSAGE", ("MESSAGE", ex.Message)),
								  "rqoon:help.caption".LookUp("Help"), MessageBoxButtons.OK, MessageBoxIcon.Error);
		}
	}


	/// <summary>Gets the file of a page in the help of rqoon, in the best available language.</summary>
	/// <param name="page">Page name without extension, optionally with an anchor; NULL for none.</param>
	/// <returns>Returns the full file name and the anchor, NULL if there is no such page.</returns>
	private static (string File, string? Anchor)? _FindPage(string? page)
	{
		return _FindPage(page, _Directory);
	}


	/// <summary>Opens a page of the help in the default browser.</summary>
	/// <param name="file">Full file name of the page.</param>
	/// <param name="anchor">Anchor, NULL for none.</param>
	/// <remarks>The shell drops the anchor of a file, so a page with an anchor is opened through a redirect page in the temporary
	///          folder (<see cref="_WriteRedirect"/>).</remarks>
	private static void _Open(string file, string? anchor)
	{
		string target = ((anchor is null) ? file : _WriteRedirect(file, anchor, Path.GetTempPath()));
		Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
	}
}
