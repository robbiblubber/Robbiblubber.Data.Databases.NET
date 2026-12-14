namespace Robbiblubber.Data.Databases;



/// <summary>Providers that implement this interface can host a DBMS-specific provider as guest (see <see cref="IDbGuestProvider"/>).</summary>
/// <remarks><para>While a guest is attached, <see cref="IDbProvider.Catalog"/>, <see cref="IDbProvider.Language"/> and
///          <see cref="IDbProvider.CreateInterpreter"/> of the host return those of the guest.</para>
///          <para>The guest can change when the host is opened and recognizes another DBMS. User interfaces that keep an interpreter
///          or the language create them again on <see cref="GuestChanged"/>.</para></remarks>
public interface IDbHostProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the guest has changed.</summary>
	public event EventHandler? GuestChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the guest, NULL if the host works on its own.</summary>
	public IDbProvider? Guest { get; }


	/// <summary>Gets the product and version of the recognized database for display, for example <c>MariaDB 10.11.14</c>; NULL if
	///          no database has been recognized.</summary>
	public string? GuestProduct { get; }
}
