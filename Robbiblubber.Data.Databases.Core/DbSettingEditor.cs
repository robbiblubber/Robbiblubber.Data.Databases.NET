namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines how a provider setting is edited.</summary>
/// <remarks>The client chooses the input by the type of the setting; this value refines it for strings.</remarks>
public enum DbSettingEditor: int
{
	/// <summary>The input depends on the type: a text box for strings and numbers, a check box for booleans, a list for
	///          enumerations and a multi-line text box with one entry per line for string arrays.</summary>
	DEFAULT = 0,

	/// <summary>A multi-line text box.</summary>
	MULTILINE = 1,

	/// <summary>A text box with a button to choose a file; the file need not exist.</summary>
	FILE = 2,

	/// <summary>A text box with a button to choose a directory.</summary>
	DIRECTORY = 3,

	/// <summary>A text box with a list of suggestions; the suggestions come from the method named by
	///          <see cref="DbSettingAttribute.Choices"/>. Values that are not in the list can be typed.</summary>
	CHOICE = 4,

	/// <summary>A multi-line text box for a complete connection string, with a switch above it between the single settings and the
	///          connection string. In the mode of the single settings the value is empty; in the mode of the connection string the
	///          settings of the connection (<see cref="DbProviderSetting.IsConnectionSetting"/>) are hidden.</summary>
	CONNECTION_STRING = 5
}
