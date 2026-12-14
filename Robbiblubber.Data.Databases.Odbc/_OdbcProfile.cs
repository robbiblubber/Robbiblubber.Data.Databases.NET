namespace Robbiblubber.Data.Databases.Odbc;

using System.Data;
using System.Data.Common;
using System.Data.Odbc;

using Robbiblubber.Spellbook;



/// <summary>This class holds what the driver reports about the database of an ODBC connection.</summary>
/// <remarks><para>Profiles are kept per connection (<see cref="IDbProvider.Id"/>), in memory and in the file
///          <see cref="_FileName"/> next to the options file, so the language of a connection is known before it is opened. Clones
///          of a connection share its identifier and so its profile.</para>
///          <para>Profiles are immutable; a changed profile replaces the old one.</para></remarks>
internal sealed class _OdbcProfile
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the profile file.</summary>
	private const string _FILE_NAME = "odbc.profiles";

	/// <summary>Separator of the data types in the file.</summary>
	private const char _TYPE_SEPARATOR = '|';



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock.</summary>
	private static readonly object _Lock = new();

	/// <summary>Profiles by connection identifier, NULL until the file has been read.</summary>
	private static Dictionary<string, _OdbcProfile>? _Profiles = null;

	/// <summary>Connection strings the profiles have been read with in this process, by connection identifier.</summary>
	private static readonly Dictionary<string, string> _ReadWith = new(StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static members                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Empty profile: ANSI quotes, no data types.</summary>
	internal static readonly _OdbcProfile _Empty = new(null, null, null, "\"", "\"", []);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="dbmsName">Name of the DBMS.</param>
	/// <param name="dbmsVersion">Version of the DBMS.</param>
	/// <param name="driverName">File name of the driver.</param>
	/// <param name="quotePrefix">Opening identifier quote.</param>
	/// <param name="quoteSuffix">Closing identifier quote.</param>
	/// <param name="dataTypes">Data types.</param>
	/// <param name="dialect">Key of the provider that has been recognized, an empty string if none has been recognized, NULL if
	///                       recognition has not run yet.</param>
	/// <param name="product">Product and version that have been recognized, NULL if not known.</param>
	internal _OdbcProfile(string? dbmsName, string? dbmsVersion, string? driverName, string quotePrefix, string quoteSuffix, IReadOnlyList<string> dataTypes,
						  string? dialect = null, string? product = null)
	{
		_Dialect = dialect;
		_Product = product;
		_DbmsName = dbmsName;
		_DbmsVersion = dbmsVersion;
		_DriverName = driverName;
		_QuotePrefix = quotePrefix;
		_QuoteSuffix = quoteSuffix;
		_DataTypes = dataTypes;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the full path of the profile file, NULL for the default next to the options file.</summary>
	/// <remarks>Tests set their own file.</remarks>
	internal static string? _FileName
	{
		get; set;
	} = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of the profile file.</summary>
	/// <returns>Returns the path.</returns>
	private static string _GetPath()
	{
		return (_FileName ?? Path.Combine(Path.GetDirectoryName(Path.GetFullPath(DbOptionsStore.FileName)) ?? string.Empty, _FILE_NAME));
	}


	/// <summary>Gets the element name for a connection identifier.</summary>
	/// <param name="id">Connection identifier.</param>
	/// <returns>Returns the element name.</returns>
	private static string _GetElementName(string id)
	{
		return "c" + new string(id.Where(char.IsAsciiLetterOrDigit).ToArray());
	}


	/// <summary>Gets the profiles, reads the file on first access.</summary>
	/// <returns>Returns the profiles.</returns>
	/// <remarks>Must be called inside the lock.</remarks>
	private static Dictionary<string, _OdbcProfile> _GetProfiles()
	{
		if(_Profiles is not null) { return _Profiles; }

		_Profiles = new(StringComparer.Ordinal);
		try
		{
			string path = _GetPath();
			if(!File.Exists(path)) { return _Profiles; }

			foreach(DdnElement i in Ddn.Open(path))
			{
				string? id = i.Get<string?>("id", null);
				if(string.IsNullOrEmpty(id)) { continue; }

				_Profiles[id] = new(i.Get<string?>("dbms", null), i.Get<string?>("version", null), i.Get<string?>("driver", null),
									i.Get("quoteprefix", "\""), i.Get("quotesuffix", "\""),
									i.Get("types", string.Empty).Split(_TYPE_SEPARATOR, StringSplitOptions.RemoveEmptyEntries),
									i.Get<string?>("dialect", null), i.Get<string?>("product", null));
			}
		}
		catch(Exception ex) { ErrorLog.Write(ex, "ODBC profiles: reading"); }

		return _Profiles;
	}


	/// <summary>Writes the profiles to the file.</summary>
	/// <remarks>Must be called inside the lock. Errors are written to the log; the profiles are read again with the next connection.</remarks>
	private static void _Write()
	{
		try
		{
			DdnElement doc = Ddn.Create();
			foreach(KeyValuePair<string, _OdbcProfile> i in _GetProfiles())
			{
				DdnElement e = doc.Element(_GetElementName(i.Key));
				e.Set("id", i.Key);
				if(i.Value._DbmsName is not null) { e.Set("dbms", i.Value._DbmsName); }
				if(i.Value._DbmsVersion is not null) { e.Set("version", i.Value._DbmsVersion); }
				if(i.Value._DriverName is not null) { e.Set("driver", i.Value._DriverName); }
				e.Set("quoteprefix", i.Value._QuotePrefix);
				e.Set("quotesuffix", i.Value._QuoteSuffix);
				e.Set("types", string.Join(_TYPE_SEPARATOR, i.Value._DataTypes));
				if(i.Value._Dialect is not null) { e.Set("dialect", i.Value._Dialect); }
				if(i.Value._Product is not null) { e.Set("product", i.Value._Product); }
			}

			string path = _GetPath();
			string? dir = Path.GetDirectoryName(path);
			if(!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); }
			doc.Save(path);
		}
		catch(Exception ex) { ErrorLog.Write(ex, "ODBC profiles: writing"); }
	}


	/// <summary>Reads a value of the first row of a schema collection.</summary>
	/// <param name="table">Schema collection.</param>
	/// <param name="column">Column.</param>
	/// <returns>Returns the value as text, NULL if the collection has no such value.</returns>
	private static string? _GetValue(DataTable table, string column)
	{
		if((table.Rows.Count == 0) || (!table.Columns.Contains(column))) { return null; }

		object value = table.Rows[0][column];
		return ((value is DBNull) ? null : Convert.ToString(value)?.Trim());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the profile of a connection.</summary>
	/// <param name="id">Connection identifier.</param>
	/// <returns>Returns the profile, <see cref="_Empty"/> if the connection has none.</returns>
	internal static _OdbcProfile _Get(string id)
	{
		lock(_Lock)
		{
			return _GetProfiles().GetValueOrDefault(id, _Empty);
		}
	}


	/// <summary>Gets if the profile of a connection has been read in this process with a connection string.</summary>
	/// <param name="id">Connection identifier.</param>
	/// <param name="connectionString">Connection string.</param>
	/// <returns>Returns TRUE if the profile is current, otherwise returns FALSE.</returns>
	internal static bool _IsCurrent(string id, string connectionString)
	{
		lock(_Lock)
		{
			return (_ReadWith.TryGetValue(id, out string? cs) && (cs == connectionString));
		}
	}


	/// <summary>Sets the profile of a connection; the file is written if the profile has changed.</summary>
	/// <param name="id">Connection identifier.</param>
	/// <param name="connectionString">Connection string the profile has been read with.</param>
	/// <param name="profile">Profile.</param>
	internal static void _Set(string id, string connectionString, _OdbcProfile profile)
	{
		lock(_Lock)
		{
			_ReadWith[id] = connectionString;

			Dictionary<string, _OdbcProfile> profiles = _GetProfiles();
			if(profiles.TryGetValue(id, out _OdbcProfile? old) && old._Equals(profile)) { return; }

			profiles[id] = profile;
			_Write();
		}
	}


	/// <summary>Sets the recognized dialect of a connection; the file is written if it has changed.</summary>
	/// <param name="id">Connection identifier.</param>
	/// <param name="dialect">Provider key, an empty string if no provider has been recognized.</param>
	/// <param name="product">Product and version, NULL if not known.</param>
	internal static void _SetDialect(string id, string dialect, string? product)
	{
		lock(_Lock)
		{
			Dictionary<string, _OdbcProfile> profiles = _GetProfiles();
			_OdbcProfile old = profiles.GetValueOrDefault(id, _Empty);
			if((old._Dialect == dialect) && (old._Product == product)) { return; }

			profiles[id] = old._WithDialect(dialect, product);
			_Write();
		}
	}


	/// <summary>Forgets the profiles in memory, so they are read from the file again.</summary>
	/// <remarks>For tests.</remarks>
	internal static void _Reset()
	{
		lock(_Lock)
		{
			_Profiles = null;
			_ReadWith.Clear();
		}
	}


	/// <summary>Reads the profile of an open connection.</summary>
	/// <remarks>The method calls the driver synchronously. Values the driver cannot report are left out.</remarks>
	/// <param name="connection">Open connection.</param>
	/// <returns>Returns the profile.</returns>
	internal static _OdbcProfile _Read(OdbcConnection connection)
	{
		string? dbms = null, version = null, driver = null;
		string prefix = "\"", suffix = "\"";
		List<string> types = [];

		try
		{
			DataTable info = connection.GetSchema(DbMetaDataCollectionNames.DataSourceInformation);
			dbms = _GetValue(info, DbMetaDataColumnNames.DataSourceProductName);
			version = _GetValue(info, DbMetaDataColumnNames.DataSourceProductVersion);
		}
		catch(Exception) {}

		try
		{
			driver = connection.Driver;
		}
		catch(Exception) {}

		try
		{
			string quoted = new OdbcCommandBuilder().QuoteIdentifier("x", connection);
			int n = quoted.IndexOf('x');
			if((n >= 0) && (quoted.Trim() != "x"))
			{
				prefix = quoted[..n];
				suffix = quoted[(n + 1)..];
			}
		}
		catch(Exception) {}

		try
		{
			DataTable table = connection.GetSchema(DbMetaDataCollectionNames.DataTypes);
			if(table.Columns.Contains(DbMetaDataColumnNames.TypeName))
			{
				foreach(DataRow i in table.Rows)
				{
					if((i[DbMetaDataColumnNames.TypeName] is string name) && (name.Trim().Length > 0) && (name.IndexOf(_TYPE_SEPARATOR) < 0)) { types.Add(name.Trim()); }
				}
			}
		}
		catch(Exception) {}

		return new(dbms, version, driver, prefix, suffix, types.Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of this profile with another dialect.</summary>
	/// <param name="dialect">Provider key, an empty string for none, NULL if recognition has not run.</param>
	/// <param name="product">Product and version, NULL if not known.</param>
	/// <returns>Returns the new profile.</returns>
	internal _OdbcProfile _WithDialect(string? dialect, string? product)
	{
		return new(_DbmsName, _DbmsVersion, _DriverName, _QuotePrefix, _QuoteSuffix, _DataTypes, dialect, product);
	}


	/// <summary>Compares this profile with another one.</summary>
	/// <param name="other">Other profile.</param>
	/// <returns>Returns TRUE if all values are equal, otherwise returns FALSE.</returns>
	private bool _Equals(_OdbcProfile other)
	{
		return ((_DbmsName == other._DbmsName) && (_DbmsVersion == other._DbmsVersion) && (_DriverName == other._DriverName) &&
				(_QuotePrefix == other._QuotePrefix) && (_QuoteSuffix == other._QuoteSuffix) && _DataTypes.SequenceEqual(other._DataTypes) &&
				(_Dialect == other._Dialect) && (_Product == other._Product));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the DBMS, NULL if it is unknown.</summary>
	internal string? _DbmsName
	{
		get;
	}


	/// <summary>Gets the version of the DBMS, NULL if it is unknown.</summary>
	internal string? _DbmsVersion
	{
		get;
	}


	/// <summary>Gets the file name of the driver, NULL if it is unknown.</summary>
	internal string? _DriverName
	{
		get;
	}


	/// <summary>Gets the opening identifier quote.</summary>
	internal string _QuotePrefix
	{
		get;
	}


	/// <summary>Gets the closing identifier quote.</summary>
	internal string _QuoteSuffix
	{
		get;
	}


	/// <summary>Gets the data types.</summary>
	internal IReadOnlyList<string> _DataTypes
	{
		get;
	}


	/// <summary>Gets the key of the provider that has been recognized, an empty string if none has been recognized, NULL if
	///          recognition has not run yet.</summary>
	internal string? _Dialect
	{
		get;
	}


	/// <summary>Gets the product and version that have been recognized, NULL if not known.</summary>
	internal string? _Product
	{
		get;
	}
}
