namespace Robbiblubber.Data.Databases.PlugIns.GuidSupport;

using Robbiblubber.Localization;



/// <summary>This class implements the plug-in GUID Support: it creates GUIDs and unique strings.</summary>
/// <remarks><para>Tools &gt; GUID &gt; Insert (Ctrl+Shift+G) inserts a new GUID at the cursor of the SQL editor, Copy (Ctrl+Alt+G)
///          copies one to the clipboard. Tools &gt; Unique String &gt; Insert (Ctrl+Shift+U) and Copy (Ctrl+Alt+U) do the same
///          with a unique string, Create... opens a window that creates unique strings of a chosen length; the length applies to
///          Insert and Copy, too, and is saved. The client command <c>/guid [count]</c> writes new GUIDs, also in the shell.</para>
///          <para>GUIDs are written in lower case with hyphens (<c>D</c> format); unique strings are random and alphanumeric
///          (<see cref="Spellbook.StringOp.Unique"/>), 24 characters long by default.</para>
///          <para>The window is in the extension of the plug-in for rqoon (<c>Robbiblubber.Data.Databases.PlugIns.GuidSupport.Controls</c>);
///          without it, Create... is not shown.</para></remarks>
[PlugIn("GUID Support", "robbiblubber.org", Description = "Creates GUIDs and unique strings: Tools > GUID, Tools > Unique String and the client command /guid.",
			HelpPage = "plugins#guid")]
public sealed class GuidSupportPlugIn: IPlugIn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the settings, NULL before the plug-in has been initialized.</summary>
	internal _GuidSupportSettings? _Settings
	{
		get; private set;
	}


	/// <summary>Gets or sets the action that opens the window of Tools &gt; Unique String &gt; Create..., NULL if there is no
	///          window (the extension of rqoon sets it).</summary>
	internal Action<IPlugInContext>? _CreateWindow
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new GUID.</summary>
	/// <returns>Returns the GUID in <c>D</c> format.</returns>
	internal static string _NewGuid()
	{
		return Guid.NewGuid().ToString("D");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if text can be inserted into the editor.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns TRUE if a script tab is selected and its editor can be changed, otherwise FALSE.</returns>
	private static bool _CanInsert(IPlugInContext context)
	{
		return ((context.Editor is not null) && (!context.Editor.IsReadOnly));
	}


	/// <summary>Copies a text to the clipboard and shows a message.</summary>
	/// <param name="context">Context.</param>
	/// <param name="text">Text.</param>
	/// <param name="message">Message.</param>
	private static void _Copy(IPlugInContext context, string text, string message)
	{
		context.SetClipboardText(text);
		context.ShowMessage(message);
	}


	/// <summary>Creates the commands of the submenu Unique String.</summary>
	/// <param name="settings">Settings.</param>
	/// <returns>Returns the commands.</returns>
	private PlugInCommand[] _UniqueStringCommands(_GuidSupportSettings settings)
	{
		return
		[
			new PlugInCommand("&Insert", m => m.Editor!.Insert(settings._NewUniqueString()))
			{
				Symbol = "dbguid:menu.unique.insert",
				Shortcut = "Ctrl+Shift+U",
				Enabled = _CanInsert
			},
			new PlugInCommand("&Copy", m => _Copy(m, settings._NewUniqueString(), "dbguid:message.uniquecopied".LookUp("A unique string has been copied to the clipboard.")))
			{
				Symbol = "dbguid:menu.unique.copy",
				Shortcut = "Ctrl+Alt+U"
			},
			new PlugInCommand("C&reate…", m => _CreateWindow?.Invoke(m))
			{
				Symbol = "dbguid:menu.unique.create",
				Visible = (m => _CreateWindow is not null)
			}
		];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IPlugIn                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Initialize(IPlugInHost host)
	{
		ArgumentNullException.ThrowIfNull(host);

		_GuidSupportSettings settings = new(host.ConfigurationDirectory);
		_Settings = settings;

		host.AddClientCommand(prefix => new GuidCommand(prefix));

		host.AddMenuCommand(PlugInMenu.TOOLS, new PlugInCommand("&GUID",
			new PlugInCommand("&Insert", m => m.Editor!.Insert(_NewGuid()))
			{
				Symbol = "dbguid:menu.guid.insert",
				Shortcut = "Ctrl+Shift+G",
				Enabled = _CanInsert
			},
			new PlugInCommand("&Copy", m => _Copy(m, _NewGuid(), "dbguid:message.copied".LookUp("A new GUID has been copied to the clipboard.")))
			{
				Symbol = "dbguid:menu.guid.copy",
				Shortcut = "Ctrl+Alt+G"
			})
		{
			Symbol = "dbguid:menu.guid"
		});

		host.AddMenuCommand(PlugInMenu.TOOLS, new PlugInCommand("&Unique String", _UniqueStringCommands(settings)) { Symbol = "dbguid:menu.unique" });
	}
}
