namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class holds the search path of a catalog connection.</summary>
/// <param name="Text">Search path as it is set, for example <c>"$user", public</c>.</param>
/// <param name="Schemas">Existing schemas of the search path, in their order.</param>
internal sealed record class _SearchPath(string Text, IReadOnlyList<string> Schemas);
