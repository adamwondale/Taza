using Taza.Application.Common.Auth;
using Taza.Domain.Users;

namespace Taza.Api.Auth;

public sealed class CurrentUserHttpAdapter(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private static readonly object SnapshotKey = new();
    private static readonly IReadOnlySet<string> NoPermissions = new HashSet<string>();

    private UserAuthSnapshot? Snapshot => GetSnapshot(httpContextAccessor.HttpContext);

    public Guid? UserId => Snapshot?.UserId;

    public string? UserName => Snapshot?.UserName;

    public Role? Role => Snapshot?.Role;

    public int? Floor => Snapshot?.Floor;

    public bool IsAuthenticated => Snapshot is not null;

    public IReadOnlySet<string> Permissions => Role is { } role ? PermissionMatrix.For(role) : NoPermissions;

    public bool HasPermission(string permission) => Permissions.Contains(permission);

    internal static UserAuthSnapshot? GetSnapshot(HttpContext? context) =>
        context?.Items.TryGetValue(SnapshotKey, out var snapshot) == true ? snapshot as UserAuthSnapshot : null;

    internal static void SetSnapshot(HttpContext context, UserAuthSnapshot snapshot) =>
        context.Items[SnapshotKey] = snapshot;
}
