namespace Robbiblubber.Data.Databases.PlugIns;

using Robbiblubber.Localization;



/// <summary>This class represents a menu that a plug-in has defined (see <see cref="PlugInHost.MenuDefinitions"/>).</summary>
public sealed class PlugInMenuDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="path">Normalized path of the menu.</param>
	/// <param name="text">Menu text, with <c>&amp;</c> before the mnemonic.</param>
	/// <param name="symbol">Localization symbol of the menu text, NULL for none.</param>
	/// <param name="entry">Entry of the plug-in, NULL if it is not known.</param>
	internal PlugInMenuDefinition(string path, string text, string? symbol, PlugInEntry? entry)
	{
		Path = path;
		DefaultText = text;
		Symbol = symbol;
		Entry = entry;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of the menu (see <see cref="PlugInMenuPaths"/>).</summary>
	public string Path
	{
		get;
	}


	/// <summary>Gets the menu text given by the plug-in.</summary>
	public string DefaultText
	{
		get;
	}


	/// <summary>Gets the localization symbol of the menu text, NULL to use <see cref="DefaultText"/>.</summary>
	public string? Symbol
	{
		get;
	}


	/// <summary>Gets the menu text in the current language, with <c>&amp;</c> before the mnemonic.</summary>
	public string Text
	{
		get { return ((Symbol is null) ? DefaultText : Symbol.LookUp(DefaultText)); }
	}


	/// <summary>Gets the entry of the plug-in that has defined the menu, NULL if it is not known.</summary>
	public PlugInEntry? Entry
	{
		get;
	}
}
