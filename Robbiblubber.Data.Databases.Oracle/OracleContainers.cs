namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;



/// <summary>This class holds the containers of a container database that the session can switch to, as
///          <see cref="OracleServerItem.LoadContainersAsync"/> has read them.</summary>
/// <remarks>Switching needs a common user with the privilege <c>SET CONTAINER</c>. The containers come from <c>V$CONTAINERS</c>,
///          which lists the pluggable databases only for users with access to <c>V$</c> views and container data of all
///          containers (<c>CONTAINER_DATA</c>); the current container and, for users who can switch, <c>CDB$ROOT</c> are
///          always listed.</remarks>
public sealed class OracleContainers
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the root container.</summary>
	public const string ROOT = "CDB$ROOT";

	/// <summary>Name of the seed, which cannot be used.</summary>
	public const string SEED = "PDB$SEED";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="current">Current container.</param>
	/// <param name="isContainerDatabase">Container database.</param>
	/// <param name="canSwitch">The session can switch.</param>
	/// <param name="names">Containers.</param>
	private OracleContainers(string current, bool isContainerDatabase, bool canSwitch, IReadOnlyList<string> names)
	{
		Current = current;
		IsContainerDatabase = isContainerDatabase;
		CanSwitch = canSwitch;
		Names = names;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the containers.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the containers.</returns>
	internal static async Task<OracleContainers> _ReadAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		string current = string.Empty;
		bool cdb = false, canSwitch = false;

		await using(DbCommand cmd = connection.CreateCommand())
		{
			cmd.CommandText = "SELECT SYS_CONTEXT('USERENV', 'CON_NAME'), SYS_CONTEXT('USERENV', 'CDB_NAME'), " +
							  "(SELECT COUNT(*) FROM session_privs WHERE privilege = 'SET CONTAINER') FROM DUAL";
			await using DbDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
			if(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
			{
				current = (re.IsDBNull(0) ? string.Empty : Convert.ToString(re.GetValue(0))!);
				cdb = (!re.IsDBNull(1));
				canSwitch = (cdb && (Convert.ToInt64(re.GetValue(2)) > 0));
			}
		}

		List<string> rval = [];
		if(canSwitch)
		{
			try
			{
				await using DbCommand cmd = connection.CreateCommand();
				cmd.CommandText = "SELECT name FROM v$containers ORDER BY con_id";
				await using DbDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
				while(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
				{
					if((!re.IsDBNull(0)) && (Convert.ToString(re.GetValue(0)) is string name) && (name != SEED)) { rval.Add(name); }
				}
			}
			catch(DbException) {}

			if(!rval.Contains(ROOT)) { rval.Insert(0, ROOT); }
		}
		if((current.Length > 0) && (!rval.Contains(current))) { rval.Add(current); }

		return new(current, cdb, canSwitch, rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the container of the session (<c>CON_NAME</c>); for a database that is no container database, its name.</summary>
	public string Current
	{
		get;
	}


	/// <summary>Gets if the database is a container database.</summary>
	public bool IsContainerDatabase
	{
		get;
	}


	/// <summary>Gets if the session can switch to another container: the database is a container database, and the user has
	///          the privilege <c>SET CONTAINER</c>.</summary>
	public bool CanSwitch
	{
		get;
	}


	/// <summary>Gets the containers: <c>CDB$ROOT</c> and the pluggable databases the user can see, without the seed, and the
	///          current container.</summary>
	public IReadOnlyList<string> Names
	{
		get;
	}
}
