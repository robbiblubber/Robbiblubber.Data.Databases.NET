namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class holds the names that the user and role editors offer: roles, system privileges, tablespaces and profiles.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _SecurityLists
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the names.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the lists.</returns>
	internal static async Task<_SecurityLists> _LoadAsync(ICatalog catalog, CancellationToken cancellationToken)
	{
		return new()
		{
			Roles = await OracleSecurity.GetRoleNamesAsync(catalog, cancellationToken),
			Privileges = await OracleSecurity.GetSystemPrivilegesAsync(catalog, cancellationToken),
			Tablespaces = await OracleSecurity.GetTablespaceNamesAsync(catalog, false, cancellationToken),
			TemporaryTablespaces = await OracleSecurity.GetTablespaceNamesAsync(catalog, true, cancellationToken),
			Profiles = await OracleSecurity.GetProfileNamesAsync(catalog, cancellationToken)
		};
	}


	/// <summary>Gets the folder of the server that holds objects of a kind.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="item">Item the command was called for: the folder or an object in it.</param>
	/// <param name="kind">Kind of the objects.</param>
	/// <returns>Returns the folder, NULL if none is found.</returns>
	internal static CatalogFolder? _GetFolder(ICatalog catalog, ICatalogItem? item, CatalogKind kind)
	{
		if(item is CatalogFolder f && (f.ContentKind == kind)) { return f; }
		if((item?.Parent is CatalogFolder p) && (p.ContentKind == kind)) { return p; }
		return catalog.Items.OfType<CatalogFolder>().FirstOrDefault(m => m.ContentKind == kind);
	}



	/// <summary>Gets if an item is a folder of the server or an object in it.</summary>
	/// <param name="item">Item.</param>
	/// <param name="kind">Kind of the objects of the folder.</param>
	/// <param name="folder">Determines if the folder counts; otherwise only the objects count.</param>
	/// <returns>Returns TRUE if the item is the folder or one of its objects, otherwise returns FALSE.</returns>
	internal static bool _IsServerItem(ICatalogItem item, CatalogKind kind, bool folder)
	{
		if(item is CatalogFolder f) { return (folder && (f.ContentKind == kind) && (f.Parent is null)); }
		return ((item is OracleDictionaryItem) && (item.Kind == kind) && (item.Parent is CatalogFolder { Parent: null } p) && (p.ContentKind == kind));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the roles.</summary>
	internal IReadOnlyList<string> Roles
	{
		get; init;
	} = [];


	/// <summary>Gets the system privileges.</summary>
	internal IReadOnlyList<string> Privileges
	{
		get; init;
	} = [];


	/// <summary>Gets the permanent tablespaces.</summary>
	internal IReadOnlyList<string> Tablespaces
	{
		get; init;
	} = [];


	/// <summary>Gets the temporary tablespaces.</summary>
	internal IReadOnlyList<string> TemporaryTablespaces
	{
		get; init;
	} = [];


	/// <summary>Gets the profiles.</summary>
	internal IReadOnlyList<string> Profiles
	{
		get; init;
	} = [];
}
