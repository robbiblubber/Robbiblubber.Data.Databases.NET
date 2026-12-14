namespace Robbiblubber.Data.Databases.MariaDb;

using Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class recognizes MariaDB databases on connections of generic providers, such as ODBC.</summary>
[DbRecognizer]
public sealed class MariaDbRecognizer: MySqlBaseRecognizer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseRecognizer                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override MySqlBaseFlavor _Flavor
	{
		get { return MySqlBaseFlavor.MARIADB; }
	}


	/// <inheritdoc/>
	public override string ProviderKey
	{
		get { return MariaDbProviderDescriptor.KEY; }
	}
}
