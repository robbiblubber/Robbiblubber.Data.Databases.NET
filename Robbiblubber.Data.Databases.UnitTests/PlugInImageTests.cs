namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Client;
using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This class tests the images of plug-in commands.</summary>
[TestFixture][Apartment(ApartmentState.STA)][SupportedOSPlatform("windows")][NonParallelizable]
public class PlugInImageTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a temporary directory.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(_Dir);
	}


	/// <summary>Deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		if(Directory.Exists(_Dir)) { Directory.Delete(_Dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the commands of a menu with the commands of their submenus.</summary>
	/// <param name="commands">Commands.</param>
	/// <returns>Returns the commands.</returns>
	private static IEnumerable<PlugInCommand> _All(IEnumerable<PlugInCommand> commands)
	{
		foreach(PlugInCommand i in commands)
		{
			yield return i;
			foreach(PlugInCommand j in _All(i.Items)) { yield return j; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>An embedded image is found by the end of its name.</summary>
	[Test]
	public void LoadImage_FindsResource()
	{
		byte[] data = PlugInCommand.LoadImage(typeof(AiAssistantPlugIn).Assembly, "Resources.joey.png");

		Assert.That(data.Take(4), Is.EqualTo(new byte[] { 0x89, 0x50, 0x4E, 0x47 }));
	}


	/// <summary>A missing resource is a configuration error.</summary>
	[Test]
	public void LoadImage_Missing_Throws()
	{
		Assert.That(() => PlugInCommand.LoadImage(typeof(AiAssistantPlugIn).Assembly, "Resources.missing.png"), Throws.ArgumentException);
		Assert.That(() => PlugInCommand.LoadImage(typeof(AiAssistantPlugIn).Assembly, " "), Throws.ArgumentException);
	}


	/// <summary>Image data is decoded once; data that cannot be read gives no image.</summary>
	[Test]
	public void DecodeImage()
	{
		byte[] data = PlugInCommand.LoadImage(typeof(AiAssistantPlugIn).Assembly, "Resources.explain.png");

		Image? image = _PlugInMenus._DecodeImage(data, out bool invalid);
		Assert.That(image, Is.Not.Null);
		Assert.That(invalid, Is.False);
		Assert.That(image!.Size, Is.EqualTo(new Size(16, 16)));
		Assert.That(_PlugInMenus._DecodeImage(data, out _), Is.SameAs(image));

		Assert.That(_PlugInMenus._DecodeImage(null, out invalid), Is.Null);
		Assert.That(invalid, Is.False);

		Assert.That(_PlugInMenus._DecodeImage([1, 2, 3, 4], out invalid), Is.Null);
		Assert.That(invalid, Is.True);
	}


	/// <summary>All commands of Joey have a light and a dark image that can be read.</summary>
	[Test]
	public void AiAssistant_CommandsHaveImages()
	{
		using PlugInHost host = new("rqoon", new Version(4, 0), _Dir);
		new AiAssistantPlugIn().Initialize(host);

		PlugInCommand[] commands = _All(host.MenuCommands.Select(m => m.Command)).ToArray();
		Assert.That(commands, Has.Length.GreaterThan(7));

		foreach(PlugInCommand i in commands)
		{
			Assert.That(_PlugInMenus._DecodeImage(i.Image, out bool invalid), Is.Not.Null, i.ToString());
			Assert.That(invalid, Is.False, i.ToString());
			Assert.That(_PlugInMenus._DecodeImage(i.DarkImage, out invalid), Is.Not.Null, i.ToString());
			Assert.That(invalid, Is.False, i.ToString());
		}
	}
}
