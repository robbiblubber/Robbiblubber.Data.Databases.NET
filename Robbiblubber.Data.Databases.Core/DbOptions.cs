namespace Robbiblubber.Data.Databases;

using System.Reflection;

using Robbiblubber.Spellbook;



/// <summary>This class is the base class of the options of a provider type or a plug-in: values that apply to all connections and
///          are set in the settings of the client.</summary>
/// <remarks><para>Options are the public read-write properties of a derived class that are saved, that is, without
///          <see cref="Ddn.IgnoreAttribute"/>, in the same way as the settings of a provider: <see cref="DbSettingAttribute"/> gives
///          them texts, descriptions, groups and a position (see <see cref="Settings"/>).</para>
///          <para>Provider types offer options with <see cref="DbProviderDescriptor.Options"/>, plug-ins add them to the plug-in
///          host. The options are saved in <see cref="DbOptionsStore"/>, which rqoon and the shell share, and are loaded when they
///          are used first. rqoon shows them on a tab of its settings window; the tab of a provider type is shown only in windows
///          of a connection of that type.</para>
///          <para>Interpreters and providers read options while statements are executed, possibly in other threads; the
///          properties should be simple values.</para></remarks>
/// <example><code>
/// public sealed class PostgreSqlOptions: DbOptions
/// {
///     [DbSetting("postgresql:option.analyze", "Explain with ANALYZE", Order = 100)]
///     public bool ExplainAnalyze { get; set; } = false;
/// }
/// </code></example>
public abstract class DbOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Settings, NULL if they have not been read yet.</summary>
	private IReadOnlyList<DbProviderSetting>? _Settings = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the element name of a setting.</summary>
	/// <param name="setting">Setting.</param>
	/// <returns>Returns the element name.</returns>
	private static string _GetElementName(DbProviderSetting setting)
	{
		return (setting.Property.GetCustomAttribute<Ddn.SerializeAttribute>()?.Name ?? setting.Name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of the options, for example the title of the tab in the settings window; NULL for the name of the
	///          provider type or the plug-in.</summary>
	/// <remarks>The default implementation returns NULL.</remarks>
	public virtual string? Text
	{
		get { return null; }
	}


	/// <summary>Gets the settings in the order they are shown.</summary>
	public IReadOnlyList<DbProviderSetting> Settings
	{
		get { return (_Settings ??= DbProviderSetting._GetAll(GetType())); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the options.</summary>
	/// <param name="source">Source element.</param>
	/// <remarks>Options that are missing in the source or cannot be read keep their current values (the error is written to the error
	///          log); a NULL value is taken over only for options of reference types and nullable value types.</remarks>
	public virtual void Load(DdnElement source)
	{
		ArgumentNullException.ThrowIfNull(source);

		foreach(DbProviderSetting i in Settings)
		{
			DdnElement e = source[_GetElementName(i)];
			if(!e.Exists) { continue; }

			try
			{
				object? value = e.Get(i.Type);
				if((value is null) && i.Type.IsValueType && (Nullable.GetUnderlyingType(i.Type) is null)) { continue; }

				i.SetValue(this, value);
			}
			catch(Exception ex) when (ex is Ddn.SerializeException or ArgumentException or FormatException or InvalidCastException)
			{
				ErrorLog.Write(ex, "options: " + GetType().FullName + "." + i.Name);
			}
		}
	}


	/// <summary>Saves the options.</summary>
	/// <param name="target">Target element.</param>
	public virtual void Save(DdnElement target)
	{
		ArgumentNullException.ThrowIfNull(target);

		foreach(DbProviderSetting i in Settings) { Ddn.Serialize(i.GetValue(this), target.Element(_GetElementName(i))); }
	}
}
