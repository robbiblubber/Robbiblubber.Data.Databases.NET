namespace Robbiblubber.Data.Databases.UnitTests;

using System.Reflection;

using NSubstitute;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.PostgreSql.Controls;
using Robbiblubber.Data.Databases.SharepointTables;
using Robbiblubber.Data.Databases.SharepointTables.Controls;
using Robbiblubber.Data.Databases.Sqlite;
using Robbiblubber.Data.Databases.Sqlite.Controls;



/// <summary>This class tests <see cref="DbProviderVisuals"/>, <see cref="CatalogImages"/> and <see cref="CatalogImageList"/>.</summary>
[TestFixture]
public class CatalogImagesTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the test provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new TestProviderDescriptor());
	}


	/// <summary>Removes the test visuals.</summary>
	[TearDown]
	public void TearDownTest()
	{
		DbProviderVisuals.Unregister(TestProviderDescriptor.KEY);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a catalog item of the test provider.</summary>
	/// <param name="kind">Kind.</param>
	/// <param name="flags">Flags.</param>
	/// <returns>Returns the item.</returns>
	private static ICatalogItem _Item(CatalogKind kind, CatalogItemFlag flags = CatalogItemFlag.NONE)
	{
		ICatalogItem rval = Substitute.For<ICatalogItem>();

		rval.Kind.Returns(kind);
		rval.Flags.Returns(flags);
		rval.Catalog.Provider.Descriptor.Returns(DbProviders.Find(TestProviderDescriptor.KEY)!);

		return rval;
	}


	/// <summary>Gets the pixels of an image.</summary>
	/// <param name="image">Image.</param>
	/// <returns>Returns the pixels.</returns>
	private static Color[] _Pixels(Bitmap image)
	{
		List<Color> rval = [];
		for(int y = 0; y < image.Height; y++)
		{
			for(int x = 0; x < image.Width; x++) { rval.Add(image.GetPixel(x, y)); }
		}
		return rval.ToArray();
	}


	/// <summary>Determines if the images of two items are equal.</summary>
	/// <param name="a">Item.</param>
	/// <param name="b">Item.</param>
	/// <returns>Returns TRUE if the images are equal, otherwise returns FALSE.</returns>
	private static bool _Same(ICatalogItem a, ICatalogItem b)
	{
		using Bitmap x = CatalogImages.CreateImage(a);
		using Bitmap y = CatalogImages.CreateImage(b);

		return _Pixels(x).SequenceEqual(_Pixels(y));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the default visuals contain all images in both sizes and variants.</summary>
	[Test]
	public void Default_ContainsAllImages()
	{
		List<string> keys = typeof(CatalogKind).GetFields(BindingFlags.Public | BindingFlags.Static)
											   .Where(m => m.FieldType == typeof(CatalogKind))
											   .Select(m => ((CatalogKind) m.GetValue(null)!).Key).ToList();
		keys.AddRange([DefaultProviderVisuals.OBJECT_ICON, DefaultProviderVisuals.CONNECTION_ICON, DefaultProviderVisuals.UNIQUE_INDEX_ICON,
					   CatalogImages.OVERLAY_INVALID, CatalogImages.OVERLAY_PRIMARY_KEY, CatalogImages.OVERLAY_FOREIGN_KEY, CatalogImages.OVERLAY_NOT_NULL,
					   DefaultProviderVisuals.FILE_ICON, DefaultProviderVisuals.FOLDER_ICON, CatalogImages.OVERLAY_LOCKED]);

		Assert.That(keys, Has.Count.GreaterThan(20));
		foreach(string i in keys)
		{
			foreach(int size in new[] { 16, 32 })
			{
				foreach(bool dark in new[] { false, true })
				{
					Image? image = DbProviderVisuals.Default.GetImage(i, size, dark);
					Assert.That(image, Is.Not.Null, $"{i} {size} {dark}");
					Assert.That(image!.Width, Is.EqualTo(size), $"{i} {size} {dark}");
				}
			}
		}
		Assert.That(DbProviderVisuals.Default.GetImage("nosuchicon", 16, false), Is.Null);
	}


	/// <summary>Tests the fallback to the base kind and to the object image.</summary>
	[Test]
	public void Fallback()
	{
		Assert.That(_Same(_Item(new CatalogKind("unittest.package", "Package", CatalogKind.Procedure)), _Item(CatalogKind.Procedure)), Is.True);
		Assert.That(_Same(_Item(new CatalogKind("unittest.dblink")), _Item(new CatalogKind("object"))), Is.True);
		Assert.That(_Same(_Item(CatalogKind.Table), _Item(CatalogKind.View)), Is.False);
	}


	/// <summary>Tests the overlays and their order.</summary>
	[Test]
	public void Overlays()
	{
		CatalogKind c = CatalogKind.Column;

		Assert.That(_Same(_Item(c, CatalogItemFlag.PRIMARY_KEY), _Item(c)), Is.False);
		Assert.That(_Same(_Item(c, CatalogItemFlag.PRIMARY_KEY | CatalogItemFlag.FOREIGN_KEY | CatalogItemFlag.NOT_NULL), _Item(c, CatalogItemFlag.PRIMARY_KEY)), Is.True);
		Assert.That(_Same(_Item(c, CatalogItemFlag.FOREIGN_KEY | CatalogItemFlag.NOT_NULL), _Item(c, CatalogItemFlag.FOREIGN_KEY)), Is.True);
		Assert.That(_Same(_Item(c, CatalogItemFlag.INVALID | CatalogItemFlag.PRIMARY_KEY), _Item(c, CatalogItemFlag.INVALID)), Is.True);
		Assert.That(_Same(_Item(c, CatalogItemFlag.UNIQUE | CatalogItemFlag.GENERATED), _Item(c)), Is.True);
		Assert.That(_Same(_Item(CatalogKind.Index, CatalogItemFlag.UNIQUE), _Item(CatalogKind.Index)), Is.False);
	}


	/// <summary>Tests that system items are gray.</summary>
	[Test]
	public void System_IsGray()
	{
		using Bitmap normal = CatalogImages.CreateImage(_Item(CatalogKind.Table));
		using Bitmap system = CatalogImages.CreateImage(_Item(CatalogKind.Table, CatalogItemFlag.SYSTEM));

		Color[] n = _Pixels(normal);
		Color[] s = _Pixels(system);

		Assert.That(s.Where(m => m.A > 0), Has.All.Matches<Color>(m => (Math.Abs(m.R - m.G) <= 1) && (Math.Abs(m.G - m.B) <= 1)));
		Assert.That(s.Sum(m => m.A), Is.LessThan(n.Sum(m => m.A)));
	}


	/// <summary>Tests sizes and dark images.</summary>
	[Test]
	public void SizesAndThemes()
	{
		ICatalogItem table = _Item(CatalogKind.Table);

		using Bitmap s24 = CatalogImages.CreateImage(table, 24);
		using Bitmap s32 = CatalogImages.CreateImage(table, 32);
		using Bitmap light = CatalogImages.CreateImage(table, 16, false);
		using Bitmap dark = CatalogImages.CreateImage(table, 16, true);
		using Bitmap folder = CatalogImages.CreateImage("folder");

		Assert.That(s24.Size, Is.EqualTo(new Size(24, 24)));
		Assert.That(s32.Size, Is.EqualTo(new Size(32, 32)));
		Assert.That(_Pixels(light).SequenceEqual(_Pixels(dark)), Is.False);
		Assert.That(_Pixels(folder).Any(m => m.A > 0), Is.True);
	}


	/// <summary>Tests provider visuals that replace an image.</summary>
	[Test]
	public void ProviderVisuals()
	{
		Assert.That(DbProviderVisuals.Find(TestProviderDescriptor.KEY), Is.SameAs(DbProviderVisuals.Default));

		IReadOnlyList<IDbProviderVisuals> found = DbProviderVisuals.Discover(typeof(TestVisuals).Assembly);
		Assert.That(found, Has.Some.InstanceOf<TestVisuals>());
		Assert.That(DbProviderVisuals.Find("UNITTEST"), Is.InstanceOf<TestVisuals>());

		using Bitmap table = CatalogImages.CreateImage(_Item(CatalogKind.Table));
		Assert.That(table.GetPixel(8, 8).ToArgb(), Is.EqualTo(Color.Red.ToArgb()));
		using Bitmap view = CatalogImages.CreateImage(_Item(CatalogKind.View));
		Assert.That(view.GetPixel(8, 8).ToArgb(), Is.Not.EqualTo(Color.Red.ToArgb()));

		Assert.That(DbProviderVisuals.Unregister(TestProviderDescriptor.KEY), Is.True);
		Assert.Throws<ArgumentException>(() => DbProviderVisuals.Register(new DefaultProviderVisuals(string.Empty)));
	}


	/// <summary>Tests the provider images of the default visuals and of the visuals of SQLite, SharePoint and PostgreSQL.</summary>
	[Test]
	public void ProviderImages()
	{
		using Bitmap connection = CatalogImages.CreateImage(DefaultProviderVisuals.CONNECTION_ICON);
		using Bitmap test = CatalogImages.CreateImage(DbProviders.Find(TestProviderDescriptor.KEY)!);
		Assert.That(_Pixels(test).SequenceEqual(_Pixels(connection)), Is.True);

		try
		{
			Assert.That(DbProviderVisuals.Discover(typeof(SqliteVisuals).Assembly), Has.Some.InstanceOf<SqliteVisuals>());
			Assert.That(DbProviderVisuals.Discover(typeof(SharepointVisuals).Assembly), Has.Some.InstanceOf<SharepointVisuals>());
			Assert.That(DbProviderVisuals.Discover(typeof(PostgreSqlVisuals).Assembly), Has.Some.InstanceOf<PostgreSqlVisuals>());

			List<Color[]> images = [_Pixels(connection)];
			foreach(DbProviderDescriptor i in new DbProviderDescriptor[] { new SqliteProviderDescriptor(), new SharepointProviderDescriptor(), new PostgreSqlProviderDescriptor() })
			{
				IDbProviderVisuals visuals = DbProviderVisuals.Find(i.Key);
				Assert.That(visuals.ProviderKey, Is.EqualTo(i.Key));
				Assert.That(visuals.GetProviderImage(16, false)?.Width, Is.EqualTo(16), i.Key);
				Assert.That(visuals.GetProviderImage(16, true), Is.Not.Null, i.Key);
				Assert.That(visuals.GetProviderImage(32, false), Is.SameAs(visuals.GetProviderImage(16, false)), i.Key);

				using Bitmap light = CatalogImages.CreateImage(i);
				using Bitmap large = CatalogImages.CreateImage(i, 32, true);
				Assert.That(large.Width, Is.EqualTo(32));
				Assert.That(_Pixels(large).Any(m => m.A > 0), Is.True, i.Key);
				images.Add(_Pixels(light));
			}
			Assert.That(images[1].SequenceEqual(images[0]), Is.False);
			Assert.That(images[2].SequenceEqual(images[0]), Is.False);
			Assert.That(images[2].SequenceEqual(images[1]), Is.False);
			Assert.That(images[3].SequenceEqual(images[0]) || images[3].SequenceEqual(images[1]) || images[3].SequenceEqual(images[2]), Is.False);
		}
		finally
		{
			DbProviderVisuals.Unregister(SqliteProviderDescriptor.KEY);
			DbProviderVisuals.Unregister(SharepointProviderDescriptor.KEY);
			DbProviderVisuals.Unregister(PostgreSqlProviderDescriptor.KEY);
		}
	}


	/// <summary>Tests the icon keys of the PostgreSQL-specific kinds.</summary>
	[Test]
	public void PostgreSqlIconKeys()
	{
		PostgreSqlVisuals visuals = new();

		Assert.That(visuals.GetIconKey(_Item(PostgreSqlKinds.Extension)), Is.EqualTo(CatalogKind.Package.Key));
		Assert.That(visuals.GetIconKey(_Item(PostgreSqlKinds.ForeignTable)), Is.EqualTo(PostgreSqlKinds.ForeignTable.Key));
		Assert.That(visuals.GetIconKey(_Item(PostgreSqlKinds.Cast)), Is.EqualTo(CatalogKind.Function.Key));
		Assert.That(visuals.GetIconKey(_Item(PostgreSqlKinds.Language)), Is.EqualTo(CatalogKind.Package.Key));
		Assert.That(_Same(_Item(PostgreSqlKinds.ForeignTable), _Item(CatalogKind.Table)), Is.True);
		Assert.That(_Same(_Item(PostgreSqlKinds.Domain), _Item(CatalogKind.UserDefinedType)), Is.True);
	}


	/// <summary>Tests the image list.</summary>
	[Test]
	public void ImageList()
	{
		using Control owner = new();
		using CatalogImageList images = new(owner);

		string table = images.GetImageKey(_Item(CatalogKind.Table));
		Assert.That(images.GetImageKey(_Item(CatalogKind.Table)), Is.EqualTo(table));
		string pk = images.GetImageKey(_Item(CatalogKind.Column, CatalogItemFlag.PRIMARY_KEY));
		string folder = images.GetImageKey("folder");

		Assert.That(new[] { table, pk, folder }, Is.Unique);
		Assert.That(images.ImageList.Images.Count, Is.EqualTo(3));
		Assert.That(images.ImageList.ImageSize.Width, Is.GreaterThanOrEqualTo(16));

		images.Refresh();
		Assert.That(images.ImageList.Images.Keys.Cast<string>(), Is.EquivalentTo(new[] { table, pk, folder }));

		images.Dispose();
		Assert.Throws<ObjectDisposedException>(() => images.GetImageKey("folder"));
	}


	/// <summary>Tests the empty image for placeholders.</summary>
	[Test]
	public void NoIcon()
	{
		using Bitmap empty = CatalogImages.CreateImage(CatalogImages.NO_ICON);
		using Bitmap invalid = CatalogImages.CreateImage(CatalogImages.NO_ICON, overlay: CatalogImages.OVERLAY_INVALID);

		Assert.That(_Pixels(empty).All(m => m.A == 0), Is.True);
		Assert.That(_Pixels(invalid).Any(m => m.A > 0), Is.True);
	}
}
