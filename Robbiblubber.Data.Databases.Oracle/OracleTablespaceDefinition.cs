namespace Robbiblubber.Data.Databases.Oracle;

using Robbiblubber.Localization;



/// <summary>This class describes an Oracle tablespace, for the tablespace editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new tablespace. It holds the
///          contents (permanent, temporary or undo), the files, the status and logging. Reading needs
///          <c>SELECT_CATALOG_ROLE</c>; creating and changing needs <c>CREATE TABLESPACE</c> and <c>ALTER TABLESPACE</c>, changing
///          files <c>ALTER DATABASE</c>.</para>
///          <para>Files are named on the server, or by Oracle if <c>DB_CREATE_FILE_DEST</c> is set. A bigfile tablespace has
///          exactly one file. Files that are removed are dropped (<c>DROP DATAFILE</c>), which only works for empty files.
///          The kind of the tablespace and bigfile cannot be changed later. <c>SYSTEM</c> and <c>SYSAUX</c> are read-only
///          (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed class OracleTablespaceDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Contents of permanent tablespaces.</summary>
	public const string PERMANENT = "PERMANENT";

	/// <summary>Contents of temporary tablespaces.</summary>
	public const string TEMPORARY = "TEMPORARY";

	/// <summary>Contents of undo tablespaces.</summary>
	public const string UNDO = "UNDO";

	/// <summary>Status of tablespaces that can be read and written.</summary>
	public const string ONLINE = "ONLINE";

	/// <summary>Status of tablespaces that cannot be used.</summary>
	public const string OFFLINE = "OFFLINE";

	/// <summary>Status of tablespaces that can only be read.</summary>
	public const string READ_ONLY = "READ ONLY";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <param name="contents">Contents: <see cref="PERMANENT"/>, <see cref="TEMPORARY"/> or <see cref="UNDO"/>.</param>
	public OracleTablespaceDefinition(string name, string contents = PERMANENT)
	{
		ArgumentNullException.ThrowIfNull(name);
		ArgumentNullException.ThrowIfNull(contents);

		Name = name;
		Contents = contents;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name as the data dictionary stores it.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the contents: <see cref="PERMANENT"/>, <see cref="TEMPORARY"/> or <see cref="UNDO"/>; it can only be set
	///          for a new tablespace.</summary>
	public string Contents
	{
		get; set;
	}


	/// <summary>Gets or sets if the tablespace is a bigfile tablespace with one large file, NULL for the default of the database;
	///          it can only be set for a new tablespace.</summary>
	public bool? Bigfile
	{
		get; set;
	}


	/// <summary>Gets or sets the status: <see cref="ONLINE"/>, <see cref="OFFLINE"/> or <see cref="READ_ONLY"/>.</summary>
	public string Status
	{
		get; set;
	} = ONLINE;


	/// <summary>Gets or sets if changes are written to the redo log (<c>LOGGING</c>); only for permanent tablespaces.</summary>
	public bool Logging
	{
		get; set;
	} = true;


	/// <summary>Gets the block size in bytes, NULL for a new tablespace.</summary>
	public long? BlockSize
	{
		get; private set;
	}


	/// <summary>Gets the files.</summary>
	public List<OracleDataFile> Files
	{
		get; private set;
	} = [];


	/// <summary>Gets the directory of the existing data files, for the names of new files; NULL if unknown.</summary>
	public string? DefaultDirectory
	{
		get; private set;
	}


	/// <summary>Gets if Oracle names new files (<c>DB_CREATE_FILE_DEST</c> is set).</summary>
	public bool ManagedFiles
	{
		get; private set;
	}


	/// <summary>Gets why the tablespace cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the name as it is written in SQL.</summary>
	public string QuotedName
	{
		get { return _OracleDefinitions._Quote(Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a tablespace from the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such tablespace.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the user may not read <c>DBA_TABLESPACES</c>.</exception>
	public static async Task<OracleTablespaceDefinition?> LoadAsync(ICatalog catalog, string name, CancellationToken cancellationToken = default)
	{
		OracleCatalog c = OracleSecurity._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(name);

		return await c.UseConnectionAsync(async (m, n) =>
		{
			object?[]? row = (await OracleSecurity._ReadDbaAsync(m, "DBA_TABLESPACES", "SELECT contents, bigfile, status, logging, block_size FROM dba_tablespaces WHERE tablespace_name = :n",
																 n, ("n", name)).ConfigureAwait(false)).FirstOrDefault();
			if(row is null) { return null; }

			OracleTablespaceDefinition rval = new(name, (OracleCatalog._String(row[0]) ?? PERMANENT))
			{
				Bigfile = OracleCatalog._Bool(row[1]),
				Status = (OracleCatalog._String(row[2]) ?? ONLINE),
				Logging = (OracleCatalog._String(row[3]) != "NOLOGGING"),
				BlockSize = OracleCatalog._Long(row[4])
			};
			await rval._LoadFilesAsync(m, n).ConfigureAwait(false);
			if(name is "SYSTEM" or "SYSAUX") { rval.ReadOnlyReason = "oracle:tablespace.readonly.system".LookUp("Oracle needs this tablespace; it can only be viewed."); }
			return rval;
		}, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Creates the definition of a new tablespace with one file in the directory of the existing data files.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="name">Name.</param>
	/// <param name="contents">Contents: <see cref="PERMANENT"/>, <see cref="TEMPORARY"/> or <see cref="UNDO"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition; its file has 100 MB and grows by 10 MB without limit.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the user may not read <c>DBA_DATA_FILES</c>.</exception>
	public static async Task<OracleTablespaceDefinition> CreateAsync(ICatalog catalog, string name, string contents = PERMANENT, CancellationToken cancellationToken = default)
	{
		OracleCatalog c = OracleSecurity._Catalog(catalog);
		OracleTablespaceDefinition rval = new(name, contents);

		await c.UseConnectionAsync((m, n) => rval._LoadFilesAsync(m, n), cancellationToken).ConfigureAwait(false);
		rval.Files.Clear();
		rval.Files.Add(new OracleDataFile(rval.GetNewFileName(), 100L << 20) { AutoExtend = true, Next = 10L << 20 });
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return _OracleDefinitions._Error("tablespace", key, text);
	}


	/// <summary>Gets the clauses that change the status from one status to another.</summary>
	/// <param name="from">Current status.</param>
	/// <param name="to">New status.</param>
	/// <returns>Returns the clauses, in order.</returns>
	private static IEnumerable<string> _StatusChanges(string from, string to)
	{
		if(from == to) { yield break; }
		if(from == OFFLINE) { yield return "ONLINE"; }
		if(from == READ_ONLY) { yield return "READ WRITE"; }
		if(to == OFFLINE) { yield return "OFFLINE NORMAL"; }
		if(to == READ_ONLY) { yield return "READ ONLY"; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the files of the tablespace, the directory of the data files and if Oracle names new files.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	private async Task _LoadFilesAsync(System.Data.Common.DbConnection connection, CancellationToken cancellationToken)
	{
		string view = ((Contents == TEMPORARY) ? "dba_temp_files" : "dba_data_files");
		List<object?[]> rows = await OracleSecurity._ReadDbaAsync(connection, view.ToUpperInvariant(), "SELECT f.file_name, f.bytes, f.autoextensible, f.increment_by, f.maxblocks, t.block_size, " +
																									  "t.bigfile FROM " + view + " f JOIN dba_tablespaces t ON t.tablespace_name = f.tablespace_name " +
																									  "WHERE f.tablespace_name = :n ORDER BY f.file_id", cancellationToken, ("n", Name))
														 .ConfigureAwait(false);
		Files = rows.Select(m =>
		{
			long block = (OracleCatalog._Long(m[5]) ?? 8192), maxBlocks = (OracleCatalog._Long(m[4]) ?? 0);
			bool auto = OracleCatalog._Bool(m[2]);
			return new OracleDataFile(OracleCatalog._String(m[0]), OracleCatalog._Long(m[1]))
			{
				Exists = true,
				AutoExtend = auto,
				Next = (auto ? ((OracleCatalog._Long(m[3]) ?? 1) * block) : null),
				MaxSize = ((!auto) || (maxBlocks >= (OracleCatalog._Bool(m[6]) ? 4294967293L : 4194302L))) ? null : (maxBlocks * block)
			};
		}).ToList();

		List<object?[]> info = await OracleSecurity._ReadDbaAsync(connection, "V$PARAMETER", "SELECT (SELECT MIN(file_name) FROM dba_data_files WHERE tablespace_name = 'SYSTEM'), " +
																							"(SELECT value FROM v$parameter WHERE name = 'db_create_file_dest') FROM DUAL",
																  cancellationToken).ConfigureAwait(false);
		if(OracleCatalog._String(info[0][0]) is string system)
		{
			int slash = Math.Max(system.LastIndexOf('/'), system.LastIndexOf('\\'));
			DefaultDirectory = ((slash > 0) ? system[..(slash + 1)] : null);
		}
		ManagedFiles = (!string.IsNullOrWhiteSpace(OracleCatalog._String(info[0][1])));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of a new file: the directory of the data files, the name of the tablespace and a number.</summary>
	/// <returns>Returns the file name, NULL if Oracle names the files or the directory is unknown.</returns>
	public string? GetNewFileName()
	{
		if(ManagedFiles || (DefaultDirectory is null)) { return null; }

		string stem = (DefaultDirectory + new string(Name.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()));
		for(int i = 1; ; i++)
		{
			string rval = stem + i.ToString("00", System.Globalization.CultureInfo.InvariantCulture) + ".dbf";
			if(!Files.Any(m => string.Equals(m.FileName, rval, StringComparison.OrdinalIgnoreCase))) { return rval; }
		}
	}


	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleTablespaceDefinition Clone()
	{
		OracleTablespaceDefinition rval = (OracleTablespaceDefinition) MemberwiseClone();
		rval.Files = Files.Select(m => m.Clone()).ToList();
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new tablespace.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(OracleTablespaceDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!_OracleDefinitions._IsValidName(Name) || (System.Text.Encoding.UTF8.GetByteCount(Name) > 30))
		{
			return _Error("name", "The tablespace needs a name of at most 30 bytes, without double quotes.");
		}
		if(Contents is not (PERMANENT or TEMPORARY or UNDO)) { return _Error("contents", "The tablespace is permanent, temporary or undo."); }
		if((original is not null) && ((Contents != original.Contents) || ((Bigfile ?? false) != (original.Bigfile ?? false))))
		{
			return _Error("kind", "The kind of a tablespace cannot be changed.");
		}
		if(Status is not (ONLINE or OFFLINE or READ_ONLY)) { return _Error("status", "The status is ONLINE, OFFLINE or READ ONLY."); }
		if((Contents != PERMANENT) && (Status != ONLINE)) { return _Error("statuskind", "Only permanent tablespaces can be offline or read-only."); }
		if(Files.Count == 0) { return _Error("files", "The tablespace needs at least one file."); }
		if((Bigfile == true) && (Files.Count > 1)) { return _Error("bigfile", "A bigfile tablespace has exactly one file."); }
		if(Files.Any(m => (!m.Exists) && string.IsNullOrWhiteSpace(m.FileName) && (!ManagedFiles)))
		{
			return _Error("filename", "Enter a file name; Oracle only names files if DB_CREATE_FILE_DEST is set.");
		}
		if(Files.Any(m => (m.FileName?.Contains('\'') ?? false))) { return _Error("filechars", "File names cannot contain single quotes."); }
		if(Files.Where(m => m.FileName is not null).GroupBy(m => m.FileName!, StringComparer.OrdinalIgnoreCase).Any(m => m.Count() > 1)) { return _Error("filetwice", "Each file can only be listed once."); }
		if(Files.Any(m => (!m.Exists) && (m.Size is null) && (!ManagedFiles))) { return _Error("size", "Enter the size of each new file."); }
		if(Files.Any(m => (m.Size <= 0) || (m.Next <= 0) || (m.MaxSize <= 0))) { return _Error("sizes", "Sizes must be greater than 0."); }
		if(Files.Any(m => m.AutoExtend && (m.MaxSize is long max) && (m.Size is long size) && (max < size))) { return _Error("maxsize", "The largest size cannot be less than the size."); }
		return null;
	}


	/// <summary>Gets the statements that create the tablespace or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new tablespace.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks>An offline or read-only tablespace is brought online first, files are added and changed, then removed, the
	///          status is set and the tablespace is renamed last.</remarks>
	public IReadOnlyList<string> GetStatements(OracleTablespaceDefinition? original)
	{
		List<string> rval = [];
		string file = ((Contents == TEMPORARY) ? "TEMPFILE" : "DATAFILE");

		if(original is null)
		{
			string kind = ((Bigfile is bool big) ? (big ? "BIGFILE " : "SMALLFILE ") : string.Empty) + Contents switch { TEMPORARY => "TEMPORARY ", UNDO => "UNDO ", _ => string.Empty };
			rval.Add("CREATE " + kind + "TABLESPACE " + QuotedName + "\n    " + file + " " + string.Join(",\n        ", Files.Select(m => m._Specification())) +
					 (((Contents == PERMANENT) && (!Logging)) ? "\n    NOLOGGING" : string.Empty));
			rval.AddRange(_StatusChanges(ONLINE, Status).Select(m => "ALTER TABLESPACE " + QuotedName + " " + m));
			return rval;
		}

		string alter = ("ALTER TABLESPACE " + original.QuotedName + " ");
		bool online = (Status != original.Status) && (original.Status != ONLINE);
		if(online) { rval.AddRange(_StatusChanges(original.Status, ONLINE).Select(m => alter + m)); }

		foreach(OracleDataFile i in Files)
		{
			if(original.Files.FirstOrDefault(m => i.Exists && string.Equals(m.FileName, i.FileName, StringComparison.Ordinal)) is not OracleDataFile o)
			{
				rval.Add(alter + "ADD " + file + " " + i._Specification());
				continue;
			}
			string target = ("ALTER DATABASE " + file + " " + OracleCatalog._Literal(o.FileName!) + " ");
			if((i.Size is long size) && (size != o.Size)) { rval.Add(target + "RESIZE " + OracleSecurity.FormatSize(size)); }
			if((i.AutoExtend != o.AutoExtend) || (i.AutoExtend && ((i.Next != o.Next) || (i.MaxSize != o.MaxSize)))) { rval.Add(target + i._AutoExtend()); }
		}
		foreach(OracleDataFile i in original.Files.Where(m => !Files.Any(n => n.Exists && string.Equals(n.FileName, m.FileName, StringComparison.Ordinal))))
		{
			rval.Add(alter + "DROP " + file + " " + OracleCatalog._Literal(i.FileName!));
		}

		if((Contents == PERMANENT) && (Logging != original.Logging)) { rval.Add(alter + (Logging ? "LOGGING" : "NOLOGGING")); }
		rval.AddRange(_StatusChanges(online ? ONLINE : original.Status, Status).Select(m => alter + m));
		if(Name != original.Name) { rval.Add(alter + "RENAME TO " + QuotedName); }
		return rval;
	}
}
