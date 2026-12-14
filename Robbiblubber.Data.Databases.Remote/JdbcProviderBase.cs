namespace Robbiblubber.Data.Databases.Remote;

using Robbiblubber.Data.Remote;
using Robbiblubber.Data.Remote.Client;
using Robbiblubber.Localization;



/// <summary>This class is the base class of providers that reach their database through the Java host of
///          <c>Robbiblubber.Data.Remote</c> and a JDBC driver.</summary>
/// <remarks><para>The provider starts the Java host (<c>rqhost.jar</c>, delivered with the provider) with <see cref="Java"/> and
///          lets it open the JDBC URL a derived provider builds (<see cref="RemoteProviderBase._GetTarget"/>). The host serves all
///          connections of the providers with the same command line; it ends when the last connection is closed.</para>
///          <para>The JDBC drivers are configured in the configuration of the host (<see cref="HostConfig"/>): by default
///          <c>rqhost.config</c> next to the options file if it exists, otherwise <c>rqhost.config</c> next to
///          <c>rqhost.jar</c>. Driver jars can be given there or put into a <c>drivers</c> directory next to the configuration
///          or next to <c>rqhost.jar</c>.</para></remarks>
public abstract class JdbcProviderBase: RemoteProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>File name of the Java host.</summary>
	public const string HOST_JAR = "rqhost.jar";

	/// <summary>File name of the configuration of the Java host.</summary>
	public const string HOST_CONFIG = "rqhost.config";

	/// <summary>Name of the directory for driver jars next to the host or its configuration.</summary>
	public const string DRIVERS_DIRECTORY = "drivers";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	protected JdbcProviderBase(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the subprotocol of a JDBC URL.</summary>
	/// <param name="url">JDBC URL.</param>
	/// <returns>Returns the subprotocol in lower case, for example <c>postgresql</c>; NULL if the URL is no JDBC URL.</returns>
	internal static string? _GetSubprotocol(string url)
	{
		string u = url.Trim();
		if(!u.StartsWith("jdbc:", StringComparison.OrdinalIgnoreCase)) { return null; }

		int n = u.IndexOf(':', 5);
		string rval = ((n < 0) ? u[5..] : u[5..n]).Trim();
		return ((rval.Length == 0) ? null : rval.ToLowerInvariant());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if an error of the host says that it has no driver for the URL.</summary>
	/// <param name="exception">Error.</param>
	/// <returns>Returns TRUE if the driver is missing, otherwise returns FALSE.</returns>
	protected static bool _IsMissingDriver(RemoteDbException exception)
	{
		ArgumentNullException.ThrowIfNull(exception);
		return ((exception.Class == RemoteErrorClass.HOST) && exception.Message.StartsWith("No driver", StringComparison.Ordinal));
	}


	/// <summary>Gets the directory next to the host that driver jars can be copied into.</summary>
	/// <returns>Returns the full path of the <c>drivers</c> directory next to <c>rqhost.jar</c>.</returns>
	protected string _GetDriversDirectory()
	{
		return Path.Combine((Path.GetDirectoryName(_GetHostJar()) ?? string.Empty), DRIVERS_DIRECTORY);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of the Java host that is used.</summary>
	/// <returns>Returns the full path.</returns>
	internal string _GetHostJar()
	{
		return Path.GetFullPath((HostJar.Trim().Length > 0) ? HostJar.Trim() : DefaultHostJar);
	}


	/// <summary>Gets the path of the configuration of the host that is used.</summary>
	/// <returns>Returns the full path; NULL to let the host use <c>rqhost.config</c> next to <c>rqhost.jar</c>.</returns>
	internal string? _GetHostConfig()
	{
		if(HostConfig.Trim().Length > 0) { return Path.GetFullPath(HostConfig.Trim()); }

		string own = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(DbOptionsStore.FileName)) ?? string.Empty, HOST_CONFIG);
		return (File.Exists(own) ? Path.GetFullPath(own) : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of the Java host that is delivered with the provider.</summary>
	public static string DefaultHostJar
	{
		get
		{
			string? dir = Path.GetDirectoryName(typeof(JdbcProviderBase).Assembly.Location);
			return Path.Combine((string.IsNullOrEmpty(dir) ? AppContext.BaseDirectory : dir), HOST_JAR);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the Java runtime.</summary>
	/// <remarks><c>java</c> uses the runtime on the path. The host needs Java 21 or later.</remarks>
	[DbSetting("remote:setting.java", "Java runtime", Order = 850, Editor = DbSettingEditor.FILE, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "java uses the runtime on the path. Java 21 or later.")]
	public string Java
	{
		get; set;
	} = "java";


	/// <summary>Gets or sets further options of the Java runtime, for example <c>-Xmx512m</c>.</summary>
	/// <remarks>Options with spaces are enclosed in double quotes.</remarks>
	[DbSetting("remote:setting.javaoptions", "Java options", Order = 855, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "For example -Xmx512m.")]
	public string JavaOptions
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the path of the Java host; empty for the host that is delivered with the provider
	///          (<see cref="DefaultHostJar"/>).</summary>
	[DbSetting("remote:setting.hostjar", "Host (rqhost.jar)", Order = 860, Editor = DbSettingEditor.FILE, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "Empty for the host delivered with the provider.")]
	public string HostJar
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the path of the configuration of the host; empty for <c>rqhost.config</c> next to the options file
	///          if it exists, otherwise next to <c>rqhost.jar</c>.</summary>
	[DbSetting("remote:setting.hostconfig", "Host configuration", Order = 870, Editor = DbSettingEditor.FILE, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "Empty for rqhost.config next to the options file if it exists, otherwise next to rqhost.jar. JDBC drivers are configured there.")]
	public string HostConfig
	{
		get; set;
	} = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] RemoteProviderBase                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks><c>java [options] -jar rqhost.jar --stdio [--config file]</c>.</remarks>
	protected override void _SetHost(RemoteConnectionStringBuilder builder)
	{
		List<string> args = [..new RemoteConnectionStringBuilder() { Arguments = JavaOptions }.GetArgumentList(), "-jar", _GetHostJar(), "--stdio"];
		if(_GetHostConfig() is string config) { args.AddRange(["--config", config]); }

		builder.Command = ((Java.Trim().Length > 0) ? Java.Trim() : "java");
		builder.Arguments = RemoteConnectionStringBuilder.JoinArguments(args);
	}


	/// <inheritdoc/>
	/// <remarks>Explains where a driver the host does not know is configured.</remarks>
	protected override string? _GetOpenHint(RemoteDbException exception)
	{
		if(!_IsMissingDriver(exception)) { return null; }

		string name;
		try
		{
			string target = _GetTarget();
			name = (_GetSubprotocol(target) ?? target);
		}
		catch(InvalidOperationException) { name = "?"; }

		string home = (Path.GetDirectoryName(_GetHostJar()) ?? string.Empty);
		string config = (_GetHostConfig() ?? Path.Combine(home, HOST_CONFIG));
		return "remote:error.nodriver".LookUp("The host has no JDBC driver for \"$NAME\": copy its jars into $DIR or configure it in $FILE.",
											  ("NAME", name), ("DIR", _GetDriversDirectory()), ("FILE", config));
	}


	/// <inheritdoc/>
	/// <remarks>Returns the subprotocol of the JDBC URL, for example <c>postgresql</c>.</remarks>
	protected override string? _GetDriverName(string target)
	{
		return _GetSubprotocol(target);
	}
}
