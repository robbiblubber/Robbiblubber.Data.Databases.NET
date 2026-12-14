namespace Robbiblubber.Data.Databases.Remote;

using System.Net;
using System.Security.Authentication;

using Robbiblubber.Data.Remote;
using Robbiblubber.Data.Remote.Client;
using Robbiblubber.Data.Remote.Codecs;
using Robbiblubber.Data.Remote.Transports;
using Robbiblubber.Localization;



/// <summary>This class implements a provider for databases behind an HTTP host of <c>Robbiblubber.Data.Remote</c>.</summary>
/// <remarks><para>The host runs on a server, for example the .NET host (<c>rqhost</c>), the Java host (<c>rqhost.jar</c>) or the PHP
///          host (<c>rqhost.php</c>) on a web server. The provider sends its requests to the endpoint (<see cref="Endpoint"/>)
///          with the bearer token of the host (<see cref="Token"/>) and lets the host open the target (<see cref="Target"/>);
///          an empty target leaves the choice to the host.</para>
///          <para>Everything else, recognition, guests, profile and generic catalog, is described with
///          <see cref="RemoteProviderBase"/>.</para></remarks>
public sealed class RemoteProvider: RemoteProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public RemoteProvider(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the endpoint of a setting.</summary>
	/// <param name="endpoint">Setting.</param>
	/// <returns>Returns the endpoint, NULL if the setting is no absolute http or https address.</returns>
	internal static Uri? _GetEndpoint(string endpoint)
	{
		if(!Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out Uri? rval)) { return null; }
		return (((rval.Scheme == Uri.UriSchemeHttp) || (rval.Scheme == Uri.UriSchemeHttps)) ? rval : null);
	}


	/// <summary>Gets the driver name of a target as the recognizers get it.</summary>
	/// <param name="target">Target.</param>
	/// <returns>Returns the subprotocol of a JDBC URL or the prefix of other targets, for example <c>postgresql</c> or
	///          <c>sqlite</c>; NULL if there is none.</returns>
	internal static string? _GetDriverNameOf(string target)
	{
		if(target.TrimStart().StartsWith("jdbc:", StringComparison.OrdinalIgnoreCase)) { return JdbcProvider._GetSubprotocol(target); }
		return PdoProvider._GetPrefix(target);
	}


	/// <summary>Gets the first exception of a type in the chain of inner exceptions.</summary>
	/// <typeparam name="T">Exception type.</typeparam>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns the exception, NULL if there is none.</returns>
	internal static T? _Find<T>(Exception? exception) where T: Exception
	{
		for(Exception? i = exception; i is not null; i = i.InnerException)
		{
			if(i is T rval) { return rval; }
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the values that <see cref="Codec"/> suggests.</summary>
	/// <returns>Returns the codec names.</returns>
	public static IReadOnlyList<string> GetCodecChoices()
	{
		return [MessagePackRemoteCodec.NAME, JsonRemoteCodec.NAME];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the endpoint of the host, for example <c>https://server/rq/</c>.</summary>
	[DbSetting("remote:setting.endpoint", "Endpoint", Order = 100,
			   Description = "Address of the host, for example https://server/rq/ or http://localhost:8080/.")]
	public string Endpoint
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the connection string the host opens, for example <c>pgsql:host=db;dbname=shop</c> for the PHP host;
	///          empty leaves the choice to the host.</summary>
	[DbSetting("remote:setting.target", "Target", Order = 110,
			   Description = "Connection string the host opens, for example sqlite:Data Source=shop.db (.NET), jdbc:postgresql://db/shop (Java) or pgsql:host=db;dbname=shop (PHP). Empty leaves the choice to the host.")]
	public string Target
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the bearer token of the host, empty for none.</summary>
	[DbSecret]
	[DbSetting("remote:setting.token", "Token", Order = 160,
			   Description = "Bearer token of the host, empty if the host needs none.")]
	public string Token
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the codec, empty for the default (<c>msgpack</c>).</summary>
	[DbSetting("remote:setting.codec", "Codec", Order = 850, Editor = DbSettingEditor.CHOICE, Choices = nameof(GetCodecChoices),
			   Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "msgpack (default) or json; json is easier to read when debugging.")]
	public string Codec
	{
		get; set;
	} = MessagePackRemoteCodec.NAME;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] RemoteProviderBase                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <exception cref="InvalidOperationException">Thrown when <see cref="Endpoint"/> is empty or no http or https address, or the
	///                                              codec is unknown.</exception>
	protected override void _SetHost(RemoteConnectionStringBuilder builder)
	{
		if(Endpoint.Trim().Length == 0) { throw new InvalidOperationException("remote:error.noendpoint".LookUp("Enter the endpoint of the host.")); }
		Uri endpoint = (_GetEndpoint(Endpoint) ??
						throw new InvalidOperationException("remote:error.badendpoint".LookUp("The endpoint is no http or https address: $URL", ("URL", Endpoint.Trim()))));

		string codec = Codec.Trim().ToLowerInvariant();
		if((codec.Length > 0) && (!GetCodecChoices().Contains(codec)))
		{
			throw new InvalidOperationException("remote:error.badcodec".LookUp("Unknown codec \"$NAME\": use msgpack or json.", ("NAME", Codec.Trim())));
		}

		builder.Endpoint = endpoint.AbsoluteUri;
		builder.Token = ((Token.Trim().Length > 0) ? Token.Trim() : null);
		builder.Codec = (((codec.Length > 0) && (codec != MessagePackRemoteCodec.NAME)) ? codec : null);
	}


	/// <inheritdoc/>
	/// <remarks>Returns <see cref="Target"/>, which may be empty.</remarks>
	protected override string _GetTarget()
	{
		return Target.Trim();
	}


	/// <inheritdoc/>
	/// <remarks>Explains the common failures: the host is not reachable, rejects the token, does not exist at the address, has a
	///          certificate that is not trusted, or has no default connection for an empty target.</remarks>
	protected override string? _GetOpenHint(RemoteDbException exception)
	{
		if(!exception.IsTransportFailure)
		{
			if((exception.Class == RemoteErrorClass.HOST) && exception.Message.StartsWith("No driver", StringComparison.Ordinal) && (Target.Trim().Length == 0))
			{
				return "remote:error.remotenotarget".LookUp("The host has no default connection: enter a target.");
			}
			return null;
		}

		if(_Find<AuthenticationException>(exception) is not null)
		{
			return "remote:error.remotecert".LookUp("The certificate of the host is not trusted: install it or the certificate of its issuer in Windows.");
		}

		switch(_Find<RemoteTransportException>(exception)?.StatusCode)
		{
			case HttpStatusCode.Unauthorized:
				return "remote:error.remote401".LookUp("The host rejected the token: check the token in the connection settings.");
			case HttpStatusCode.Forbidden:
				return "remote:error.remote403".LookUp("The host denied access: check its configuration.");
			case HttpStatusCode.NotFound:
			case HttpStatusCode.MethodNotAllowed:
				return "remote:error.remote404".LookUp("There is no host at $URL: check the path of the endpoint.", ("URL", Endpoint.Trim()));
			case null:
				break;
			default:
				return null;
		}

		if(_Find<HttpRequestException>(exception) is not null)
		{
			return "remote:error.remoteunreachable".LookUp("Check the address and that the host is running and reachable from this computer.");
		}
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>Returns the subprotocol of a JDBC URL or the prefix of other targets, for example <c>postgresql</c> or
	///          <c>sqlite</c>.</remarks>
	protected override string? _GetDriverName(string target)
	{
		return _GetDriverNameOf(target);
	}
}
