namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class describes the membership of a role in another role (<see cref="PostgreSqlRoleDefinition.MemberOf"/>).</summary>
/// <param name="Role">Role the role is a member of.</param>
/// <param name="Admin">Determines if the role may grant the membership to others (<c>WITH ADMIN OPTION</c>).</param>
public sealed record PostgreSqlMembership(string Role, bool Admin);
