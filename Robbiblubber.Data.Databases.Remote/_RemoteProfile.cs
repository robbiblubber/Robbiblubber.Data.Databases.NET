namespace Robbiblubber.Data.Databases.Remote;

using System.Data;

using Robbiblubber.Data.Remote;
using Robbiblubber.Data.Remote.Client;
using Robbiblubber.Spellbook;



/// <summary>This class holds what the host reports about the database of a remote connection.</summary>
/// <remarks><para>Profiles are kept per connection (<see cref="IDbProvider.Id"/>), in memory and in the file
///          <see cref="_FileName"/> next to the options file, so the language of a connection is known before it is opened. Clones
///          of a connection share its identifier and so its profile.</para>
///          <para>Profiles are immutable; a changed profile replaces the old one.</para></remarks>
internal sealed class _RemoteProfile
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the profile file.</summary>
	private const string _FILE_NAME = "remote.profiles";

	/// <summary>Separator of the data types in the file.</summary>
	private const char _TYPE_SEPARATOR = '|';



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock.</summary>
	private static readonly object _Lock = new();

	/// <summary>Profiles by connection identifier, NULL until the file has been read.</summary>
	private static Dictionary<string, _RemoteProfile>? _Profiles = null;

	/// <summary>Connection strings the profiles have been read with in this process, by connection identifier.</summary>
	private static readonly Dictionary<string, string> _ReadWith = new(StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static members                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Empty profile: ANSI quotes, no data types.</summary>
	internal static readonly _RemoteProfile _Empty = new(null, null, null, "\"", "\"", []);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="dbmsName">Name of the DBMS.</param>
	/// <param name="dbmsVersion">Version of the DBMS.</param>
	/// <param name="driverName">Name of the driver, for JDBC the subprotocol.</param>
	/// <param name="quotePrefix">Opening identifier quote.</param>
	/// <param name="quoteSuffix">Closing identifier quote.</param>
	/// <param name="dataTypes">Data types.</param>
	/// <param name="dialect">Key of the provider that has been recognized, an empty string if none has been recognized, NULL if
	///                       recognition has not run yet.</param>
	/// <param name="product">Product and version that have been recognized, NULL if not known.</param>
	internal _RemoteProfile(string? dbmsName, string? dbmsVersion, string? driverName, string quotePrefix, string quoteSuffix, IReadOnlyList<string> dataTypes,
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


	/// <summary>Gets the element name of a connection identifier.</summary>
	/// <param name="id">Connection identifier.</param>
	/// <returns>Returns the element name.</returns>
	private static string _GetElementName(string id)
	{
		return "c" + new string(id.Where(char.IsAsciiLetterOrDigit).ToArray());
	}


	/// <summary>Gets the profiles; reads the file on first access.</summary>
	/// <returns>Returns the profiles.</returns>
	private static Dictionary<string, _RemoteProfile> _GetProfiles()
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
		catch(Exception ex) { ErrorLog.Write(ex, "remote profiles: reading"); }

		return _Profiles;
	}


	/// <summary>Writes the profiles to the file; errors are written to the log.</summary>
	private static void _Write()
	{
		try
		{
			DdnElement doc = Ddn.Create();
			foreach(KeyValuePair<string, _RemoteProfile> i in _GetProfiles())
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
		catch(Exception ex) { ErrorLog.Write(ex, "remote profiles: writing"); }
	}


	/// <summary>Gets the closing quote of an opening quote.</summary>
	/// <param name="prefix">Opening quote.</param>
	/// <returns>Returns the closing quote.</returns>
	private static string _GetSuffix(string prefix)
	{
		return prefix switch
		{
			"[" => "]",
			"(" => ")",
			"<" => ">",
			_ => prefix
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the profile of a connection.</summary>
	/// <param name="id">Connection identifier.</param>
	/// <returns>Returns the profile; the empty profile if none is known.</returns>
	internal static _RemoteProfile _Get(string id)
	{
		lock(_Lock)
		{
			return _GetProfiles().GetValueOrDefault(id, _Empty);
		}
	}


	/// <summary>Determines if the profile of a connection has been read with a connection string in this process.</summary>
	/// <param name="id">Connection identifier.</param>
	/// <param name="connectionString">Connection string.</param>
	/// <returns>Returns TRUE if the profile is current, otherwise FALSE.</returns>
	internal static bool _IsCurrent(string id, string connectionString)
	{
		lock(_Lock)
		{
			return (_ReadWith.TryGetValue(id, out string? cs) && (cs == connectionString));
		}
	}


	/// <summary>Sets the profile of a connection and writes the file if it has changed.</summary>
	/// <param name="id">Connection identifier.</param>
	/// <param name="connectionString">Connection string the profile has been read with.</param>
	/// <param name="profile">Profile.</param>
	internal static void _Set(string id, string connectionString, _RemoteProfile profile)
	{
		lock(_Lock)
		{
			_ReadWith[id] = connectionString;

			Dictionary<string, _RemoteProfile> profiles = _GetProfiles();
			if(profiles.TryGetValue(id, out _RemoteProfile? old) && old._Equals(profile)) { return; }

			profiles[id] = profile;
			_Write();
		}
	}


	/// <summary>Sets the recognized provider of a connection and writes the file if it has changed.</summary>
	/// <param name="id">Connection identifier.</param>
	/// <param name="dialect">Key of the recognized provider, an empty string if none has been recognized.</param>
	/// <param name="product">Product and version that have been recognized, NULL if not known.</param>
	internal static void _SetDialect(string id, string dialect, string? product)
	{
		lock(_Lock)
		{
			Dictionary<string, _RemoteProfile> profiles = _GetProfiles();
			_RemoteProfile old = profiles.GetValueOrDefault(id, _Empty);
			if((old._Dialect == dialect) && (old._Product == product)) { return; }

			profiles[id] = old._WithDialect(dialect, product);
			_Write();
		}
	}


	/// <summary>Forgets all profiles; the file is read again on next access.</summary>
	internal static void _Reset()
	{
		lock(_Lock)
		{
			_Profiles = null;
			_ReadWith.Clear();
		}
	}


	/// <summary>Reads the profile of an open connection.</summary>
	/// <remarks>Name, version and identifier quote come from the server information of the host; the data types from the
	///          metadata collection <see cref="RemoteMetadata.DATA_TYPES"/> if the host supports metadata.</remarks>
	/// <param name="connection">Open connection.</param>
	/// <param name="driverName">Name of the driver.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the profile.</returns>
	internal static async Task<_RemoteProfile> _ReadAsync(RemoteConnection connection, string? driverName, CancellationToken cancellationToken)
	{
		ServerInfo? server = connection.Server;
		string prefix = "\"";
		List<string> types = [];

		string? quote = server?.IdentifierQuote?.Trim();
		if(!string.IsNullOrEmpty(quote)) { prefix = quote; }

		if((server?.Supports(RemoteFeatures.METADATA) ?? false) || connection.HostFeatures.Contains(RemoteFeatures.METADATA))
		{
			try
			{
				DataTable table = await connection.GetSchemaAsync(RemoteMetadata.DATA_TYPES, [], cancellationToken).ConfigureAwait(false);
				if(table.Columns.Contains("TYPE_NAME"))
				{
					foreach(DataRow i in table.Rows)
					{
						if((i["TYPE_NAME"] is string name) && (name.Trim().Length > 0) && (name.IndexOf(_TYPE_SEPARATOR) < 0)) { types.Add(name.Trim()); }
					}
				}
			}
			catch(Exception ex) when (ex is not OperationCanceledException) {}
		}

		return new((string.IsNullOrWhiteSpace(server?.Product) ? null : server.Product.Trim()),
				   (string.IsNullOrWhiteSpace(server?.Version) ? null : server.Version.Trim()), driverName,
				   prefix, _GetSuffix(prefix), types.Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if the profile equals another profile.</summary>
	/// <param name="other">Other profile.</param>
	/// <returns>Returns TRUE if the profiles are equal, otherwise FALSE.</returns>
	private bool _Equals(_RemoteProfile other)
	{
		return ((_DbmsName == other._DbmsName) && (_DbmsVersion == other._DbmsVersion) && (_DriverName == other._DriverName) &&
				(_QuotePrefix == other._QuotePrefix) && (_QuoteSuffix == other._QuoteSuffix) && _DataTypes.SequenceEqual(other._DataTypes) &&
				(_Dialect == other._Dialect) && (_Product == other._Product));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the DBMS, NULL if not known.</summary>
	internal string? _DbmsName
	{
		get;
	}


	/// <summary>Gets the version of the DBMS, NULL if not known.</summary>
	internal string? _DbmsVersion
	{
		get;
	}


	/// <summary>Gets the name of the driver, NULL if not known.</summary>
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


	/// <summary>Gets the key of the recognized provider, an empty string if none has been recognized, NULL if recognition has not
	///          run yet.</summary>
	internal string? _Dialect
	{
		get;
	}


	/// <summary>Gets the product and version that have been recognized, NULL if not known.</summary>
	internal string? _Product
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the profile with another recognized provider.</summary>
	/// <param name="dialect">Key of the recognized provider.</param>
	/// <param name="product">Product and version that have been recognized.</param>
	/// <returns>Returns the copy.</returns>
	internal _RemoteProfile _WithDialect(string? dialect, string? product)
	{
		return new(_DbmsName, _DbmsVersion, _DriverName, _QuotePrefix, _QuoteSuffix, _DataTypes, dialect, product);
	}
}
