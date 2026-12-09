namespace StorePos.Application.Common.Models;

public record MessageResponse(
    string Message,
    string? DevToken = null);
