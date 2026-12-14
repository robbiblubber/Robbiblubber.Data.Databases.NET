namespace Robbiblubber.Data.Databases.UnitTests;

using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Data.Databases.PlugIns.GuidSupport;



/// <summary>This class tests reading the information of plug-ins that have not been loaded.</summary>
[TestFixture]
public class PlugInInfoTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the plug-in attributes of an assembly file.</summary>
	/// <param name="path">Path.</param>
	/// <returns>Returns the attributes.</returns>
	private static List<(string Type, string? Name, string? Vendor, string? Description, string? HelpUrl)> _Read(string path)
	{
		using FileStream stream = File.OpenRead(path);
		using PEReader pe = new(stream);
		return PlugInManager._ReadPlugInAttributes(pe.GetMetadataReader());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The name, the vendor and the description are read from the constructor and the named arguments.</summary>
	[Test]
	public void Attributes_Description()
	{
		(string Type, string? Name, string? Vendor, string? Description, string? HelpUrl) a = _Read(typeof(GuidSupportPlugIn).Assembly.Location).Single();

		Assert.That(a.Type, Is.EqualTo(nameof(GuidSupportPlugIn)));
		Assert.That(a.Name, Is.EqualTo("GUID Support"));
		Assert.That(a.Vendor, Is.EqualTo("robbiblubber.org"));
		Assert.That(a.Description, Does.StartWith("Creates GUIDs"));
		Assert.That(a.HelpUrl, Is.Null);
	}


	/// <summary>The help address is read; nested plug-in classes count as well.</summary>
	[Test]
	public void Attributes_HelpUrl()
	{
		List<(string Type, string? Name, string? Vendor, string? Description, string? HelpUrl)> list = _Read(typeof(PlugInInfoTests).Assembly.Location);

		Assert.That(list.Single(m => m.Name == "Help Test").HelpUrl, Is.EqualTo("https://robbiblubber.org/help"));
		Assert.That(list.Single(m => m.Name == "Own Help Test").HelpUrl, Is.Null);
	}


	/// <summary>An entry that has not been loaded shows the information of its attributes.</summary>
	[Test]
	public void Entry_NotLoaded()
	{
		string dir = Path.Combine(Path.GetTempPath(), $"rqoon-plugins-{Guid.NewGuid():N}");
		Directory.CreateDirectory(dir);
		try
		{
			string file = Path.Combine(dir, Path.GetFileName(typeof(GuidSupportPlugIn).Assembly.Location));
			File.Copy(typeof(GuidSupportPlugIn).Assembly.Location, file);

			using PlugInManager manager = new(Path.Combine(dir, "plugins.list"), dir);
			manager.Refresh();
			PlugInEntry entry = manager.Entries.Single(m => string.Equals(m.Path, file, StringComparison.OrdinalIgnoreCase));

			Assert.That(entry.State, Is.Not.EqualTo(PlugInState.LOADED));
			Assert.That(entry.Name, Is.EqualTo("GUID Support"));
			Assert.That(entry.Vendor, Is.EqualTo("robbiblubber.org"));
			Assert.That(entry.Description, Does.StartWith("Creates GUIDs"));
		}
		finally
		{
			try { Directory.Delete(dir, true); }
			catch(Exception) {}
		}
	}
}
