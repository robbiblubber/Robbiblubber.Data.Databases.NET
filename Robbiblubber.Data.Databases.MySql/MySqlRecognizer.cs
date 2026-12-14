namespace Robbiblubber.Data.Databases.MySql;

using Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class recognizes MySQL databases on connections of generic providers, such as ODBC.</summary>
[DbRecognizer]
public sealed class MySqlRecognizer: MySqlBaseRecognizer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseRecognizer                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override MySqlBaseFlavor _Flavor
	{
		get { return MySqlBaseFlavor.MYSQL; }
	}


	/// <inheritdoc/>
	public override string ProviderKey
	{
		get { return MySqlProviderDescriptor.KEY; }
	}
}
