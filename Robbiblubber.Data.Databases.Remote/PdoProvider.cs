namespace Robbiblubber.Data.Databases.Remote;

using Robbiblubber.Data.Remote;
using Robbiblubber.Data.Remote.Client;
using Robbiblubber.Localization;



/// <summary>This class implements a provider for any database with a PDO driver of a local PHP installation.</summary>
/// <remarks><para>The provider starts the PHP host of <c>Robbiblubber.Data.Remote</c> (<c>rqhost-php/rqhost.php</c>, delivered with
///          the provider) with <see cref="Php"/> and lets it open the PDO DSN (<see cref="Dsn"/>). The host serves all
///          connections with the same command line; it ends when the last connection is closed.</para>
///          <para>Without a configuration the host enables every PDO driver of the PHP installation. A configuration
///          (<see cref="HostConfig"/>, by default <c>rqhost.config.php</c> next to the options file if it exists) can restrict
///          and set up the drivers.</para>
///          <para>Everything else, recognition, guests, profile and generic catalog, is described with
///          <see cref="RemoteProviderBase"/>.</para></remarks>
public sealed class PdoProvider: RemoteProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the directory of the PHP host next to the provider assembly.</summary>
	public const string HOST_DIRECTORY = "rqhost-php";

	/// <summary>File name of the PHP host.</summary>
	public const string HOST_SCRIPT = "rqhost.php";

	/// <summary>File name of the configuration of the PHP host.</summary>
	public const string HOST_CONFIG = "rqhost.config.php";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public PdoProvider(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the PDO driver name of a DSN.</summary>
	/// <param name="dsn">DSN.</param>
	/// <returns>Returns the prefix in lower case, for example <c>pgsql</c>; NULL if the DSN has no prefix.</returns>
	internal static string? _GetPrefix(string dsn)
	{
		string d = dsn.Trim();
		int n = d.IndexOf(':');
		if(n <= 0) { return null; }

		string rval = d[..n].Trim();
		return (((rval.Length == 0) || rval.Any(char.IsWhiteSpace)) ? null : rval.ToLowerInvariant());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of the PHP host that is used.</summary>
	/// <returns>Returns the full path.</returns>
	internal string _GetHostScript()
	{
		return Path.GetFullPath((HostScript.Trim().Length > 0) ? HostScript.Trim() : DefaultHostScript);
	}


	/// <summary>Gets the path of the configuration of the host that is used.</summary>
	/// <returns>Returns the full path; NULL to let the host run without configuration.</returns>
	internal string? _GetHostConfig()
	{
		if(HostConfig.Trim().Length > 0) { return Path.GetFullPath(HostConfig.Trim()); }

		string own = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(DbOptionsStore.FileName)) ?? string.Empty, HOST_CONFIG);
		return (File.Exists(own) ? Path.GetFullPath(own) : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the path of the PHP host that is delivered with the provider.</summary>
	public static string DefaultHostScript
	{
		get
		{
			string? dir = Path.GetDirectoryName(typeof(PdoProvider).Assembly.Location);
			return Path.Combine((string.IsNullOrEmpty(dir) ? AppContext.BaseDirectory : dir), HOST_DIRECTORY, HOST_SCRIPT);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the PDO DSN, for example <c>pgsql:host=localhost;dbname=shop</c>.</summary>
	[DbSetting("remote:setting.dsn", "PDO DSN", Order = 100,
			   Description = "For example pgsql:host=localhost;dbname=shop or sqlite:C:/Data/shop.db.")]
	public string Dsn
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the PHP interpreter.</summary>
	/// <remarks><c>php</c> uses the interpreter on the path. The host needs PHP 8.2 or later.</remarks>
	[DbSetting("remote:setting.php", "PHP interpreter", Order = 850, Editor = DbSettingEditor.FILE, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "php uses the interpreter on the path. PHP 8.2 or later.")]
	public string Php
	{
		get; set;
	} = "php";


	/// <summary>Gets or sets further options of the PHP interpreter, for example <c>-d extension=pdo_pgsql</c>.</summary>
	/// <remarks>Options with spaces are enclosed in double quotes.</remarks>
	[DbSetting("remote:setting.phpoptions", "PHP options", Order = 855, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "For example -d extension=pdo_pgsql or -c C:/PHP/php.ini.")]
	public string PhpOptions
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the path of the PHP host; empty for the host that is delivered with the provider
	///          (<see cref="DefaultHostScript"/>).</summary>
	[DbSetting("remote:setting.hostscript", "Host (rqhost.php)", Order = 860, Editor = DbSettingEditor.FILE, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "Empty for the host delivered with the provider.")]
	public string HostScript
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the path of the configuration of the host; empty for <c>rqhost.config.php</c> next to the options file
	///          if it exists, otherwise none.</summary>
	[DbSetting("remote:setting.phphostconfig", "Host configuration", Order = 870, Editor = DbSettingEditor.FILE, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "Empty for rqhost.config.php next to the options file if it exists. Without configuration every PDO driver of PHP is available.")]
	public string HostConfig
	{
		get; set;
	} = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] RemoteProviderBase                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks><c>php [options] rqhost.php --stdio [--config file]</c>.</remarks>
	protected override void _SetHost(RemoteConnectionStringBuilder builder)
	{
		List<string> args = [..new RemoteConnectionStringBuilder() { Arguments = PhpOptions }.GetArgumentList(), _GetHostScript(), "--stdio"];
		if(_GetHostConfig() is string config) { args.AddRange(["--config", config]); }

		builder.Command = ((Php.Trim().Length > 0) ? Php.Trim() : "php");
		builder.Arguments = RemoteConnectionStringBuilder.JoinArguments(args);
	}


	/// <inheritdoc/>
	/// <exception cref="InvalidOperationException">Thrown when <see cref="Dsn"/> is empty.</exception>
	protected override string _GetTarget()
	{
		if(Dsn.Trim().Length == 0) { throw new InvalidOperationException("remote:error.nodsn".LookUp("Enter a PDO DSN.")); }
		return Dsn.Trim();
	}


	/// <inheritdoc/>
	/// <remarks>Explains how a PDO driver the PHP installation does not have is enabled.</remarks>
	protected override string? _GetOpenHint(RemoteDbException exception)
	{
		if((exception.Class != RemoteErrorClass.HOST) || (!exception.Message.StartsWith("No driver", StringComparison.Ordinal))) { return null; }

		string name = (_GetPrefix(Dsn) ?? Dsn.Trim());
		if(_GetHostConfig() is string config)
		{
			return "remote:error.nopdoconfig".LookUp("The host has no PDO driver for \"$NAME\": enable the PHP extension pdo_$NAME and the driver in $FILE.",
													 ("NAME", name), ("FILE", config));
		}
		return "remote:error.nopdo".LookUp("PHP has no PDO driver for \"$NAME\": enable the extension pdo_$NAME in php.ini (php --ini shows the file).",
										   ("NAME", name));
	}


	/// <inheritdoc/>
	/// <remarks>Returns the PDO driver name of the DSN, for example <c>pgsql</c>.</remarks>
	protected override string? _GetDriverName(string target)
	{
		return _GetPrefix(target);
	}
}
