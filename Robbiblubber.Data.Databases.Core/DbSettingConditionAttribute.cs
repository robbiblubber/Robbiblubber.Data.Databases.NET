namespace Robbiblubber.Data.Databases;

using System.Collections;



/// <summary>This class implements an attribute that makes a setting depend on the value of another setting.</summary>
/// <remarks><para>A setting whose conditions are not met does not apply: the connection dialog hides it, it is not required, it is
///          not validated and it is not saved. Several conditions on one setting must all be met; several values in one condition
///          are alternatives.</para>
///          <para>A condition is only met if the setting it refers to applies itself, so conditions chain: a setting that depends on
///          a hidden switch is hidden as well.</para>
///          <para>Strings are compared without regard to case and to leading and trailing blanks.</para></remarks>
/// <example><code>
/// [DbSetting("sqlserver:setting.username", "Login", Order = 130)]
/// [DbSettingCondition(nameof(Authentication), SqlServerAuthentication.SQL_SERVER)]
/// public string Username { get; set; } = string.Empty;
///
/// [DbSetting("odbc:setting.driver", "Driver", Order = 110)]
/// [DbSettingCondition(nameof(DataSource), Mode = DbSettingConditionMode.EMPTY)]
/// public string Driver { get; set; } = string.Empty;
/// </code></example>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = true, Inherited = true)]
public sealed class DbSettingConditionAttribute: Attribute
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="setting">Name of the setting the condition refers to.</param>
	/// <param name="values">Values the setting is compared with.</param>
	public DbSettingConditionAttribute(string setting, params object[] values): base()
	{
		Setting = setting;
		Values = values;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if two values are equal.</summary>
	/// <param name="value">Value of the setting.</param>
	/// <param name="other">Value of the condition.</param>
	/// <returns>Returns TRUE if the values are equal, otherwise returns FALSE.</returns>
	private static bool _Equals(object? value, object? other)
	{
		if((value is string a) && (other is string b)) { return string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase); }
		return Equals(value, other);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the setting the condition refers to.</summary>
	public string Setting
	{
		get;
	}


	/// <summary>Gets the values the setting is compared with.</summary>
	public IReadOnlyList<object> Values
	{
		get;
	}


	/// <summary>Gets or sets how the value of the setting is compared.</summary>
	public DbSettingConditionMode Mode
	{
		get; set;
	} = DbSettingConditionMode.EQUALS;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a value is empty.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns TRUE if the value is NULL, an empty or blank string or an empty list, otherwise returns FALSE.</returns>
	public static bool IsEmpty(object? value)
	{
		return value switch
		{
			null => true,
			string s => string.IsNullOrWhiteSpace(s),
			IEnumerable e => (!e.Cast<object?>().Any(m => (m is not null) && (!((m is string s) && string.IsNullOrWhiteSpace(s))))),
			_ => false
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a value meets the condition.</summary>
	/// <param name="value">Value of the setting the condition refers to.</param>
	/// <returns>Returns TRUE if the value meets the condition, otherwise returns FALSE.</returns>
	public bool IsMetBy(object? value)
	{
		return Mode switch
		{
			DbSettingConditionMode.NOT_EQUALS => (!Values.Any(m => _Equals(value, m))),
			DbSettingConditionMode.EMPTY => IsEmpty(value),
			DbSettingConditionMode.NOT_EMPTY => (!IsEmpty(value)),
			_ => Values.Any(m => _Equals(value, m))
		};
	}
}
