namespace Robbiblubber.Data.Databases;

using Robbiblubber.Spellbook;



/// <summary>This class saves and loads options (<see cref="DbOptions"/>) of provider types and plug-ins.</summary>
/// <remarks><para>All options are kept in one file, <c>rqoon.options</c> in the user configuration directory of rqoon, which rqoon
///          and the shell share. The file has one section for provider types (<see cref="PROVIDERS"/>) and one for plug-ins
///          (<see cref="PLUGINS"/>), with an element for each provider key or plug-in name.</para>
///          <para>Options are read from the file when they are loaded; there is no cache, so that changes made in rqoon apply to
///          shells started later.</para></remarks>
public static class DbOptionsStore
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Section of the options of provider types.</summary>
	public const string PROVIDERS = "providers";

	/// <summary>Section of the options of plug-ins.</summary>
	public const string PLUGINS = "plugins";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for file access.</summary>
	private static readonly object _Lock = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the element of options in a document.</summary>
	/// <param name="document">Document.</param>
	/// <param name="section">Section: <see cref="PROVIDERS"/> or <see cref="PLUGINS"/>.</param>
	/// <param name="name">Provider key or plug-in name.</param>
	/// <returns>Returns the element.</returns>
	private static DdnElement _GetElement(DdnElement document, string section, string name)
	{
		return document.Element(section).Element(name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the file name.</summary>
	/// <remarks>The default is <c>robbiblubber.org/rqoon/rqoon.options</c> in the local application data directory of the user.
	///          Tests set another file.</remarks>
	public static string FileName
	{
		get; set;
	} = Path.Combine(PathOp.SystemUserConfigurationPath, "robbiblubber.org", "rqoon", "rqoon.options");



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads options from the file.</summary>
	/// <param name="options">Options.</param>
	/// <param name="section">Section: <see cref="PROVIDERS"/> or <see cref="PLUGINS"/>.</param>
	/// <param name="name">Provider key or plug-in name.</param>
	/// <returns>Returns TRUE if the file has values for the options, FALSE if it has none or cannot be read; then the options keep
	///          their values.</returns>
	public static bool Load(DbOptions options, string section, string name)
	{
		ArgumentNullException.ThrowIfNull(options);
		ArgumentException.ThrowIfNullOrWhiteSpace(section);
		ArgumentException.ThrowIfNullOrWhiteSpace(name);

		DdnElement e;
		lock(_Lock)
		{
			try
			{
				if(!File.Exists(FileName)) { return false; }
				e = _GetElement(Ddn.Open(FileName), section, name);
			}
			catch(Exception) { return false; }
		}
		if(!e.Exists) { return false; }

		options.Load(e);
		return true;
	}


	/// <summary>Saves options to the file.</summary>
	/// <param name="options">Options.</param>
	/// <param name="section">Section: <see cref="PROVIDERS"/> or <see cref="PLUGINS"/>.</param>
	/// <param name="name">Provider key or plug-in name.</param>
	/// <remarks>The other options in the file are kept; a file that cannot be read is replaced.</remarks>
	/// <exception cref="IOException">Thrown when the file cannot be written.</exception>
	/// <exception cref="UnauthorizedAccessException">Thrown when the file cannot be written.</exception>
	public static void Save(DbOptions options, string section, string name)
	{
		ArgumentNullException.ThrowIfNull(options);
		ArgumentException.ThrowIfNullOrWhiteSpace(section);
		ArgumentException.ThrowIfNullOrWhiteSpace(name);

		lock(_Lock)
		{
			DdnElement doc;
			try
			{
				doc = (File.Exists(FileName) ? Ddn.Open(FileName) : Ddn.Create());
			}
			catch(Exception ex) when (ex is not (IOException or UnauthorizedAccessException)) { doc = Ddn.Create(); }

			DdnElement e = _GetElement(doc, section, name);
			e.Clear();
			options.Save(e);

			string? dir = Path.GetDirectoryName(Path.GetFullPath(FileName));
			if(dir is not null) { Directory.CreateDirectory(dir); }
			doc.Save(FileName);
		}
	}
}
