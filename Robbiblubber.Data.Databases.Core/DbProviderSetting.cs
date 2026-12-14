namespace Robbiblubber.Data.Databases;

using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class describes a setting of a provider type or of options.</summary>
/// <remarks><para>Settings are the public read-write properties of a provider or of <see cref="DbOptions"/> that are saved, that
///          is, without <see cref="Ddn.IgnoreAttribute"/>. Their texts and editors come from <see cref="DbSettingAttribute"/>; texts
///          are looked up in the current locale on each access.</para>
///          <para>The settings of a provider type are <see cref="DbProviderDescriptor.Settings"/>, those of options are
///          <see cref="DbOptions.Settings"/>.</para>
///          <para>Whether a setting applies depends on its <see cref="DbSettingConditionAttribute"/>s (see
///          <see cref="IsApplicable(object)"/>); providers add their own rules with <see cref="IDbProvider.IsApplicable"/>.</para></remarks>
public sealed class DbProviderSetting
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Settings per provider type or options type.</summary>
	private static readonly ConcurrentDictionary<Type, IReadOnlyList<DbProviderSetting>> _Cache = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Attribute, NULL if the property has none.</summary>
	private readonly DbSettingAttribute? _Attribute;

	/// <summary>Settings of the same type, by name; set by <see cref="_Create"/>.</summary>
	private IReadOnlyDictionary<string, DbProviderSetting> _Siblings = new Dictionary<string, DbProviderSetting>();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="property">Property.</param>
	private DbProviderSetting(PropertyInfo property)
	{
		Property = property;
		IsSecret = (property.GetCustomAttribute<DbSecretAttribute>(true) is not null);
		_Attribute = property.GetCustomAttribute<DbSettingAttribute>(true);
		Conditions = property.GetCustomAttributes<DbSettingConditionAttribute>(true).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the settings of a provider type or an options type.</summary>
	/// <param name="t">Provider type or options type.</param>
	/// <returns>Returns the settings in the order they are shown.</returns>
	/// <exception cref="InvalidOperationException">Thrown when a condition refers to a setting that does not exist or when conditions
	///                                              form a cycle.</exception>
	internal static IReadOnlyList<DbProviderSetting> _GetAll(Type t)
	{
		return _Cache.GetOrAdd(t, _Create);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if a property is a setting of a type: the SSH settings only belong to provider types with
	///          <see cref="DbSshTunnelAttribute"/>.</summary>
	/// <param name="t">Provider type or options type.</param>
	/// <param name="property">Property.</param>
	/// <returns>Returns TRUE if the property is a setting of the type, otherwise returns FALSE.</returns>
	private static bool _HasSetting(Type t, PropertyInfo property)
	{
		if((property.DeclaringType != typeof(DbProviderBase)) || (!DbProviderBase._SshSettings.Contains(property.Name))) { return true; }
		return t.IsDefined(typeof(DbSshTunnelAttribute), true);
	}


	/// <summary>Creates the settings of a provider type or an options type.</summary>
	/// <param name="t">Provider type or options type.</param>
	/// <returns>Returns the settings in the order they are shown.</returns>
	/// <exception cref="InvalidOperationException">Thrown when a condition refers to a setting that does not exist or when conditions
	///                                              form a cycle.</exception>
	private static IReadOnlyList<DbProviderSetting> _Create(Type t)
	{
		DbProviderSetting[] rval = t.GetProperties(BindingFlags.Instance | BindingFlags.Public)
									.Where(m => (m.GetIndexParameters().Length == 0) && (m.GetMethod?.IsPublic ?? false) && (m.SetMethod?.IsPublic ?? false) &&
												(m.GetCustomAttribute<Ddn.IgnoreAttribute>() is null))
									.Where(m => _HasSetting(t, m))
									.Select(m => new DbProviderSetting(m))
									.OrderBy(m => m.Order)
									.ToArray();
		Dictionary<string, DbProviderSetting> siblings = rval.ToDictionary(m => m.Name, StringComparer.Ordinal);

		foreach(DbProviderSetting i in rval)
		{
			i._Siblings = siblings;
			foreach(DbSettingConditionAttribute j in i.Conditions)
			{
				if(!siblings.ContainsKey(j.Setting))
				{
					throw new InvalidOperationException($"The condition of setting {t.Name}.{i.Name} refers to the unknown setting {j.Setting}.");
				}
			}
		}
		foreach(DbProviderSetting i in rval) { _CheckCycle(t, i, []); }

		return rval;
	}


	/// <summary>Checks that the conditions of a setting do not form a cycle.</summary>
	/// <param name="t">Provider type or options type.</param>
	/// <param name="setting">Setting.</param>
	/// <param name="path">Names of the settings on the current path.</param>
	/// <exception cref="InvalidOperationException">Thrown when the conditions form a cycle.</exception>
	private static void _CheckCycle(Type t, DbProviderSetting setting, HashSet<string> path)
	{
		if(!path.Add(setting.Name)) { throw new InvalidOperationException($"The conditions of the settings of {t.Name} form a cycle at {setting.Name}."); }

		foreach(DbSettingConditionAttribute i in setting.Conditions) { _CheckCycle(t, setting._Siblings[i.Setting], path); }
		path.Remove(setting.Name);
	}



	/// <summary>Gets a value as a text that does not depend on the locale.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text.</returns>
	private static string _GetInvariantText(object value)
	{
		return value switch
		{
			bool b => (b ? "true" : "false"),
			IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
			_ => (value.ToString() ?? string.Empty)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the property.</summary>
	public PropertyInfo Property
	{
		get;
	}


	/// <summary>Gets the name of the setting, which is the property name.</summary>
	public string Name
	{
		get { return Property.Name; }
	}


	/// <summary>Gets the type of the setting.</summary>
	public Type Type
	{
		get { return Property.PropertyType; }
	}


	/// <summary>Gets the text in the current locale.</summary>
	public string Text
	{
		get { return ((_Attribute is null) ? Property.Name : _Attribute.Symbol.LookUp(_Attribute.Text)); }
	}


	/// <summary>Gets the description in the current locale, NULL if there is none.</summary>
	public string? Description
	{
		get { return ((_Attribute?.Description is null) ? null : (_Attribute.Symbol + ".description").LookUp(_Attribute.Description)); }
	}


	/// <summary>Gets the locale symbol of the group, NULL for the main group.</summary>
	public string? Group
	{
		get { return _Attribute?.Group; }
	}


	/// <summary>Gets the text of the group in the current locale, NULL for the main group.</summary>
	public string? GroupText
	{
		get { return ((_Attribute?.Group is null) ? null : _Attribute.Group.LookUp(_Attribute.GroupText ?? _Attribute.Group)); }
	}


	/// <summary>Gets the position.</summary>
	public int Order
	{
		get { return (_Attribute?.Order ?? DbSettingAttribute.DEFAULT_ORDER); }
	}


	/// <summary>Gets the editor.</summary>
	public DbSettingEditor Editor
	{
		get { return (_Attribute?.Editor ?? DbSettingEditor.DEFAULT); }
	}


	/// <summary>Gets the file filter, NULL for all files.</summary>
	public string? Filter
	{
		get { return _Attribute?.Filter; }
	}


	/// <summary>Gets the name of the method that returns the suggestions, NULL if the setting has none.</summary>
	/// <remarks>See <see cref="DbSettingAttribute.Choices"/> and <see cref="GetChoices"/>.</remarks>
	public string? Choices
	{
		get { return _Attribute?.Choices; }
	}


	/// <summary>Gets if the setting must not be empty.</summary>
	public bool IsRequired
	{
		get { return (_Attribute?.Required ?? false); }
	}


	/// <summary>Gets if the setting is not shown by the client.</summary>
	public bool IsHidden
	{
		get { return (_Attribute?.Hidden ?? false); }
	}


	/// <summary>Gets if the setting contains a secret.</summary>
	public bool IsSecret
	{
		get;
	}


	/// <summary>Gets if the setting goes into the connection string (see <see cref="DbSettingAttribute.Connection"/>).</summary>
	/// <remarks>TRUE for settings without <see cref="DbSettingAttribute"/>.</remarks>
	public bool IsConnectionSetting
	{
		get { return (_Attribute?.Connection ?? true); }
	}


	/// <summary>Gets the conditions of the setting.</summary>
	public IReadOnlyList<DbSettingConditionAttribute> Conditions
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the value of the setting.</summary>
	/// <param name="target">Provider or options.</param>
	/// <returns>Returns the value.</returns>
	public object? GetValue(object target)
	{
		ArgumentNullException.ThrowIfNull(target);
		return Property.GetValue(target);
	}


	/// <summary>Sets the value of the setting.</summary>
	/// <param name="target">Provider or options.</param>
	/// <param name="value">Value.</param>
	public void SetValue(object target, object? value)
	{
		ArgumentNullException.ThrowIfNull(target);
		Property.SetValue(target, value);
	}


	/// <summary>Gets if the value of the setting is empty.</summary>
	/// <param name="target">Provider or options.</param>
	/// <returns>Returns TRUE if the value is NULL, an empty or blank string or an empty list, otherwise returns FALSE.</returns>
	public bool IsEmpty(object target)
	{
		return DbSettingConditionAttribute.IsEmpty(GetValue(target));
	}


	/// <summary>Gets if the conditions of the setting are met.</summary>
	/// <param name="target">Provider or options.</param>
	/// <returns>Returns TRUE if all conditions are met and the settings they refer to apply themselves, otherwise returns FALSE.</returns>
	/// <remarks>Only evaluates <see cref="Conditions"/>; <see cref="IDbProvider.IsApplicable"/> also considers the rules of the
	///          provider, such as <see cref="IDbProvider.EnhancedConnectionString"/>.</remarks>
	public bool IsApplicable(object target)
	{
		ArgumentNullException.ThrowIfNull(target);
		return IsApplicable(m => _Siblings[m].GetValue(target));
	}


	/// <summary>Gets if the conditions of the setting are met by values that are not yet set, for example the inputs of a dialog.</summary>
	/// <param name="values">Function that returns the value of a setting by its name.</param>
	/// <returns>Returns TRUE if all conditions are met and the settings they refer to apply themselves, otherwise returns FALSE.</returns>
	public bool IsApplicable(Func<string, object?> values)
	{
		ArgumentNullException.ThrowIfNull(values);

		foreach(DbSettingConditionAttribute i in Conditions)
		{
			if(!_Siblings[i.Setting].IsApplicable(values)) { return false; }
			if(!i.IsMetBy(values(i.Setting))) { return false; }
		}
		return true;
	}


	/// <summary>Gets the value of the setting as texts that do not depend on the locale, for example for the command line of the
	///          shell (<c>--set name=text</c>): one text per element of an array, otherwise one text.</summary>
	/// <param name="target">Provider or options.</param>
	/// <returns>Returns the texts, empty if the value is NULL; Booleans are <c>true</c> or <c>false</c>, numbers are formatted
	///          with the invariant culture.</returns>
	public IReadOnlyList<string> GetInvariantTexts(object target)
	{
		object? value = GetValue(target);

		return value switch
		{
			null => [],
			string s => [s],
			IEnumerable e => e.Cast<object?>().Where(m => m is not null).Select(m => _GetInvariantText(m!)).ToList(),
			_ => [_GetInvariantText(value)]
		};
	}


	/// <summary>Gets the suggestions of the setting.</summary>
	/// <returns>Returns the values that the method named by <see cref="Choices"/> returns, without empty and duplicate values; an
	///          empty list if the setting has no such method or the method throws.</returns>
	public IReadOnlyList<string> GetChoices()
	{
		if(string.IsNullOrEmpty(Choices)) { return []; }

		try
		{
			MethodInfo? method = (Property.ReflectedType ?? Property.DeclaringType)?.GetMethod(Choices, BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy, Type.EmptyTypes);
			if((method?.Invoke(null, null)) is not IEnumerable<string> values) { return []; }
			return values.Where(m => (!string.IsNullOrWhiteSpace(m))).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
		}
		catch(Exception) { return []; }
	}


	/// <summary>Gets the text of an enumeration value in the current locale.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text.</returns>
	public string GetValueText(object value)
	{
		ArgumentNullException.ThrowIfNull(value);

		string name = (value.ToString() ?? string.Empty);
		return ((_Attribute is null) ? name : (_Attribute.Symbol + "." + name.ToLowerInvariant()).LookUp(name));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Name;
	}
}
