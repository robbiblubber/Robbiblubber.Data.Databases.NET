namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class holds the definition of a PostgreSQL database for the database editor and creates the statements that
///          create or change it.</summary>
/// <remarks><para>Databases belong to the server. A new database is a copy of its template (<see cref="Template"/>); its encoding
///          and locales can only differ from those of the template if the template is <c>template0</c>. They cannot be changed
///          later.</para>
///          <para><c>CREATE DATABASE</c>, <c>DROP DATABASE</c> and <c>ALTER DATABASE … SET TABLESPACE</c> cannot run in a
///          transaction; <see cref="CatalogBase.ExecuteScriptAsync"/> of the PostgreSQL catalog executes them on their own.</para>
///          <para>The database of the connection cannot be renamed or moved to another tablespace; <c>template0</c> cannot be
///          changed.</para></remarks>
public sealed class PostgreSqlDatabaseDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Locale provider of the C library.</summary>
	public const string LIBC = "libc";

	/// <summary>Locale provider ICU.</summary>
	public const string ICU = "icu";

	/// <summary>Built-in locale provider (PostgreSQL 17 and later).</summary>
	public const string BUILTIN = "builtin";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name.</param>
	public PostgreSqlDatabaseDefinition(string name)
	{
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the locale provider of a code of <c>pg_database.datlocprovider</c>.</summary>
	/// <param name="code">Code, NULL before PostgreSQL 15.</param>
	/// <returns>Returns the locale provider, NULL if the server does not know locale providers.</returns>
	private static string? _GetProvider(string? code)
	{
		return code switch
		{
			null => null,
			"i" => ICU,
			"b" => BUILTIN,
			_ => LIBC
		};
	}


	/// <summary>Gets a boolean as it is written in SQL.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns <c>true</c> or <c>false</c>.</returns>
	private static string _Bool(bool value)
	{
		return (value ? "true" : "false");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a database of the server.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="name">Name of the database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the database does not exist.</returns>
	/// <remarks>The template is <c>template0</c>, so the script creates the database with its encoding and locales.</remarks>
	public static async Task<PostgreSqlDatabaseDefinition?> LoadAsync(ICatalog catalog, string name, CancellationToken cancellationToken = default)
	{
		object?[]? row = (await ((PostgreSqlCatalog) catalog)._QueryAsync("SELECT d.oid::bigint, pg_get_userbyid(d.datdba)::text, pg_encoding_to_char(d.encoding)::text, d.datcollate::text, " +
																		  "d.datctype::text, to_jsonb(d) ->> 'datlocprovider', " +
																		  "COALESCE(to_jsonb(d) ->> 'datlocale', to_jsonb(d) ->> 'daticulocale'), t.spcname::text, d.datconnlimit, " +
																		  "d.datistemplate, d.datallowconn, shobj_description(d.oid, 'pg_database'), d.datname = current_database() " +
																		  "FROM pg_database d JOIN pg_tablespace t ON t.oid = d.dattablespace WHERE d.datname = @n",
																		  cancellationToken, ("n", name)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		PostgreSqlDatabaseDefinition rval = new(name)
		{
			Oid = PostgreSqlCatalog._Long(row[0]),
			Owner = PostgreSqlCatalog._String(row[1]),
			Template = "template0",
			Encoding = PostgreSqlCatalog._String(row[2]),
			Collate = PostgreSqlCatalog._String(row[3]),
			CType = PostgreSqlCatalog._String(row[4]),
			LocaleProvider = _GetProvider(PostgreSqlCatalog._String(row[5])),
			Locale = PostgreSqlCatalog._String(row[6]),
			Tablespace = PostgreSqlCatalog._String(row[7]),
			ConnectionLimit = (int) PostgreSqlCatalog._Long(row[8]),
			IsTemplate = PostgreSqlCatalog._Bool(row[9]),
			AllowConnections = PostgreSqlCatalog._Bool(row[10]),
			Comment = PostgreSqlCatalog._String(row[11]),
			IsCurrent = PostgreSqlCatalog._Bool(row[12])
		};
		if(rval.LocaleProvider == LIBC) { rval.Locale = null; }
		if(name == "template0")
		{
			rval.ReadOnlyReason = "postgresql:database.readonly.template0".LookUp("template0 is the unchangeable template of PostgreSQL.");
		}
		return rval;
	}


	/// <summary>Gets the names of the databases of the server.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names, sorted.</returns>
	public static async Task<IReadOnlyList<string>> GetDatabaseNamesAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		return (await ((PostgreSqlCatalog) catalog)._QueryAsync("SELECT datname::text FROM pg_database ORDER BY 1", cancellationToken).ConfigureAwait(false))
			   .Select(m => PostgreSqlCatalog._String(m[0])!).ToList();
	}


	/// <summary>Gets the names of the tablespaces of the server.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the names, sorted.</returns>
	public static async Task<IReadOnlyList<string>> GetTablespaceNamesAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		return (await ((PostgreSqlCatalog) catalog)._QueryAsync("SELECT spcname::text FROM pg_tablespace ORDER BY 1", cancellationToken).ConfigureAwait(false))
			   .Select(m => PostgreSqlCatalog._String(m[0])!).ToList();
	}


	/// <summary>Gets the locales of the C library that the server knows, for <see cref="Collate"/> and <see cref="CType"/>.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the locales, sorted; <c>C</c> and <c>POSIX</c> first.</returns>
	public static async Task<IReadOnlyList<string>> GetLocaleNamesAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		return (await ((PostgreSqlCatalog) catalog)._QueryAsync("SELECT DISTINCT collcollate::text, collcollate NOT IN ('C', 'POSIX') FROM pg_collation " +
																"WHERE collprovider = 'c' AND collcollate IS NOT NULL ORDER BY 2, 1", cancellationToken).ConfigureAwait(false))
			   .Select(m => PostgreSqlCatalog._String(m[0])!).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the options of <c>CREATE DATABASE</c>.</summary>
	/// <returns>Returns the options as they are written after <c>WITH</c>, one per line.</returns>
	private List<string> _GetCreateOptions()
	{
		List<string> rval = [];

		if(Owner is not null) { rval.Add("OWNER = " + PostgreSqlCatalog._Quote(Owner)); }
		if(Template is not null) { rval.Add("TEMPLATE = " + PostgreSqlCatalog._Quote(Template)); }
		if(Encoding is not null) { rval.Add("ENCODING = " + PostgreSqlCatalog._Literal(Encoding)); }
		if(LocaleProvider is not null) { rval.Add("LOCALE_PROVIDER = " + LocaleProvider); }
		if(LocaleProvider == ICU) { rval.Add("ICU_LOCALE = " + PostgreSqlCatalog._Literal(Locale ?? string.Empty)); }
		if(LocaleProvider == BUILTIN) { rval.Add("BUILTIN_LOCALE = " + PostgreSqlCatalog._Literal(Locale ?? string.Empty)); }
		if(Collate is not null) { rval.Add("LC_COLLATE = " + PostgreSqlCatalog._Literal(Collate)); }
		if(CType is not null) { rval.Add("LC_CTYPE = " + PostgreSqlCatalog._Literal(CType)); }
		if(Tablespace is not null) { rval.Add("TABLESPACE = " + PostgreSqlCatalog._Quote(Tablespace)); }
		if(ConnectionLimit != -1) { rval.Add("CONNECTION LIMIT = " + ConnectionLimit.ToString(CultureInfo.InvariantCulture)); }
		if(IsTemplate) { rval.Add("IS_TEMPLATE = true"); }
		if(!AllowConnections) { rval.Add("ALLOW_CONNECTIONS = false"); }
		return rval;
	}


	/// <summary>Gets the statements that create the database or change it, without checks.</summary>
	/// <param name="original">Definition of the existing database, NULL for a new database.</param>
	/// <returns>Returns the statements.</returns>
	private List<string> _GetStatements(PostgreSqlDatabaseDefinition? original)
	{
		List<string> rval = [];
		string name = PostgreSqlCatalog._Quote(Name.Trim());

		if(original is null)
		{
			List<string> options = _GetCreateOptions();
			rval.Add("CREATE DATABASE " + name + ((options.Count == 0) ? string.Empty : (" WITH\n    " + string.Join("\n    ", options))));
		}
		else
		{
			if(Name.Trim() != original.Name) { rval.Add("ALTER DATABASE " + PostgreSqlCatalog._Quote(original.Name) + " RENAME TO " + name); }
			if((Owner is not null) && (Owner != original.Owner)) { rval.Add("ALTER DATABASE " + name + " OWNER TO " + PostgreSqlCatalog._Quote(Owner)); }

			List<string> options = [];
			if(AllowConnections != original.AllowConnections) { options.Add("ALLOW_CONNECTIONS " + _Bool(AllowConnections)); }
			if(ConnectionLimit != original.ConnectionLimit) { options.Add("CONNECTION LIMIT " + ConnectionLimit.ToString(CultureInfo.InvariantCulture)); }
			if(IsTemplate != original.IsTemplate) { options.Add("IS_TEMPLATE " + _Bool(IsTemplate)); }
			if(options.Count > 0) { rval.Add("ALTER DATABASE " + name + " WITH " + string.Join(" ", options)); }

			if((Tablespace is not null) && (Tablespace != original.Tablespace))
			{
				rval.Add("ALTER DATABASE " + name + " SET TABLESPACE " + PostgreSqlCatalog._Quote(Tablespace));
			}
		}

		if(Comment != original?.Comment) { rval.Add("COMMENT ON DATABASE " + name + " IS " + ((Comment is null) ? "NULL" : PostgreSqlCatalog._Literal(Comment))); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier, 0 for a new database.</summary>
	public long Oid
	{
		get; private set;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the owner, NULL for the current user.</summary>
	public string? Owner
	{
		get; set;
	}


	/// <summary>Gets or sets the template a new database is copied from, NULL for <c>template1</c>.</summary>
	public string? Template
	{
		get; set;
	}


	/// <summary>Gets or sets the encoding, for example <c>UTF8</c>; NULL for the encoding of the template.</summary>
	public string? Encoding
	{
		get; set;
	}


	/// <summary>Gets or sets the locale provider: <see cref="LIBC"/>, <see cref="ICU"/> or <see cref="BUILTIN"/>; NULL for the
	///          locale provider of the template.</summary>
	/// <remarks>Locale providers exist since PostgreSQL 15; for older servers, it is NULL.</remarks>
	public string? LocaleProvider
	{
		get; set;
	}


	/// <summary>Gets or sets the locale of <see cref="ICU"/> or <see cref="BUILTIN"/>, for example <c>de-AT</c> or <c>C.UTF-8</c>;
	///          NULL for <see cref="LIBC"/>.</summary>
	public string? Locale
	{
		get; set;
	}


	/// <summary>Gets or sets the locale of the C library for the sort order (<c>LC_COLLATE</c>), NULL for the locale of the
	///          template.</summary>
	public string? Collate
	{
		get; set;
	}


	/// <summary>Gets or sets the locale of the C library for the character classification (<c>LC_CTYPE</c>), NULL for the locale of
	///          the template.</summary>
	public string? CType
	{
		get; set;
	}


	/// <summary>Gets or sets the default tablespace, NULL for the tablespace of the template.</summary>
	public string? Tablespace
	{
		get; set;
	}


	/// <summary>Gets or sets the number of connections to the database at the same time, -1 for no limit.</summary>
	public int ConnectionLimit
	{
		get; set;
	} = -1;


	/// <summary>Gets or sets if the database is a template: users with CREATEDB can copy it, not only its owner.</summary>
	public bool IsTemplate
	{
		get; set;
	}


	/// <summary>Gets or sets if connections to the database are allowed.</summary>
	public bool AllowConnections
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets if the database is the database of the connection.</summary>
	public bool IsCurrent
	{
		get; private set;
	}


	/// <summary>Gets why the database cannot be changed, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlDatabaseDefinition Clone()
	{
		return (PostgreSqlDatabaseDefinition) MemberwiseClone();
	}


	/// <summary>Checks the definition.</summary>
	/// <param name="original">Definition of the existing database, NULL for a new database.</param>
	/// <returns>Returns the first error, NULL if the definition is valid.</returns>
	public string? GetError(PostgreSqlDatabaseDefinition? original = null)
	{
		if(Name.Trim().Length == 0) { return "postgresql:database.error.name".LookUp("Enter a name."); }
		if(ConnectionLimit < -1) { return "postgresql:database.error.connectionlimit".LookUp("The connection limit must be -1 (no limit) or more."); }
		if((LocaleProvider is ICU or BUILTIN) && string.IsNullOrWhiteSpace(Locale))
		{
			return "postgresql:database.error.locale".LookUp("Enter the locale of the locale provider $name.", ("name", LocaleProvider));
		}
		if((LocaleProvider is not (null or LIBC or ICU or BUILTIN)))
		{
			return "postgresql:database.error.provider".LookUp("The locale provider must be libc, icu or builtin.");
		}
		if(original is null) { return null; }

		if((Encoding != original.Encoding) || (LocaleProvider != original.LocaleProvider) || (Locale != original.Locale) || (Collate != original.Collate) ||
		   (CType != original.CType))
		{
			return "postgresql:database.error.fixed".LookUp("The encoding and the locales of a database cannot be changed.");
		}
		if(original.IsCurrent && (Name.Trim() != original.Name))
		{
			return "postgresql:database.error.renamecurrent".LookUp("The database of the connection cannot be renamed.");
		}
		if(original.IsCurrent && (Tablespace is not null) && (Tablespace != original.Tablespace))
		{
			return "postgresql:database.error.tablespacecurrent".LookUp("The database of the connection cannot be moved to another tablespace.");
		}
		return null;
	}


	/// <summary>Gets the statements that create the database or change it.</summary>
	/// <param name="original">Definition of the existing database, NULL for a new database.</param>
	/// <returns>Returns the statements; none if nothing has changed.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the definition is not valid or cannot be changed.</exception>
	public IReadOnlyList<string> GetStatements(PostgreSqlDatabaseDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { throw new InvalidOperationException(reason); }
		if(GetError(original) is string error) { throw new InvalidOperationException(error); }

		return _GetStatements(original);
	}


	/// <summary>Gets the script that creates the database; also for <c>template0</c>.</summary>
	/// <returns>Returns the script.</returns>
	public string GetScript()
	{
		StringBuilder rval = new();
		foreach(string i in _GetStatements(null))
		{
			if(i.StartsWith("COMMENT ", StringComparison.Ordinal)) { rval.Append('\n'); }
			rval.Append(i).Append(";\n");
		}
		return rval.ToString();
	}
}
