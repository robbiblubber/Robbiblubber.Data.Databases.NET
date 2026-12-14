namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This enumeration defines why items are removed from a <see cref="ConnectionTreeView"/>.</summary>
public enum ConnectionTreeRemoveReason
{
	/// <summary>A connection or folder is deleted.</summary>
	DELETE = 0,

	/// <summary>A connection file is closed.</summary>
	CLOSE = 1,

	/// <summary>A connection file is locked.</summary>
	LOCK = 2,

	/// <summary>A connection file is decrypted; its connections stop saving secrets.</summary>
	DECRYPT = 3
}
