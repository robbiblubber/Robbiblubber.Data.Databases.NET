namespace Robbiblubber.Data.Databases.History;

using System.Security.Cryptography;
using System.Text;

using Robbiblubber.Spellbook;



/// <summary>This class encodes and decodes the texts of the history and the favorites for the database.</summary>
/// <remarks>With a key, texts are encrypted with AES-GCM; without a key, they are stored as they are.</remarks>
internal static class _SqlCipher
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Encodes a text for the database.</summary>
	/// <param name="text">Text.</param>
	/// <param name="key">Key, NULL to store the text unencrypted.</param>
	/// <returns>Returns the text, or the encrypted text if a key is given; NULL for NULL.</returns>
	internal static object? _Encode(string? text, byte[]? key)
	{
		if(text is null) { return null; }
		if(key is null) { return text; }

		return AESGCM.Encrypt(Encoding.UTF8.GetBytes(text), key);
	}


	/// <summary>Decodes a text from the database.</summary>
	/// <param name="value">Value.</param>
	/// <param name="encrypted">Determines if the value is encrypted.</param>
	/// <param name="key">Key, NULL if none is known.</param>
	/// <param name="text">Returns the text.</param>
	/// <returns>Returns TRUE if the value could be decoded, otherwise returns FALSE.</returns>
	internal static bool _TryDecode(object? value, bool encrypted, byte[]? key, out string? text)
	{
		text = null;
		if((value is null) || (value is DBNull)) { return true; }

		if(!encrypted)
		{
			text = ((value is byte[] b) ? Encoding.UTF8.GetString(b) : Convert.ToString(value));
			return true;
		}
		if((key is null) || (value is not byte[] data)) { return false; }

		try
		{
			text = Encoding.UTF8.GetString(AESGCM.Decrypt(data, key));
			return true;
		}
		catch(CryptographicException) { return false; }
	}
}
