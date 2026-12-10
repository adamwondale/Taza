using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Shouldly;
using Taza.Api.Serialization;
using Taza.Application.Common.Auth;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Common.Auth;

[Trait("Phase", "P01")]
public sealed class PriceFieldSerializationTests
{
    [Fact]
    public void Serialize_WhenCallerHasPricesView_IncludesPriceProperties()
    {
        // UT-01-17
        var options = CreateOptions(() => new FakeCurrentUser(Role.Accountant));

        var json = JsonSerializer.Serialize(new PriceDto(), options);

        json.ShouldContain("\"totalAmount\"");
        json.ShouldContain("\"unitPrice\"");
    }

    [Theory]
    [InlineData(Role.Designer)]
    [InlineData(Role.PrintOperator)]
    public void Serialize_WhenCallerLacksPricesView_OmitsPricePropertiesCompletely(Role role)
    {
        // UT-01-18
        var options = CreateOptions(() => new FakeCurrentUser(role));

        var json = JsonSerializer.Serialize(new PriceDto(), options);

        json.ShouldContain("\"title\"");
        json.ShouldNotContain("totalAmount");
        json.ShouldNotContain("unitPrice");
    }

    [Fact]
    public void Serialize_ReusingSameJsonSerializerOptionsAcrossRoles_DoesNotCachePermission()
    {
        // UT-01-19
        ICurrentUser? currentUser = new FakeCurrentUser(Role.Accountant);
        var options = CreateOptions(() => currentUser);

        var asAccountant = JsonSerializer.Serialize(new PriceDto(), options);
        asAccountant.ShouldContain("\"totalAmount\"");

        currentUser = new FakeCurrentUser(Role.Designer);
        var asDesigner = JsonSerializer.Serialize(new PriceDto(), options);
        asDesigner.ShouldNotContain("totalAmount");

        currentUser = null;
        var anonymous = JsonSerializer.Serialize(new PriceDto(), options);
        anonymous.ShouldNotContain("totalAmount");
        anonymous.ShouldNotContain("unitPrice");
    }

    [Fact]
    public async Task OpenApiTransformer_RemovesPriceFieldPropertiesFromRequired()
    {
        // UT-01-20
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };
        var typeInfo = options.GetTypeInfo(typeof(PriceDto));
        var schema = new OpenApiSchema
        {
            Required = new HashSet<string>(StringComparer.Ordinal) { "title", "totalAmount" },
        };
        var context = new OpenApiSchemaTransformerContext
        {
            DocumentName = "v1",
            ParameterDescription = new Microsoft.AspNetCore.Mvc.ApiExplorer.ApiParameterDescription(),
            JsonPropertyInfo = null!,
            ApplicationServices = new Microsoft.Extensions.DependencyInjection.ServiceCollection().BuildServiceProvider(),
            JsonTypeInfo = typeInfo,
        };

        await new PriceFieldOpenApiSchemaTransformer().TransformAsync(schema, context, CancellationToken.None);

        schema.Required.ShouldNotBeNull();
        schema.Required.ShouldNotContain("totalAmount");
        schema.Required.ShouldContain("title");
    }

    private static JsonSerializerOptions CreateOptions(Func<ICurrentUser?> currentUserAccessor)
    {
        var modifier = new PriceFieldJsonTypeInfoModifier(currentUserAccessor);

        return new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver
            {
                Modifiers = { modifier.Modify },
            },
        };
    }

    public sealed class PriceDto
    {
        public string Title { get; init; } = "Sample";

        [PriceField]
        public decimal TotalAmount { get; init; } = 1250.50m;

        [PriceField]
        public decimal? UnitPrice { get; init; } = 25.01m;
    }

    private sealed class FakeCurrentUser(Role role) : ICurrentUser
    {
        private readonly IReadOnlySet<string> _permissions = PermissionMatrix.For(role);

        public Guid? UserId { get; } = Guid.CreateVersion7();

        public string? UserName => role.ToString();

        public Role? Role { get; } = role;

        public int? Floor => 1;

        public bool IsAuthenticated => true;

        public IReadOnlySet<string> Permissions => _permissions;

        public bool HasPermission(string permission) => _permissions.Contains(permission);
    }
}
