using System.Text.Json.Serialization.Metadata;
using Taza.Application.Common.Auth;

namespace Taza.Api.Serialization;

/// <summary>
/// Omits <see cref="PriceFieldAttribute"/> properties from JSON unless the current caller holds
/// <c>prices.view</c>. The accessor is resolved inside <c>ShouldSerialize</c> on every serialization
/// so a shared <see cref="JsonTypeInfo"/> never caches the first caller's permissions.
/// </summary>
public sealed class PriceFieldJsonTypeInfoModifier(Func<ICurrentUser?> currentUserAccessor)
{
    public void Modify(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        foreach (var property in typeInfo.Properties)
        {
            if (property.AttributeProvider?.IsDefined(typeof(PriceFieldAttribute), inherit: true) != true)
            {
                continue;
            }

            property.ShouldSerialize = (_, _) =>
            {
                var user = currentUserAccessor();
                return user is { IsAuthenticated: true } && user.HasPermission(Permissions.PricesView);
            };
        }
    }
}
