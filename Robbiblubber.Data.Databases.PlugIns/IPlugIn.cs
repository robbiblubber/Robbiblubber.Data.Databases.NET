namespace Robbiblubber.Data.Databases.PlugIns;

using System.Diagnostics;
using System.Reflection;



/// <summary>Plug-ins implement this interface.</summary>
/// <remarks><para>A plug-in class is marked with <see cref="PlugInAttribute"/> and has a public parameterless constructor.
///          <see cref="PlugInManager"/> creates it once when the application starts and calls <see cref="Initialize"/>; there
///          the plug-in registers what it offers, for example client commands (<see cref="IPlugInHost.AddClientCommand"/>).</para>
///          <para>A plug-in that also implements <see cref="IDisposable"/> is disposed when the application ends.</para>
///          <para>Plug-ins are loaded in rqoon and in the shell (rqsh); <see cref="IPlugInHost.ApplicationName"/> tells which.
///          Exceptions thrown by <see cref="Initialize"/> mark the plug-in as failed; they do not stop the application.</para>
///          <para>"Show Help" in Tools &gt; Plug-Ins and the entry of the plug-in in Help &gt; Help On (if <see cref="ProvidesHelp"/> is
///          TRUE) call <see cref="ShowHelp"/>.</para></remarks>
/// <example><code>
/// [PlugIn("GUID Tools", "robbiblubber.org")]
/// public sealed class GuidPlugIn: IPlugIn
/// {
///     public void Initialize(IPlugInHost host)
///     {
///         host.AddClientCommand(prefix => new GuidCommand(prefix));
///     }
/// }
/// </code></example>
public interface IPlugIn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the plug-in has help; then rqoon lists it in Help &gt; Help On.</summary>
	/// <remarks>The default implementation returns TRUE if the plug-in has a help page (<see cref="PlugInAttribute.HelpUrl"/>);
	///          plug-ins that implement <see cref="ShowHelp"/> to show their own help return TRUE.</remarks>
	public bool ProvidesHelp
	{
		get { return (PlugInManager._GetHelpUrl(GetType().GetCustomAttribute<PlugInAttribute>(false)?.HelpUrl) is not null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Initializes the plug-in.</summary>
	/// <param name="host">Host application.</param>
	public void Initialize(IPlugInHost host);


	/// <summary>Shows the help of the plug-in.</summary>
	/// <returns>Returns TRUE if the help has been shown, FALSE if the plug-in has no help.</returns>
	/// <remarks>The application calls this method when the user chooses "Show Help" for the plug-in in Tools &gt; Plug-Ins or its
	///          entry in Help &gt; Help On (<see cref="ProvidesHelp"/>). The default implementation opens the page of
	///          <see cref="PlugInAttribute.HelpUrl"/> in the browser and returns FALSE if the plug-in has none; plug-ins implement the
	///          method to show their own help, for example a window or a file, and then also <see cref="ProvidesHelp"/>. Exceptions are
	///          shown to the user.</remarks>
	public bool ShowHelp()
	{
		Uri? url = PlugInManager._GetHelpUrl(GetType().GetCustomAttribute<PlugInAttribute>(false)?.HelpUrl);
		if(url is null) { return false; }

		Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true })?.Dispose();
		return true;
	}
}
