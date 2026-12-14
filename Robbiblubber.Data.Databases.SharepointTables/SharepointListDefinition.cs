namespace Robbiblubber.Data.Databases.SharepointTables;

using System.Text;

using Robbiblubber.Data.SharepointTables;
using Robbiblubber.Localization;



/// <summary>This class describes a SharePoint list as <c>CREATE TABLE</c> writes it: its name, description and columns.</summary>
/// <remarks><para>The columns are <c>Title</c> and the columns that are not system columns; the key column <c>ID</c> is not
///          part of it, every list has it.</para>
///          <para><see cref="GetStatements"/> writes the statements that create the list, or that change an existing list into
///          this one: <c>ALTER TABLE … DROP COLUMN</c>, <c>ALTER COLUMN</c> and <c>ADD COLUMN</c>. Lists, columns and lookups
///          cannot be renamed and the types and lengths of columns cannot be changed; the description of an existing list
///          cannot be changed with SQL.</para></remarks>
public sealed class SharepointListDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Names of the columns that SharePoint adds to every new list.</summary>
	private static readonly string[] _SystemNames =
	[
		"ID", "Created", "Modified", "Author", "Editor", "Attachments", "ContentType", "ContentTypeId", "Edit", "LinkTitle", "LinkTitleNoMenu", "DocIcon",
		"ItemChildCount", "FolderChildCount", "_UIVersionString", "_ModerationStatus", "_ModerationComments", "GUID", "FileRef", "FileLeafRef", "FSObjType",
		"UniqueId", "Version", "_IsRecord", "AppAuthor", "AppEditor", "ComplianceAssetId"
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name.</param>
	public SharepointListDefinition(string name)
	{
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the definition of a new list.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns a list with the column <c>Title</c> (<c>TEXT NOT NULL</c>).</returns>
	public static SharepointListDefinition CreateNew(string name)
	{
		SharepointListDefinition rval = new(name);
		rval.Columns.Add(new SharepointColumnDefinition("Title", SharepointColumnType.TEXT) { IsRequired = true });

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the definition of an existing list.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="list">List.</param>
	/// <param name="columns">Columns of the list.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition.</returns>
	internal static async Task<SharepointListDefinition> _FromListAsync(SharepointCatalog catalog, SharepointList list, IReadOnlyList<SharepointColumn> columns, CancellationToken cancellationToken)
	{
		SharepointListDefinition rval = new(list.Name)
		{
			Description = (string.IsNullOrEmpty(list.Description) ? null : list.Description),
			IsDocumentLibrary = list.IsDocumentLibrary,
			IsExisting = true
		};

		foreach(SharepointColumn i in columns)
		{
			rval._Reserved.Add(i.Name);
			if(i.IsKey || SharepointListItem._IsSystem(i)) { continue; }
			rval.Columns.Add(await _ColumnAsync(catalog, i, cancellationToken).ConfigureAwait(false));
		}
		return rval;
	}


	/// <summary>Creates the definition of an existing column.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="column">Column.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition.</returns>
	internal static async Task<SharepointColumnDefinition> _ColumnAsync(SharepointCatalog catalog, SharepointColumn column, CancellationToken cancellationToken)
	{
		string? lookup = null;
		if(column.Type is SharepointColumnType.LOOKUP or SharepointColumnType.MULTI_LOOKUP)
		{
			lookup = await catalog._GetListNameAsync(column.LookupListId, cancellationToken).ConfigureAwait(false);
		}
		return SharepointColumnDefinition._FromColumn(column, lookup);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Names of all columns of an existing list, including the system columns.</summary>
	private HashSet<string> _Reserved = new(StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the description, NULL for none.</summary>
	public string? Description
	{
		get; set;
	}


	/// <summary>Gets if the list is a document library; libraries cannot be created with SQL.</summary>
	public bool IsDocumentLibrary
	{
		get; private set;
	}


	/// <summary>Gets if the definition describes an existing list.</summary>
	public bool IsExisting
	{
		get; private set;
	}


	/// <summary>Gets the columns.</summary>
	public List<SharepointColumnDefinition> Columns
	{
		get; private set;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a name is used by SharePoint for a column that is not part of the definition.</summary>
	/// <param name="name">Name.</param>
	/// <param name="original">Definition of the existing list, NULL for a new list.</param>
	/// <returns>Returns TRUE if the name cannot be used for a new column.</returns>
	private static bool _IsReserved(string name, SharepointListDefinition? original)
	{
		if(_SystemNames.Contains(name, StringComparer.OrdinalIgnoreCase)) { return true; }
		return ((original is not null) && original._Reserved.Contains(name) && (!original.Columns.Any(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase))));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes the <c>CREATE TABLE</c> statement.</summary>
	/// <param name="notes">Determines if the columns that cannot be created and default values that cannot be written are written as
	///                     well, each followed by a comment that says so (as the Definition tab shows them); otherwise they are left
	///                     out and the statement can be executed.</param>
	/// <returns>Returns the statement, with a column in each line.</returns>
	public string GetCreateStatement(bool notes = false)
	{
		List<(string Sql, string? Note)> definitions = [];
		foreach(SharepointColumnDefinition i in Columns)
		{
			if(notes) { definitions.Add(i._ToDefinition()); }
			else if(!i.IsLocked) { definitions.Add((i.ToSql(), null)); }
		}

		StringBuilder rval = new();
		if(notes && IsDocumentLibrary) { rval.AppendLine("-- Document library: CREATE TABLE creates a list"); }
		rval.AppendLine("CREATE TABLE " + SharepointColumnDefinition._Quote(Name));
		rval.AppendLine("(");
		for(int i = 0; i < definitions.Count; i++)
		{
			(string sql, string? note) = definitions[i];
			rval.AppendLine("    " + sql + ((i < (definitions.Count - 1)) ? "," : string.Empty) + ((note is null) ? string.Empty : (" -- " + note)));
		}
		rval.Append(')');
		if(!string.IsNullOrEmpty(Description)) { rval.AppendLine().Append("DESCRIPTION " + SharepointColumnDefinition._Literal(Description)); }

		return rval.ToString();
	}


	/// <summary>Gets why the definition cannot be written, NULL if it is valid; the text is localized.</summary>
	/// <param name="original">Definition of the existing list, NULL for a new list.</param>
	/// <returns>Returns the error, NULL if there is none.</returns>
	public string? GetError(SharepointListDefinition? original)
	{
		if(string.IsNullOrWhiteSpace(Name)) { return "sharepoint:list.error.name".LookUp("Enter a name."); }
		if((original is not null) && (!string.Equals(Name, original.Name, StringComparison.Ordinal))) { return "sharepoint:list.error.rename".LookUp("Lists cannot be renamed."); }

		HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
		foreach(SharepointColumnDefinition i in Columns)
		{
			SharepointColumnDefinition? old = ((i.Id is null) ? null : original?.Columns.FirstOrDefault(m => m.Id == i.Id));
			if(i._GetError((old is null) || (!string.Equals(i.Default, old.Default, StringComparison.Ordinal))) is string e) { return e; }
			if(!names.Add(i.Name.Trim())) { return "sharepoint:list.error.twice".LookUp("The column $NAME occurs twice.", ("NAME", i.Name)); }

			if(old is null)
			{
				if(_IsReserved(i.Name.Trim(), original)) { return "sharepoint:list.error.reserved".LookUp("SharePoint uses the name $NAME for a column of its own.", ("NAME", i.Name)); }
				if(i.IsLocked) { return "sharepoint:list.error.locked".LookUp("The column $NAME cannot be created with SQL.", ("NAME", i.Name)); }
			}
			else if((!i.IsLocked) && i.IsRedefinedFrom(old))
			{
				return "sharepoint:list.error.redefined".LookUp("The name, type, length and lookup of the existing column $NAME cannot be changed; drop it and add a new one.", ("NAME", old.Name));
			}
		}
		if(!Columns.Any(m => m.IsTitle)) { return "sharepoint:list.error.title".LookUp("Every list has the column Title."); }
		if(Columns.First(m => m.IsTitle).Type != SharepointColumnType.TEXT) { return "sharepoint:list.error.titletype".LookUp("The column Title is a text column (TEXT)."); }

		return null;
	}


	/// <summary>Writes the statements that create the list, or that change an existing list into this one.</summary>
	/// <param name="original">Definition of the existing list, NULL for a new list.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	/// <remarks>Columns are dropped first, then changed, then added.</remarks>
	public IReadOnlyList<string> GetStatements(SharepointListDefinition? original)
	{
		if(original is null) { return [GetCreateStatement()]; }

		string table = SharepointColumnDefinition._Quote(original.Name);
		List<string> drops = [], changes = [], adds = [];

		foreach(SharepointColumnDefinition i in original.Columns.Where(m => !Columns.Any(n => (n.Id is not null) && (n.Id == m.Id))))
		{
			drops.Add("ALTER TABLE " + table + " DROP COLUMN " + SharepointColumnDefinition._Quote(i.Name));
		}
		foreach(SharepointColumnDefinition i in Columns)
		{
			SharepointColumnDefinition? old = ((i.Id is null) ? null : original.Columns.FirstOrDefault(m => m.Id == i.Id));
			if(old is null)
			{
				adds.Add("ALTER TABLE " + table + " ADD COLUMN " + i.ToSql());
			}
			else if(!i.IsLocked)
			{
				IReadOnlyList<string> c = i.GetChanges(old);
				if(c.Count > 0) { changes.Add("ALTER TABLE " + table + " ALTER COLUMN " + SharepointColumnDefinition._Quote(old.Name) + " " + string.Join(", ", c)); }
			}
		}
		return [.. drops, .. changes, .. adds];
	}


	/// <summary>Makes this definition a change of an existing list, for example after the list has been created or some of the
	///          statements have been executed: columns without ID get the ID of the column of the same name.</summary>
	/// <param name="original">Definition of the list as it is in SharePoint.</param>
	public void Rebase(SharepointListDefinition original)
	{
		ArgumentNullException.ThrowIfNull(original);

		foreach(SharepointColumnDefinition i in Columns.Where(m => m.Id is null))
		{
			if(original.Columns.FirstOrDefault(m => m.Name.Equals(i.Name.Trim(), StringComparison.OrdinalIgnoreCase)) is SharepointColumnDefinition c) { i._Adopt(c); }
		}
		IsExisting = true;
		IsDocumentLibrary = original.IsDocumentLibrary;
		_Reserved = new(original._Reserved, StringComparer.OrdinalIgnoreCase);
	}


	/// <summary>Creates a copy of the definition and its columns.</summary>
	/// <returns>Returns the copy.</returns>
	public SharepointListDefinition Clone()
	{
		SharepointListDefinition rval = (SharepointListDefinition) MemberwiseClone();
		rval.Columns = Columns.Select(m => m.Clone()).ToList();
		rval._Reserved = new(_Reserved, StringComparer.OrdinalIgnoreCase);

		return rval;
	}
}
