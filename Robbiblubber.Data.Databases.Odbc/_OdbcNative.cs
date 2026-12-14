namespace Robbiblubber.Data.Databases.Odbc;

using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using Microsoft.Win32;



/// <summary>This class lists the data sources and drivers of ODBC, which the .NET driver does not provide.</summary>
/// <remarks><para>On Windows, the lists are read from the registry, where the driver manager keeps them; calling
///          <c>SQLDriversW</c> of <c>odbc32.dll</c> from managed code caused access violations there. Elsewhere, the functions of
///          unixODBC (<c>libodbc.so.2</c>, <c>libodbc.2.dylib</c>) are called. All functions return empty results on errors.</para>
///          <para>The wide functions are used; unixODBC uses UTF-16 for them like Windows. The buffers are twice as large as the
///          lengths passed, so a driver manager that counts bytes instead of characters cannot write past them.</para></remarks>
internal static class _OdbcNative
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Library name used in the imports.</summary>
	private const string _LIBRARY = "odbc32";

	/// <summary>Handle type of an environment.</summary>
	private const short _SQL_HANDLE_ENV = 1;

	/// <summary>Environment attribute: ODBC version.</summary>
	private const int _SQL_ATTR_ODBC_VERSION = 200;

	/// <summary>ODBC version 3.</summary>
	private const int _SQL_OV_ODBC3 = 3;

	/// <summary>Fetch direction: first entry.</summary>
	private const ushort _SQL_FETCH_FIRST = 2;

	/// <summary>Fetch direction: next entry.</summary>
	private const ushort _SQL_FETCH_NEXT = 1;

	/// <summary>Return code: no more data.</summary>
	private const short _SQL_NO_DATA = 100;

	/// <summary>Length of the name buffers in characters.</summary>
	private const int _BUFFER_LENGTH = 1024;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Initializes the class.</summary>
	static _OdbcNative()
	{
		try
		{
			NativeLibrary.SetDllImportResolver(typeof(_OdbcNative).Assembly, _Resolve);
		}
		catch(InvalidOperationException) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Resolves the library of the driver manager.</summary>
	/// <param name="name">Library name.</param>
	/// <param name="assembly">Assembly.</param>
	/// <param name="path">Search path.</param>
	/// <returns>Returns the handle of the library, <see cref="IntPtr.Zero"/> for the default search.</returns>
	private static IntPtr _Resolve(string name, Assembly assembly, DllImportSearchPath? path)
	{
		if((name != _LIBRARY) || OperatingSystem.IsWindows()) { return IntPtr.Zero; }

		string[] candidates = (OperatingSystem.IsMacOS() ? ["libodbc.2.dylib", "libodbc.dylib"] : ["libodbc.so.2", "libodbc.so.1", "libodbc.so"]);
		foreach(string i in candidates)
		{
			if(NativeLibrary.TryLoad(i, assembly, path, out IntPtr rval)) { return rval; }
		}
		return IntPtr.Zero;
	}


	/// <summary>Allocates a handle.</summary>
	/// <param name="handleType">Handle type.</param>
	/// <param name="inputHandle">Parent handle.</param>
	/// <param name="env">Receives the handle.</param>
	/// <returns>Returns the return code.</returns>
	[DllImport(_LIBRARY, EntryPoint = "SQLAllocHandle")]
	private static extern short _SQLAllocHandle(short handleType, IntPtr inputHandle, out IntPtr env);


	/// <summary>Sets an environment attribute.</summary>
	/// <param name="env">Environment handle.</param>
	/// <param name="attribute">Attribute.</param>
	/// <param name="value">Value.</param>
	/// <param name="length">Length of the value.</param>
	/// <returns>Returns the return code.</returns>
	[DllImport(_LIBRARY, EntryPoint = "SQLSetEnvAttr")]
	private static extern short _SQLSetEnvAttr(IntPtr env, int attribute, IntPtr value, int length);


	/// <summary>Frees a handle.</summary>
	/// <param name="handleType">Handle type.</param>
	/// <param name="handle">Handle.</param>
	/// <returns>Returns the return code.</returns>
	[DllImport(_LIBRARY, EntryPoint = "SQLFreeHandle")]
	private static extern short _SQLFreeHandle(short handleType, IntPtr handle);


	/// <summary>Reads the next data source.</summary>
	/// <param name="env">Environment handle.</param>
	/// <param name="direction">Fetch direction.</param>
	/// <param name="name">Buffer for the name.</param>
	/// <param name="nameLength">Length of the name buffer.</param>
	/// <param name="nameRead">Receives the length of the name.</param>
	/// <param name="description">Buffer for the description.</param>
	/// <param name="descriptionLength">Length of the description buffer.</param>
	/// <param name="descriptionRead">Receives the length of the description.</param>
	/// <returns>Returns the return code.</returns>
	[DllImport(_LIBRARY, EntryPoint = "SQLDataSourcesW", CharSet = CharSet.Unicode)]
	private static extern short _SQLDataSources(IntPtr env, ushort direction, char[] name, short nameLength, out short nameRead,
												char[] description, short descriptionLength, out short descriptionRead);


	/// <summary>Reads the next driver.</summary>
	/// <param name="env">Environment handle.</param>
	/// <param name="direction">Fetch direction.</param>
	/// <param name="name">Buffer for the name.</param>
	/// <param name="nameLength">Length of the name buffer.</param>
	/// <param name="nameRead">Receives the length of the name.</param>
	/// <param name="attributes">Buffer for the attributes.</param>
	/// <param name="attributesLength">Length of the attribute buffer.</param>
	/// <param name="attributesRead">Receives the length of the attributes.</param>
	/// <returns>Returns the return code.</returns>
	[DllImport(_LIBRARY, EntryPoint = "SQLDriversW", CharSet = CharSet.Unicode)]
	private static extern short _SQLDrivers(IntPtr env, ushort direction, char[] name, short nameLength, out short nameRead,
											char[] attributes, short attributesLength, out short attributesRead);


	/// <summary>Reads the next data source.</summary>
	/// <param name="env">Environment handle.</param>
	/// <param name="direction">Fetch direction.</param>
	/// <param name="name">Buffer for the name.</param>
	/// <param name="other">Buffer for the description.</param>
	/// <returns>Returns the return code and the length of the name.</returns>
	private static (short Code, short Length) _FetchDataSource(IntPtr env, ushort direction, char[] name, char[] other)
	{
		short code = _SQLDataSources(env, direction, name, (short) (name.Length / 2), out short length, other, (short) (other.Length / 2), out _);
		return (code, length);
	}


	/// <summary>Reads the next driver.</summary>
	/// <param name="env">Environment handle.</param>
	/// <param name="direction">Fetch direction.</param>
	/// <param name="name">Buffer for the name.</param>
	/// <param name="other">Buffer for the attributes.</param>
	/// <returns>Returns the return code and the length of the name.</returns>
	private static (short Code, short Length) _FetchDriver(IntPtr env, ushort direction, char[] name, char[] other)
	{
		short code = _SQLDrivers(env, direction, name, (short) (name.Length / 2), out short length, other, (short) (other.Length / 2), out _);
		return (code, length);
	}


	/// <summary>Enumerates names with a function of the driver manager.</summary>
	/// <param name="fetch">Function that reads the next entry into the name buffer and returns the return code.</param>
	/// <returns>Returns the names, ordered and without duplicates; an empty list on errors.</returns>
	private static IReadOnlyList<string> _Enumerate(Func<IntPtr, ushort, char[], char[], (short Code, short Length)> fetch)
	{
		SortedSet<string> rval = new(StringComparer.OrdinalIgnoreCase);
		IntPtr env = IntPtr.Zero;

		try
		{
			if((_SQLAllocHandle(_SQL_HANDLE_ENV, IntPtr.Zero, out env) < 0) || (env == IntPtr.Zero)) { return []; }
			_SQLSetEnvAttr(env, _SQL_ATTR_ODBC_VERSION, (IntPtr) _SQL_OV_ODBC3, 0);

			char[] name = new char[_BUFFER_LENGTH * 2];
			char[] other = new char[_BUFFER_LENGTH * 2];
			ushort direction = _SQL_FETCH_FIRST;
			while(true)
			{
				(short code, short length) = fetch(env, direction, name, other);
				if((code == _SQL_NO_DATA) || (code < 0)) { break; }

				string text = new string(name, 0, Math.Clamp((int) length, 0, _BUFFER_LENGTH)).TrimEnd('\0').Trim();
				if(text.Length > 0) { rval.Add(text); }
				direction = _SQL_FETCH_NEXT;
			}
		}
		catch(Exception) {}
		finally
		{
			try
			{
				if(env != IntPtr.Zero) { _SQLFreeHandle(_SQL_HANDLE_ENV, env); }
			}
			catch(Exception) {}
		}
		return rval.ToArray();
	}


	/// <summary>Reads the value names of registry keys.</summary>
	/// <param name="path">Path of the keys below the roots.</param>
	/// <param name="roots">Roots.</param>
	/// <returns>Returns the names, ordered and without duplicates; an empty list on errors.</returns>
	[SupportedOSPlatform("windows")]
	private static IReadOnlyList<string> _ReadRegistry(string path, params RegistryKey[] roots)
	{
		SortedSet<string> rval = new(StringComparer.OrdinalIgnoreCase);
		foreach(RegistryKey i in roots)
		{
			try
			{
				using RegistryKey? key = i.OpenSubKey(path, false);
				if(key is null) { continue; }
				foreach(string j in key.GetValueNames())
				{
					if(!string.IsNullOrWhiteSpace(j)) { rval.Add(j.Trim()); }
				}
			}
			catch(Exception) {}
		}
		return rval.ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the names of the data sources of the user and of the system.</summary>
	/// <returns>Returns the names.</returns>
	internal static IReadOnlyList<string> _GetDataSources()
	{
		if(OperatingSystem.IsWindows()) { return _ReadRegistry(@"SOFTWARE\ODBC\ODBC.INI\ODBC Data Sources", Registry.CurrentUser, Registry.LocalMachine); }
		return _Enumerate(_FetchDataSource);
	}


	/// <summary>Gets the names of the installed drivers.</summary>
	/// <returns>Returns the names.</returns>
	internal static IReadOnlyList<string> _GetDrivers()
	{
		if(OperatingSystem.IsWindows()) { return _ReadRegistry(@"SOFTWARE\ODBC\ODBCINST.INI\ODBC Drivers", Registry.LocalMachine); }
		return _Enumerate(_FetchDriver);
	}
}
