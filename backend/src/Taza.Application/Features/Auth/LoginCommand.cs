namespace Taza.Application.Features.Auth;

public sealed record LoginCommand(string UserName, string Password, bool RememberDevice = false);
