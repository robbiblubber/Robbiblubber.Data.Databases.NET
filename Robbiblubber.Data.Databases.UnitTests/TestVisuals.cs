namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements visuals for the test provider that draw tables red.</summary>
[DbProviderVisuals(TestProviderDescriptor.KEY)]
public sealed class TestVisuals: DefaultProviderVisuals
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Red images by size.</summary>
	private static readonly Dictionary<int, Image> _Red = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public TestVisuals(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DefaultProviderVisuals                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Image? GetImage(string iconKey, int size, bool dark)
	{
		if(iconKey != "table") { return base.GetImage(iconKey, size, dark); }

		lock(_Red)
		{
			if(!_Red.TryGetValue(size, out Image? rval))
			{
				Bitmap b = new(size, size);
				using(Graphics g = Graphics.FromImage(b)) { g.Clear(Color.Red); }
				_Red[size] = rval = b;
			}
			return rval;
		}
	}
}
