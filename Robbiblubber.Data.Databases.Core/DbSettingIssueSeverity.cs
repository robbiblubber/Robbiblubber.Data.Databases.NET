namespace Robbiblubber.Data.Databases;



/// <summary>This enumeration defines the severity of a <see cref="DbSettingIssue"/>.</summary>
public enum DbSettingIssueSeverity: int
{
	/// <summary>The settings cannot be used; the connection dialog does not accept them and the provider does not open.</summary>
	ERROR = 0,

	/// <summary>The settings can be used, but probably do not do what was meant.</summary>
	WARNING = 1
}
