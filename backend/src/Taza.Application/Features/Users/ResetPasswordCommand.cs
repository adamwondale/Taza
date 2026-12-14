namespace Taza.Application.Features.Users;

public sealed record ResetPasswordCommand(Guid UserId, string NewPassword);
