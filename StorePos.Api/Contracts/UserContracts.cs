namespace StorePos.Api.Contracts;

public record UpdateUserRequest(string FullName, string Email);

public record SetStatusRequest(bool IsActive);

public record SetRolesRequest(List<string> Roles);
