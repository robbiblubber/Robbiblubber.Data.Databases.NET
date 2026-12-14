namespace Robbiblubber.Data.Databases;



/// <summary>This class represents a property of a catalog item, as shown in the info view of a client.</summary>
/// <param name="Key">Property key, for example <c>owner</c>.</param>
/// <param name="Text">Localized display text.</param>
/// <param name="Value">Value, NULL if the property has no value.</param>
/// <param name="Group">Localized group text, NULL for the default group.</param>
public sealed record class CatalogProperty(string Key, string Text, object? Value, string? Group = null);
