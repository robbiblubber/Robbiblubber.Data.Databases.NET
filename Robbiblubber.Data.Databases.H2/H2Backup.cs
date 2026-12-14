namespace Robbiblubber.Data.Databases.H2;

using System.Data.Common;



/// <summary>This class backs up H2 databases with <c>BACKUP TO</c> of H2.</summary>
/// <remarks><para>The backup is a ZIP file with the database files: a consistent copy, also while the database is in use. H2 writes
///          it on the computer that runs the database: for a database file, the computer of the Java host; for a server, the
///          computer of the H2 server. H2 creates missing directories and replaces an existing file; a relative path is relative
///          to the working directory of that process.</para>
///          <para>Only persistent databases can be backed up, not in-memory databases. A backup is restored with the database
///          closed, by unpacking the ZIP file or with <c>org.h2.tools.Restore</c>.</para></remarks>
public sealed class H2Backup
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly H2Catalog _Catalog;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the database.</param>
	/// <exception cref="ArgumentException">Thrown when the catalog is not an H2 catalog.</exception>
	public H2Backup(ICatalog catalog)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		_Catalog = ((catalog as H2Catalog) ?? throw new ArgumentException("The catalog is not an H2 catalog.", nameof(catalog)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public ICatalog Catalog
	{
		get { return _Catalog; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of the database files, from <c>DATABASE_PATH()</c>.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the directory and the name of the database without extension, as the computer that runs the database sees
	///          it; NULL for an in-memory database.</returns>
	public async Task<string?> GetDatabasePathAsync(CancellationToken cancellationToken = default)
	{
		List<_H2Row> rows = await _Catalog._QueryAsync("SELECT DATABASE_PATH() AS P", cancellationToken).ConfigureAwait(false);
		return rows.FirstOrDefault()?._Text("P");
	}


	/// <summary>Backs up the database into a ZIP file.</summary>
	/// <param name="file">File on the computer that runs the database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <exception cref="ArgumentException">Thrown when the file name is empty.</exception>
	/// <exception cref="DbException">Thrown when H2 cannot write the backup, for example for an in-memory database.</exception>
	public async Task BackupAsync(string file, CancellationToken cancellationToken = default)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(file);

		await _Catalog.UseConnectionAsync(async (connection, n) =>
		{
			await using DbCommand cmd = connection.CreateCommand();
			cmd.CommandText = "BACKUP TO " + H2Catalog._Literal(file.Trim());
			cmd.CommandTimeout = 0;
			await cmd.ExecuteNonQueryAsync(n).ConfigureAwait(false);
		}, cancellationToken).ConfigureAwait(false);
	}
}
