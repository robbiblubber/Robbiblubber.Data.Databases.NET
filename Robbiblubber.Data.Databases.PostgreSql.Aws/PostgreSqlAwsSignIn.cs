namespace Robbiblubber.Data.Databases.PostgreSql.Aws;

using System.Collections.Concurrent;
using System.Text.RegularExpressions;

using Amazon;
using Amazon.RDS.Util;
using Amazon.Runtime;
using Amazon.Runtime.CredentialManagement;
using Amazon.Runtime.Credentials;

using Npgsql;

using Robbiblubber.Localization;



/// <summary>This class signs in to Amazon RDS and Aurora PostgreSQL with an IAM authentication token
///          (<see cref="PostgreSqlAuthentication.AWS_IAM"/>).</summary>
/// <remarks><para>The password of a connection is an authentication token that is signed with the AWS credentials of
///          <see cref="PostgreSqlProvider.AwsProfile"/>, or with the default credentials of AWS. The token is valid for
///          15 minutes; it is kept for 10 minutes per host, port, user, region and profile.</para>
///          <para>The region is <see cref="PostgreSqlProvider.AwsRegion"/>, or is taken from the host name of RDS
///          (<c>….eu-central-1.rds.amazonaws.com</c>). Profiles with AWS IAM Identity Center (SSO) need a valid sign-in of the
///          AWS CLI (<c>aws sso login</c>).</para>
///          <para>The database user needs the role <c>rds_iam</c>, and SSL should be used.</para></remarks>
public sealed partial class PostgreSqlAwsSignIn: IPostgreSqlSignIn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Time a token is kept.</summary>
	private static readonly TimeSpan _KEEP = TimeSpan.FromMinutes(10);

	/// <summary>Tokens by their keys.</summary>
	private static readonly ConcurrentDictionary<string, (string Token, DateTimeOffset Created)> _Tokens = new();

	/// <summary>Credentials by their profiles; the empty name stands for the default credentials.</summary>
	private static readonly ConcurrentDictionary<string, AWSCredentials> _Credentials = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Function that gets the credentials for a provider.</summary>
	private readonly Func<PostgreSqlProvider, AWSCredentials> _Factory;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public PostgreSqlAwsSignIn(): this(GetCredentials)
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="factory">Function that gets the credentials for a provider, for example for tests.</param>
	public PostgreSqlAwsSignIn(Func<PostgreSqlProvider, AWSCredentials> factory)
	{
		ArgumentNullException.ThrowIfNull(factory);
		_Factory = factory;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the expression of host names of RDS.</summary>
	/// <returns>Returns the expression.</returns>
	[GeneratedRegex(@"\.(?<region>[a-z]{2}(?:-[a-z]+)+-\d+)\.rds\.amazonaws\.com(?:\.cn)?\.?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
	private static partial Regex _RdsHost();


	/// <summary>Gets the name of the way of signing in.</summary>
	/// <returns>Returns the name.</returns>
	private static string _Name()
	{
		return "postgresql:setting.authentication.aws_iam".LookUp("AWS IAM");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the region of the server.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the system name of the region, for example <c>eu-central-1</c>; NULL if it is not set and the host name
	///          is not one of RDS.</returns>
	public static string? GetRegion(PostgreSqlProvider provider)
	{
		ArgumentNullException.ThrowIfNull(provider);

		if(provider.AwsRegion.Trim().Length > 0) { return provider.AwsRegion.Trim().ToLowerInvariant(); }

		Match m = _RdsHost().Match(provider.Host.Trim());
		return (m.Success ? m.Groups["region"].Value.ToLowerInvariant() : null);
	}


	/// <summary>Gets the AWS credentials for the settings of a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the credentials of the profile, or the default credentials if no profile is set.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the profile does not exist or there are no credentials.</exception>
	public static AWSCredentials GetCredentials(PostgreSqlProvider provider)
	{
		ArgumentNullException.ThrowIfNull(provider);

		string profile = provider.AwsProfile.Trim();
		return _Credentials.GetOrAdd(profile, m =>
		{
			if(m.Length > 0)
			{
				if(new CredentialProfileStoreChain().TryGetAWSCredentials(m, out AWSCredentials? rval)) { return rval; }
				throw new InvalidOperationException("postgresql:signin.error.awsprofile".LookUp("The AWS profile $profile was not found.", ("profile", m)));
			}

			try { return DefaultAWSCredentialsIdentityResolver.GetCredentials(); }
			catch(AmazonClientException ex)
			{
				throw new InvalidOperationException("postgresql:signin.error.failed".LookUp("Signing in with $name failed: $message", ("name", _Name()), ("message", ex.Message)), ex);
			}
		});
	}


	/// <summary>Forgets all credentials and tokens.</summary>
	public static void Reset()
	{
		_Tokens.Clear();
		_Credentials.Clear();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IPostgreSqlSignIn                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the way of signing in that this class implements.</summary>
	public PostgreSqlAuthentication Authentication
	{
		get { return PostgreSqlAuthentication.AWS_IAM; }
	}


	/// <summary>Gets the password for a connection: an IAM authentication token of RDS.</summary>
	/// <param name="provider">Provider with the settings of the connection.</param>
	/// <param name="settings">Settings of the connection that is opened.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the authentication token.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the settings are incomplete or no token can be obtained.</exception>
	public async ValueTask<string> GetPasswordAsync(PostgreSqlProvider provider, NpgsqlConnectionStringBuilder settings, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(provider);

		if(string.IsNullOrWhiteSpace(settings.Username))
		{
			throw new InvalidOperationException("postgresql:signin.error.username".LookUp("Signing in with $name needs a user name.", ("name", _Name())));
		}
		string region = (GetRegion(provider) ?? throw new InvalidOperationException("postgresql:signin.error.awsregion".LookUp("The AWS region is missing; it cannot be taken from the host name.")));
		string host = (settings.Host ?? string.Empty).Trim();
		int port = ((settings.Port > 0) ? settings.Port : PostgreSqlProvider.DEFAULT_PORT);
		string user = settings.Username.Trim();

		string key = string.Join("\n", host.ToLowerInvariant(), port, user, region, provider.AwsProfile.Trim());
		if(_Tokens.TryGetValue(key, out (string Token, DateTimeOffset Created) t) && (DateTimeOffset.UtcNow - t.Created < _KEEP)) { return t.Token; }

		try
		{
			string token = await RDSAuthTokenGenerator.GenerateAuthTokenAsync(_Factory(provider), RegionEndpoint.GetBySystemName(region), host, port, user).ConfigureAwait(false);
			_Tokens[key] = (token, DateTimeOffset.UtcNow);
			return token;
		}
		catch(AmazonClientException ex)
		{
			throw new InvalidOperationException("postgresql:signin.error.failed".LookUp("Signing in with $name failed: $message", ("name", _Name()), ("message", ex.Message)), ex);
		}
	}
}
