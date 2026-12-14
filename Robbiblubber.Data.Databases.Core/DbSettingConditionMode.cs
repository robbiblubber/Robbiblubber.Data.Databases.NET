namespace Robbiblubber.Data.Databases;



/// <summary>This enumeration defines how a <see cref="DbSettingConditionAttribute"/> compares the value of the setting it refers to.</summary>
public enum DbSettingConditionMode: int
{
	/// <summary>The value equals one of the values of the condition.</summary>
	EQUALS = 0,

	/// <summary>The value equals none of the values of the condition.</summary>
	NOT_EQUALS = 1,

	/// <summary>The value is NULL, an empty or blank string or an empty list.</summary>
	EMPTY = 2,

	/// <summary>The value is not NULL, not an empty or blank string and not an empty list.</summary>
	NOT_EMPTY = 3
}
