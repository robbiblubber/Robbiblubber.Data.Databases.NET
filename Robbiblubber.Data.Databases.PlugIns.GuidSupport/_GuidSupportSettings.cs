namespace Robbiblubber.Data.Databases.PlugIns.GuidSupport;

using Robbiblubber.Spellbook;



/// <summary>This class keeps the settings of the plug-in GUID Support: the length of unique strings.</summary>
/// <remarks>The settings are kept in <c>guidsupport.settings</c> in the configuration directory of the plug-in host.</remarks>
internal sealed class _GuidSupportSettings
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>File name of the settings.</summary>
	internal const string _FILE_NAME = "guidsupport.settings";

	/// <summary>Default length of unique strings.</summary>
	internal const int _DEFAULT_LENGTH = 24;

	/// <summary>Minimum length of unique strings.</summary>
	internal const int _MIN_LENGTH = 1;

	/// <summary>Maximum length of unique strings.</summary>
	internal const int _MAX_LENGTH = 256;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Length of unique strings.</summary>
	private int _LengthValue = _DEFAULT_LENGTH;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class and reads the settings.</summary>
	/// <param name="directory">Configuration directory.</param>
	internal _GuidSupportSettings(string directory)
	{
		_FileName = Path.Combine(directory, _FILE_NAME);
		try
		{
			if(File.Exists(_FileName)) { _Length = Ddn.Open(_FileName, true).Get("length", _DEFAULT_LENGTH); }
		}
		catch(Exception) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the file name of the settings.</summary>
	internal string _FileName
	{
		get;
	}


	/// <summary>Gets or sets the length of unique strings.</summary>
	/// <remarks>The value is limited to <see cref="_MIN_LENGTH"/> and <see cref="_MAX_LENGTH"/>.</remarks>
	internal int _Length
	{
		get { return _LengthValue; }
		set { _LengthValue = Math.Clamp(value, _MIN_LENGTH, _MAX_LENGTH); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new unique string with the length of the settings.</summary>
	/// <returns>Returns the string.</returns>
	internal string _NewUniqueString()
	{
		return StringOp.Unique(_Length);
	}


	/// <summary>Saves the settings; errors are ignored.</summary>
	internal void _Save()
	{
		try
		{
			string? dir = Path.GetDirectoryName(_FileName);
			if(!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); }

			DdnElement ddn = Ddn.Create();
			ddn.Set("length", _Length);
			ddn.Save(_FileName);
		}
		catch(Exception) {}
	}
}
