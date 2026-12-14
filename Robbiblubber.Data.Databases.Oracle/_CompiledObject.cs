namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This record describes an object that a statement creates or compiles.</summary>
/// <param name="Types">Types of the object as <c>ALL_ERRORS</c> names them, for example <c>PACKAGE BODY</c>; <c>ALTER PACKAGE … COMPILE</c>
///                     compiles the specification and the body.</param>
/// <param name="Owner">Schema, NULL for the current schema.</param>
/// <param name="Name">Name, as the data dictionary stores it.</param>
/// <param name="Offset">Position of the unit keyword (<c>PROCEDURE</c>, <c>PACKAGE</c> and so on) in the statement, where line 1 of
///                      the stored source starts; NULL if the source is not part of the statement.</param>
internal sealed record class _CompiledObject(IReadOnlyList<string> Types, string? Owner, string Name, int? Offset);
