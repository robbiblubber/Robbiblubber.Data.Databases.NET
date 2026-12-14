namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Security.Cryptography;
using System.Text;



/// <summary>This class computes the password hashes that the servers of the MySQL family store, so that a new password is sent
///          as hash and not as text.</summary>
/// <remarks><para><c>mysql_native_password</c> stores <c>*</c> and the SHA-1 of the SHA-1 of the password in hexadecimal;
///          <c>caching_sha2_password</c> (MySQL) stores <c>$A$005$</c>, a salt of 20 characters and the SHA-256 crypt of the
///          password with 5000 rounds, as <c>crypt()</c> computes it, with the alphabet of crypt.</para></remarks>
internal static class _MySqlBasePassword
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Alphabet of crypt.</summary>
	private const string _CRYPT = "./0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

	/// <summary>Characters of a salt.</summary>
	private const string _SALT = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

	/// <summary>Rounds of caching_sha2_password, in thousands.</summary>
	private const int _ROUNDS = 5;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the hash of mysql_native_password.</summary>
	/// <param name="password">Password.</param>
	/// <returns>Returns the hash, for example <c>*2470C0C06DEE42FD1618BB99005ADCA2EC9D1E19</c>.</returns>
	internal static string _Native(string password)
	{
		byte[] rval = SHA1.HashData(SHA1.HashData(Encoding.UTF8.GetBytes(password)));
		return ("*" + Convert.ToHexString(rval));
	}


	/// <summary>Gets the hash of caching_sha2_password.</summary>
	/// <param name="password">Password.</param>
	/// <param name="salt">Salt of 20 characters, NULL for a random salt.</param>
	/// <returns>Returns the hash, <c>$A$005$</c>, the salt and the digest of 43 characters.</returns>
	internal static string _CachingSha2(string password, string? salt = null)
	{
		salt ??= RandomNumberGenerator.GetString(_SALT, 20);
		return ("$A$" + _ROUNDS.ToString("000") + "$" + salt + _Sha256Crypt(Encoding.UTF8.GetBytes(password), Encoding.ASCII.GetBytes(salt), _ROUNDS * 1000));
	}


	/// <summary>Computes the SHA-256 crypt of a password (Ulrich Drepper, "Unix crypt using SHA-256 and SHA-512").</summary>
	/// <param name="p">Password.</param>
	/// <param name="s">Salt; unlike crypt, it is not shortened to 16 bytes.</param>
	/// <param name="rounds">Rounds.</param>
	/// <returns>Returns the digest in the alphabet of crypt, 43 characters.</returns>
	internal static string _Sha256Crypt(byte[] p, byte[] s, int rounds)
	{
		byte[] b = SHA256.HashData([.. p, .. s, .. p]);

		using IncrementalHash a = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		a.AppendData(p);
		a.AppendData(s);
		a.AppendData(_Repeat(b, p.Length));
		for(int i = p.Length; i > 0; i >>= 1) { a.AppendData(((i & 1) != 0) ? b : p); }
		byte[] c = a.GetHashAndReset();

		using IncrementalHash dp = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		for(int i = 0; i < p.Length; i++) { dp.AppendData(p); }
		byte[] pp = _Repeat(dp.GetHashAndReset(), p.Length);

		using IncrementalHash ds = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		for(int i = 0; i < (16 + c[0]); i++) { ds.AppendData(s); }
		byte[] ss = _Repeat(ds.GetHashAndReset(), s.Length);

		using IncrementalHash r = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		for(int i = 0; i < rounds; i++)
		{
			r.AppendData(((i & 1) != 0) ? pp : c);
			if((i % 3) != 0) { r.AppendData(ss); }
			if((i % 7) != 0) { r.AppendData(pp); }
			r.AppendData(((i & 1) != 0) ? c : pp);
			c = r.GetHashAndReset();
		}

		StringBuilder rval = new();
		int[][] order = [[0, 10, 20], [21, 1, 11], [12, 22, 2], [3, 13, 23], [24, 4, 14], [15, 25, 5], [6, 16, 26], [27, 7, 17], [18, 28, 8], [9, 19, 29]];
		foreach(int[] i in order) { _Encode(rval, c[i[0]], c[i[1]], c[i[2]], 4); }
		_Encode(rval, 0, c[31], c[30], 3);

		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Repeats bytes to a length.</summary>
	/// <param name="data">Bytes.</param>
	/// <param name="length">Length.</param>
	/// <returns>Returns the bytes.</returns>
	private static byte[] _Repeat(byte[] data, int length)
	{
		byte[] rval = new byte[length];
		for(int i = 0; i < length; i++) { rval[i] = data[i % data.Length]; }
		return rval;
	}


	/// <summary>Encodes three bytes in the alphabet of crypt.</summary>
	/// <param name="text">Text.</param>
	/// <param name="b2">First byte.</param>
	/// <param name="b1">Second byte.</param>
	/// <param name="b0">Third byte.</param>
	/// <param name="n">Number of characters.</param>
	private static void _Encode(StringBuilder text, byte b2, byte b1, byte b0, int n)
	{
		int w = ((b2 << 16) | (b1 << 8) | b0);
		for(int i = 0; i < n; i++)
		{
			text.Append(_CRYPT[w & 0x3f]);
			w >>= 6;
		}
	}
}
