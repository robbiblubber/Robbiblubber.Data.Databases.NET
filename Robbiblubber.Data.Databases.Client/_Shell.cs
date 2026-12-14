namespace Robbiblubber.Data.Databases.Client;

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class starts the shell (rqsh) in a console window of its own.</summary>
/// <remarks><para>The shell is expected in the application directory. A connection of a connection file is passed as the file
///          and the path of the connection; the shell asks for the secret of a locked file. An ad-hoc connection is passed with
///          its provider and its settings (<see cref="DbProviderSetting.GetInvariantTexts"/>, one <c>--set</c> per element of an
///          array), without secret settings, which the shell asks for. Secrets are never passed on the
///          command line.</para>
///          <para>The bind variables and the transaction mode are passed in a temporary script that the shell executes first and
///          then deletes (<c>--init</c>, <c>--delete-init</c>).</para></remarks>
[SupportedOSPlatform("windows")]
internal static class _Shell
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>File name of the shell.</summary>
	private const string _FILE_NAME = "rqsh.exe";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the path of the shell in the application directory.</summary>
	internal static string _Path
	{
		get { return Path.Combine(AppContext.BaseDirectory, _FILE_NAME); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the path of a connection in its connection file, as the shell expects it: the names of the folders and the
	///          connection, separated by slashes.</summary>
	/// <param name="connection">Connection.</param>
	/// <returns>Returns the path.</returns>
	internal static string _GetConnectionPath(IDbProvider connection)
	{
		List<string> rval = [connection.Name];

		for(ConnectionFolder? i = connection.Parent; (i is not null) && (i.Parent is not null); i = i.Parent) { rval.Insert(0, i.Name); }
		return string.Join('/', rval);
	}


	/// <summary>Gets the command line arguments of the shell.</summary>
	/// <param name="connection">Connection, NULL to start the shell without a connection.</param>
	/// <param name="initFile">Script the shell executes first and deletes, NULL for none.</param>
	/// <returns>Returns the arguments.</returns>
	internal static List<string> _GetArguments(IDbProvider? connection, string? initFile)
	{
		List<string> rval = [];

		if(connection?.Parent is ConnectionFolder folder)
		{
			rval.Add(folder.File.Path);
			rval.Add(_GetConnectionPath(connection));
		}
		else if(connection is not null)
		{
			rval.Add("--provider");
			rval.Add(connection.Descriptor.Key);
			foreach(DbProviderSetting i in connection.Descriptor.Settings.Where(m => !m.IsSecret))
			{
				foreach(string j in i.GetInvariantTexts(connection))
				{
					rval.Add("--set");
					rval.Add(i.Name + "=" + j);
				}
			}
		}

		if(Locale.Current is Locale locale)
		{
			rval.Add("--lang");
			rval.Add(locale.Key);
		}
		if(initFile is not null)
		{
			rval.Add("--init");
			rval.Add(initFile);
			rval.Add("--delete-init");
		}
		return rval;
	}


	/// <summary>Gets the script that passes the bind variables and the transaction mode to the shell.</summary>
	/// <param name="language">Language of the connection.</param>
	/// <param name="variables">Bind variables.</param>
	/// <param name="mode">Transaction mode.</param>
	/// <returns>Returns the script, empty if there is nothing to pass.</returns>
	internal static string _GetInitScript(ISqlLanguage language, IEnumerable<SqlBindVariable> variables, SqlTransactionMode mode)
	{
		StringBuilder rval = new();
		string prefix = language.ClientCommandPrefix;

		foreach(SqlBindVariable i in variables) { rval.Append(prefix).Append("set ").Append(i.Name).Append(" = ").Append(language.FormatLiteral(i.Value)).Append('\n'); }
		if(mode == SqlTransactionMode.MANUAL) { rval.Append(prefix).Append("transactions on\n"); }

		return rval.ToString();
	}


	/// <summary>Starts the shell in a console window of its own.</summary>
	/// <param name="owner">Window that shows errors.</param>
	/// <param name="connection">Connection, NULL to start the shell without a connection.</param>
	/// <param name="variables">Bind variables that are passed, NULL for none.</param>
	/// <param name="mode">Transaction mode that is passed.</param>
	/// <returns>Returns TRUE if the shell has been started, FALSE if it is missing or could not be started; an error has been
	///          shown.</returns>
	internal static bool _Start(IWin32Window owner, IDbProvider? connection, SqlBindVariables? variables, SqlTransactionMode mode)
	{
		string path = _Path;
		if(!File.Exists(path))
		{
			_Program._ShowError(owner, "rqoon:shell.notfound".LookUp("The shell (rqsh) was not found in $DIR.", ("DIR", AppContext.BaseDirectory)));
			return false;
		}

		string? initFile = null;
		try
		{
			if(connection is not null)
			{
				string script = _GetInitScript(connection.Language, variables?.ToList() ?? [], mode);
				if(script.Length > 0)
				{
					string dir = Path.Combine(Path.GetTempPath(), "rqoon");
					Directory.CreateDirectory(dir);
					initFile = Path.Combine(dir, "rqsh-" + Guid.NewGuid().ToString("N") + ".sql");
					File.WriteAllText(initFile, script, new UTF8Encoding(false));
				}
			}

			ProcessStartInfo info = new(path) { UseShellExecute = false, WorkingDirectory = _GetWorkingDirectory(connection) };
			foreach(string i in _GetArguments(connection, initFile)) { info.ArgumentList.Add(i); }

			using Process? process = Process.Start(info);
			return true;
		}
		catch(Exception ex) when (ex is Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
		{
			if(initFile is not null)
			{
				try
				{
					File.Delete(initFile);
				}
				catch(Exception) {}
			}
			_Program._ShowError(owner, "rqoon:shell.failed".LookUp("The shell could not be started: $MESSAGE", ("MESSAGE", ex.Message)));
			return false;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the working directory of the shell: the directory of the connection file, otherwise the profile of the
	///          user.</summary>
	/// <param name="connection">Connection, NULL for none.</param>
	/// <returns>Returns the directory.</returns>
	private static string _GetWorkingDirectory(IDbProvider? connection)
	{
		string? rval = ((connection?.Parent is ConnectionFolder folder) ? Path.GetDirectoryName(folder.File.Path) : null);
		return (string.IsNullOrEmpty(rval) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : rval);
	}
}
