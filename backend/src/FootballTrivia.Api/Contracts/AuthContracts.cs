namespace FootballTrivia.Api.Contracts;

public sealed record RegisterRequest(string DisplayName, string Email, string Password);
public sealed record LoginRequest(string Email, string Password);
public sealed record AuthUserResponse(string Id, string DisplayName, string Email);
public sealed record CsrfTokenResponse(string RequestToken);
public sealed record AuthProvidersResponse(bool GoogleEnabled);
