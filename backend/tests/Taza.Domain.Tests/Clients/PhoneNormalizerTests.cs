using Shouldly;
using Taza.Domain.Clients;

namespace Taza.Domain.Tests.Clients;

[Trait("Phase", "P02")]
public sealed class PhoneNormalizerTests
{
    [Fact]
    public void Normalize_LocalAndInternational_ReturnSameValue()
    {
        // UT-02-04
        var local = PhoneNormalizer.Normalize("0911000001");
        var international = PhoneNormalizer.Normalize("+251911000001");

        local.ShouldBe("+251911000001");
        international.ShouldBe("+251911000001");
        PhoneNormalizer.Normalize("0711000001").ShouldBe("+251711000001");
        PhoneNormalizer.Normalize("+251711000001").ShouldBe("+251711000001");
        PhoneNormalizer.Normalize("12345").ShouldBeNull();
    }
}
