namespace Robbiblubber.Data.Databases;

using System.Security.Cryptography;
using System.Text;



/// <summary>This class protects secrets of providers in unencrypted connection files with the Windows data protection API.</summary>
/// <remarks><para>Secrets are encrypted for the current Windows user (<see cref="DataProtectionScope.CurrentUser"/>), so only the
///          same user on the same machine (or with a roaming profile) can read them again.</para>
///          <para>On other platforms, secrets are not protected, and protected secrets cannot be read.</para></remarks>
internal static class _SecretProtection
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Element name of a protected secret.</summary>
	internal const string _ELEMENT = "dpapi";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Additional entropy.</summary>
	private static readonly byte[] _Entropy = Encoding.UTF8.GetBytes("Robbiblubber.Data.Databases.Secret");



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if secrets can be protected on this platform.</summary>
	internal static bool _IsAvailable
	{
		get { return OperatingSystem.IsWindows(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Protects a secret.</summary>
	/// <param name="value">Secret.</param>
	/// <returns>Returns the protected secret as base-64 text, NULL if secrets cannot be protected on this platform.</returns>
	internal static string? _Protect(string value)
	{
		if(!OperatingSystem.IsWindows()) { return null; }

		return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), _Entropy, DataProtectionScope.CurrentUser));
	}


	/// <summary>Reads a protected secret.</summary>
	/// <param name="data">Protected secret as base-64 text.</param>
	/// <returns>Returns the secret, NULL if it cannot be read, for example because it has been protected by another user.</returns>
	internal static string? _Unprotect(string data)
	{
		if(!OperatingSystem.IsWindows()) { return null; }

		try
		{
			return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(data), _Entropy, DataProtectionScope.CurrentUser));
		}
		catch(FormatException) { return null; }
		catch(CryptographicException) { return null; }
	}
}
