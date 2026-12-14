namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This interface is implemented by the windows the find window works on: the SQL window and the table editor.</summary>
[SupportedOSPlatform("windows")]
internal interface _ISearchWindow
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// properties                                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the window.</summary>
	Form _Form { get; }


	/// <summary>Gets the parts of the window that can be searched; the other check boxes of the find window are disabled.</summary>
	_SearchTargets _SearchableTargets { get; }


	/// <summary>Gets the parts of the window that are searched in replace mode.</summary>
	_SearchTargets _ReplaceTargets { get; }


	/// <summary>Gets if there is a selection to replace in ("In selection").</summary>
	bool _HasReplaceSelection { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// methods                                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds the next match of a search and selects it.</summary>
	/// <param name="search">Search.</param>
	/// <param name="kinds">Parts that are searched.</param>
	/// <param name="backward">Determines if the window is searched backwards.</param>
	/// <param name="progress">Action called with the number of catalog items while the catalog is loaded, NULL if none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the match, NULL if there is none.</returns>
	Task<_SearchMatch?> _FindAsync(_TextSearch search, _SearchTargets kinds, bool backward, Action<int>? progress, CancellationToken cancellationToken);


	/// <summary>Replaces the current match.</summary>
	/// <param name="search">Search.</param>
	/// <param name="replacement">Replacement.</param>
	/// <returns>Returns TRUE if something has been replaced, otherwise returns FALSE.</returns>
	bool _ReplaceCurrent(_TextSearch search, string replacement);


	/// <summary>Replaces all matches.</summary>
	/// <param name="search">Search.</param>
	/// <param name="replacement">Replacement.</param>
	/// <param name="inSelection">Determines if only the matches in the selection are replaced.</param>
	/// <returns>Returns the number of replacements.</returns>
	int _ReplaceAll(_TextSearch search, string replacement, bool inSelection);


	/// <summary>Gets the text suggested for a search.</summary>
	/// <returns>Returns the text, NULL if none.</returns>
	string? _GetSearchSuggestion();


	/// <summary>Shows a message in the status bar.</summary>
	/// <param name="text">Text.</param>
	void _ShowMessage(string text);
}
