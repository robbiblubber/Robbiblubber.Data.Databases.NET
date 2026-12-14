namespace Robbiblubber.Data.Databases.Remote;

using Robbiblubber.Localization;



/// <summary>This class implements a provider for any database with a JDBC driver.</summary>
/// <remarks><para>The provider starts the Java host of <c>Robbiblubber.Data.Remote</c> (<c>rqhost.jar</c>, delivered with the
///          provider) and lets it open the JDBC URL (<see cref="Url"/>). Host, Java runtime and driver configuration are described
///          with <see cref="JdbcProviderBase"/>. SQLite works without configuration.</para>
///          <para>Everything else, recognition, guests, profile and generic catalog, is described with
///          <see cref="RemoteProviderBase"/>.</para></remarks>
public sealed class JdbcProvider: JdbcProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public JdbcProvider(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the JDBC URL, for example <c>jdbc:postgresql://localhost:5432/shop</c>.</summary>
	[DbSetting("remote:setting.url", "JDBC URL", Order = 100,
			   Description = "For example jdbc:postgresql://localhost:5432/shop or jdbc:sqlite:C:/Data/shop.db.")]
	public string Url
	{
		get; set;
	} = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] RemoteProviderBase                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <exception cref="InvalidOperationException">Thrown when <see cref="Url"/> is empty.</exception>
	protected override string _GetTarget()
	{
		if(Url.Trim().Length == 0) { throw new InvalidOperationException("remote:error.nourl".LookUp("Enter a JDBC URL.")); }
		return Url.Trim();
	}
}
