namespace Robbiblubber.Data.Databases.Sqlite;

using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class describes the settings (pragmas) of an SQLite database, so they can be shown and changed.</summary>
/// <remarks><para>The file, the size and the encoding are only shown; the encoding of a database cannot be changed once it has
///          been created. Changing <see cref="AutoVacuum"/> or <see cref="PageSize"/> needs a VACUUM, which
///          <see cref="GetStatements"/> adds.</para>
///          <para>Pragmas and VACUUM cannot run in a transaction; <see cref="SqliteDatabaseItem.ApplySettingsAsync"/> executes
///          them one after the other.</para></remarks>
public sealed class SqliteDatabaseSettings
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Journal modes of SQLite.</summary>
	private static readonly string[] _JournalModes = ["DELETE", "TRUNCATE", "PERSIST", "MEMORY", "WAL", "OFF"];

	/// <summary>Auto-vacuum modes of SQLite, by their number.</summary>
	private static readonly string[] _AutoVacuumModes = ["NONE", "FULL", "INCREMENTAL"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema (alias) of the database, for example <c>main</c>.</param>
	public SqliteDatabaseSettings(string schema)
	{
		ArgumentNullException.ThrowIfNull(schema);
		Schema = schema;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the prefix of the pragmas of this database.</summary>
	private string _Pragma
	{
		get { return ("PRAGMA " + SqliteLanguage.Instance.QuoteIdentifier(Schema) + "."); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of an auto-vacuum mode.</summary>
	/// <param name="value">Value of <c>PRAGMA auto_vacuum</c>.</param>
	/// <returns>Returns NONE, FULL or INCREMENTAL.</returns>
	internal static string _GetAutoVacuum(long value)
	{
		return (((value >= 0) && (value < _AutoVacuumModes.Length)) ? _AutoVacuumModes[value] : _AutoVacuumModes[0]);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the journal modes that can be set.</summary>
	public static IReadOnlyList<string> JournalModes
	{
		get { return _JournalModes; }
	}


	/// <summary>Gets the auto-vacuum modes that can be set.</summary>
	public static IReadOnlyList<string> AutoVacuumModes
	{
		get { return _AutoVacuumModes; }
	}


	/// <summary>Gets the page sizes that can be set.</summary>
	public static IReadOnlyList<long> PageSizes
	{
		get;
	} = [512, 1024, 2048, 4096, 8192, 16384, 32768, 65536];


	/// <summary>Gets the schema (alias) of the database.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets or sets the file of the database, NULL or empty for a database in memory.</summary>
	public string? File
	{
		get; set;
	}


	/// <summary>Gets or sets the number of pages.</summary>
	public long PageCount
	{
		get; set;
	}


	/// <summary>Gets the size in bytes.</summary>
	public long Size
	{
		get { return (PageCount * PageSize); }
	}


	/// <summary>Gets or sets the text encoding, for example <c>UTF-8</c>.</summary>
	public string Encoding
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the journal mode, for example <c>DELETE</c> or <c>WAL</c>.</summary>
	public string JournalMode
	{
		get; set;
	} = "DELETE";


	/// <summary>Gets or sets the auto-vacuum mode: NONE, FULL or INCREMENTAL.</summary>
	public string AutoVacuum
	{
		get; set;
	} = "NONE";


	/// <summary>Gets or sets the page size in bytes.</summary>
	public long PageSize
	{
		get; set;
	} = 4096;


	/// <summary>Gets or sets the user version (<c>PRAGMA user_version</c>).</summary>
	public long UserVersion
	{
		get; set;
	}


	/// <summary>Gets or sets the application ID (<c>PRAGMA application_id</c>).</summary>
	public long ApplicationId
	{
		get; set;
	}


	/// <summary>Gets the error of the settings, NULL if they are valid.</summary>
	public string? Error
	{
		get
		{
			if(!_JournalModes.Contains(JournalMode.ToUpperInvariant())) { return "sqlite:database.error.journalmode".LookUp("Choose a journal mode."); }
			if(!_AutoVacuumModes.Contains(AutoVacuum.ToUpperInvariant())) { return "sqlite:database.error.autovacuum".LookUp("Choose an auto-vacuum mode."); }
			if(!PageSizes.Contains(PageSize)) { return "sqlite:database.error.pagesize".LookUp("The page size must be a power of two from 512 to 65536."); }
			if((UserVersion < int.MinValue) || (UserVersion > int.MaxValue) || (ApplicationId < int.MinValue) || (ApplicationId > int.MaxValue))
			{
				return "sqlite:database.error.range".LookUp("User version and application ID must be 32-bit integers.");
			}
			return null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if changing the existing settings to these settings needs a VACUUM.</summary>
	/// <param name="original">Existing settings.</param>
	/// <returns>Returns TRUE if the auto-vacuum mode or the page size changes.</returns>
	public bool RequiresVacuum(SqliteDatabaseSettings original)
	{
		ArgumentNullException.ThrowIfNull(original);
		return ((!string.Equals(AutoVacuum, original.AutoVacuum, StringComparison.OrdinalIgnoreCase)) || (PageSize != original.PageSize));
	}


	/// <summary>Gets the error of a change, NULL if it can be made.</summary>
	/// <param name="original">Existing settings.</param>
	/// <returns>Returns <see cref="Error"/>, or an error of the change.</returns>
	public string? GetError(SqliteDatabaseSettings original)
	{
		ArgumentNullException.ThrowIfNull(original);

		string? rval = Error;
		if(rval is not null) { return rval; }

		if((PageSize != original.PageSize) && string.Equals(JournalMode, "WAL", StringComparison.OrdinalIgnoreCase))
		{
			return "sqlite:database.error.pagesizewal".LookUp("The page size cannot be changed in WAL mode. Choose another journal mode first.");
		}
		return null;
	}


	/// <summary>Gets the statements that change the existing settings to these settings.</summary>
	/// <param name="original">Existing settings.</param>
	/// <returns>Returns the statements in the order they are executed, empty if nothing has changed.</returns>
	public IReadOnlyList<string> GetStatements(SqliteDatabaseSettings original)
	{
		ArgumentNullException.ThrowIfNull(original);

		List<string> rval = [];
		if(!string.Equals(JournalMode, original.JournalMode, StringComparison.OrdinalIgnoreCase)) { rval.Add(_Pragma + "journal_mode = " + JournalMode.ToUpperInvariant()); }
		if(PageSize != original.PageSize) { rval.Add(_Pragma + "page_size = " + PageSize.ToString(CultureInfo.InvariantCulture)); }
		if(!string.Equals(AutoVacuum, original.AutoVacuum, StringComparison.OrdinalIgnoreCase)) { rval.Add(_Pragma + "auto_vacuum = " + AutoVacuum.ToUpperInvariant()); }
		if(RequiresVacuum(original)) { rval.Add("VACUUM " + SqliteLanguage.Instance.QuoteIdentifier(Schema)); }
		if(UserVersion != original.UserVersion) { rval.Add(_Pragma + "user_version = " + UserVersion.ToString(CultureInfo.InvariantCulture)); }
		if(ApplicationId != original.ApplicationId) { rval.Add(_Pragma + "application_id = " + ApplicationId.ToString(CultureInfo.InvariantCulture)); }

		return rval;
	}


	/// <summary>Creates a copy of the settings.</summary>
	/// <returns>Returns the copy.</returns>
	public SqliteDatabaseSettings Clone()
	{
		return (SqliteDatabaseSettings) MemberwiseClone();
	}
}
