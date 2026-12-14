namespace Robbiblubber.Data.Databases;



/// <summary>Providers implement this interface to say if they can do something that depends on their driver, so that commands,
///          actions and editors that need it are not offered.</summary>
/// <remarks><para>The keys are defined by the provider that checks them, for example in a static class of constants of the
///          provider (<c>PostgreSqlCapabilities.NOTIFICATIONS</c>). A provider answers TRUE for keys it does not know, so code
///          asks only for the capabilities of the provider it was written for.</para>
///          <para>A provider that works as guest on the connection of another provider (<see cref="IDbGuestProvider"/>) answers
///          FALSE for what needs its own driver. <see cref="DbProviderBase"/> supports everything.</para>
///          <para>Use <see cref="DbCapabilities.Supports(IDbProvider?, string)"/> to ask any provider.</para></remarks>
public interface IDbCapabilities
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the provider has a capability.</summary>
	/// <param name="capability">Key of the capability.</param>
	/// <returns>Returns TRUE if the provider has the capability or does not know the key, otherwise returns FALSE.</returns>
	public bool Supports(string capability);
}
