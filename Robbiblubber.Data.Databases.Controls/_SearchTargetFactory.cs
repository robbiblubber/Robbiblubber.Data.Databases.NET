namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class creates search targets (<see cref="_SearchTarget"/>) for controls.</summary>
[SupportedOSPlatform("windows")]
internal static class _SearchTargetFactory
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a target for a text box: one unit, its text. A match is selected in the text box.</summary>
	/// <param name="box">Text box.</param>
	/// <param name="kind">Kind of the target.</param>
	/// <param name="show">Action that makes the text box visible, NULL if none is needed.</param>
	/// <returns>Returns the target.</returns>
	internal static _SearchTarget _ForTextBox(TextBoxBase box, _SearchTargets kind, Action? show)
	{
		string text = box.Text;

		return new _SearchTarget(kind, box, 1, _ => text, () => (0, box.SelectionStart, box.SelectionLength), (unit, start, length) =>
		{
			show?.Invoke();
			box.Select(start, length);
			box.ScrollToCaret();
		});
	}


	/// <summary>Creates a target for a list in details view: a unit for every row, with the texts of some of its columns. A match
	///          selects the row.</summary>
	/// <param name="list">List.</param>
	/// <param name="kind">Kind of the target.</param>
	/// <param name="columns">Columns that are searched.</param>
	/// <param name="show">Action that makes the list visible, NULL if none is needed.</param>
	/// <returns>Returns the target.</returns>
	internal static _SearchTarget _ForListView(ListView list, _SearchTargets kind, IReadOnlyList<int> columns, Action? show)
	{
		string[] texts = list.Items.Cast<ListViewItem>()
								   .Select(m => string.Join("\n", columns.Where(c => c < m.SubItems.Count).Select(c => m.SubItems[c].Text)))
								   .ToArray();

		return new _SearchTarget(kind, list, texts.Length, unit => texts[unit], () =>
		{
			if(list.SelectedIndices.Count == 0) { return null; }
			int unit = list.SelectedIndices[0];
			return ((unit < texts.Length) ? (unit, 0, texts[unit].Length) : null);
		},
		(unit, start, length) =>
		{
			show?.Invoke();
			if(unit >= list.Items.Count) return;

			ListViewItem item = list.Items[unit];
			list.SelectedItems.Clear();
			item.Selected = true;
			item.Focused = true;
			item.EnsureVisible();
		});
	}
}
