namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Spellbook;



/// <summary>This class implements options for the unit tests.</summary>
public sealed class TestOptions: DbOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets a required text.</summary>
	[DbSetting("unittest:option.label", "Label", Order = 100, Required = true, Description = "A text that must not be empty.")]
	public string Label
	{
		get; set;
	} = "default";


	/// <summary>Gets or sets a Boolean value.</summary>
	[DbSetting("unittest:option.enabled", "Enabled", Order = 110)]
	public bool Enabled
	{
		get; set;
	} = true;


	/// <summary>Gets or sets a number.</summary>
	[DbSetting("unittest:option.limit", "Limit", Order = 200, Group = "unittest:group.more", GroupText = "More")]
	public int Limit
	{
		get; set;
	} = 10;


	/// <summary>Gets or sets an enumeration value.</summary>
	[DbSetting("unittest:option.mode", "Mode", Order = 210, Group = "unittest:group.more", GroupText = "More")]
	public DbHistoryMode Mode
	{
		get; set;
	} = DbHistoryMode.PLAIN;


	/// <summary>Gets or sets a value that is not saved.</summary>
	[Ddn.Ignore]
	public string Transient
	{
		get; set;
	} = string.Empty;
}
