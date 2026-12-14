namespace Robbiblubber.Data.Databases.PlugIns.GuidSupport.Controls;

using System.Runtime.Versioning;



/// <summary>This class extends the plug-in GUID Support in rqoon with the window of Tools &gt; Unique String &gt;
///          Create... (<see cref="_UniqueStringWindow"/>).</summary>
[SupportedOSPlatform("windows")]
[PlugInExtension(typeof(GuidSupportPlugIn))]
public sealed class GuidSupportExtension: IPlugInExtension
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IPlugInExtension                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Initialize(IPlugIn plugIn, IPlugInHost host)
	{
		ArgumentNullException.ThrowIfNull(plugIn);

		GuidSupportPlugIn plugin = (GuidSupportPlugIn) plugIn;
		plugin._CreateWindow = m => _UniqueStringWindow._Show(plugin._Settings!, m);
	}
}
