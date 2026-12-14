namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;

using Robbiblubber.Spellbook;



/// <summary>This class keeps the settings of the plug-in CSV Support: the options of the last export and import and the directory of
///          the last file.</summary>
/// <remarks>The settings are kept in <c>csvsupport.settings</c> in the configuration directory of the plug-in host.</remarks>
internal sealed class _CsvSettings: _CsvOptions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>File name of the settings.</summary>
	internal const string _FILE_NAME = "csvsupport.settings";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class and reads the settings.</summary>
	/// <param name="directory">Configuration directory.</param>
	internal _CsvSettings(string directory)
	{
		_FileName = Path.Combine(directory, _FILE_NAME);
		try
		{
			if(!File.Exists(_FileName)) return;

			DdnElement ddn = Ddn.Open(_FileName, true);
			string delimiter = ddn.Get("delimiter", ",");
			_Delimiter = (((delimiter.Length == 1) && _CsvWriter._IsDelimiter(delimiter[0])) ? delimiter[0] : ',');
			_ColumnNames = ddn.Get("columnnames", true);
			_RegionalFormat = ddn.Get("regional", false);
			_Quoting = ((Enum.TryParse(ddn.Get("quoting", nameof(_CsvQuoting.AS_NEEDED)), true, out _CsvQuoting q) && Enum.IsDefined(q)) ? q : _CsvQuoting.AS_NEEDED);
			_Encoding = ((Enum.TryParse(ddn.Get("encoding", nameof(_CsvEncoding.UTF8_BOM)), true, out _CsvEncoding e) && Enum.IsDefined(e)) ? e : _CsvEncoding.UTF8_BOM);
			_Directory = ddn.Get<string?>("directory", null);

			delimiter = ddn.Get("importdelimiter", string.Empty);
			_Import._Delimiter = (((delimiter.Length == 1) && _CsvWriter._IsDelimiter(delimiter[0])) ? delimiter[0] : '\0');
			_Import._Encoding = ((Enum.TryParse(ddn.Get("importencoding", string.Empty), true, out _CsvEncoding ie) && Enum.IsDefined(ie)) ? ie : null);
			_Import._ColumnNames = ddn.Get("importcolumnnames", true);
			_Import._RegionalFormat = ddn.Get("importregional", false);
			_Import._CommitInterval = Math.Max(0, ddn.Get("importcommit", 0));
			_Import._ByPosition = ddn.Get("importbyposition", false);
			_Import._ExplicitCommit = ddn.Get("importexplicitcommit", false);
		}
		catch(Exception) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the file name of the settings.</summary>
	internal string _FileName
	{
		get;
	}


	/// <summary>Gets the options of the last import.</summary>
	internal _CsvImportOptions _Import
	{
		get;
	} = new();


	/// <summary>Gets or sets the directory of the last export or import, NULL if there has been none.</summary>
	internal string? _Directory
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Saves the settings; errors are ignored.</summary>
	internal void _Save()
	{
		try
		{
			string? dir = Path.GetDirectoryName(_FileName);
			if(!string.IsNullOrEmpty(dir)) { System.IO.Directory.CreateDirectory(dir); }

			DdnElement ddn = Ddn.Create();
			ddn.Set("delimiter", _Delimiter.ToString());
			ddn.Set("columnnames", _ColumnNames);
			ddn.Set("regional", _RegionalFormat);
			ddn.Set("quoting", _Quoting.ToString());
			ddn.Set("encoding", _Encoding.ToString());
			if(_Directory is not null) { ddn.Set("directory", _Directory); }
			ddn.Set("importdelimiter", (_CsvWriter._IsDelimiter(_Import._Delimiter) ? _Import._Delimiter.ToString() : string.Empty));
			ddn.Set("importencoding", (_Import._Encoding?.ToString() ?? string.Empty));
			ddn.Set("importcolumnnames", _Import._ColumnNames);
			ddn.Set("importregional", _Import._RegionalFormat);
			ddn.Set("importcommit", _Import._CommitInterval);
			ddn.Set("importbyposition", _Import._ByPosition);
			ddn.Set("importexplicitcommit", _Import._ExplicitCommit);
			ddn.Save(_FileName);
		}
		catch(Exception) {}
	}
}
