using Shouldly;
using Taza.Application.Features.Clients;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Clients;

namespace Taza.Application.Tests.Features.Clients;

[Trait("Phase", "P02")]
public sealed class DuplicateClientCheckerTests
{
    [Fact]
    public async Task Check_SamePhoneDifferentFormat_ReportsDuplicate()
    {
        // UT-02-05
        var repository = new FakeClientRepository();
        var existing = Client.Create(
            "Abebe Printing Buyer",
            ClientType.Company,
            ["0911000001"]).Value;
        await repository.AddAsync(existing);

        var checker = new DuplicateClientChecker(repository);

        var duplicates = await checker.CheckAsync(["+251911000001"], tin: null);

        duplicates.Count.ShouldBe(1);
        duplicates[0].Id.ShouldBe(existing.Id);
        duplicates[0].Name.ShouldBe("Abebe Printing Buyer");
        duplicates[0].MatchedOn.ShouldBe("phone");
    }

    [Fact]
    public async Task Check_SameTin_ReportsDuplicate()
    {
        // UT-02-06
        var repository = new FakeClientRepository();
        var existing = Client.Create(
            "Abebe Printing Buyer",
            ClientType.Company,
            ["0911000001"],
            tin: "0012345678").Value;
        await repository.AddAsync(existing);

        var checker = new DuplicateClientChecker(repository);

        var duplicates = await checker.CheckAsync([], tin: "0012345678");

        duplicates.Count.ShouldBe(1);
        duplicates[0].Id.ShouldBe(existing.Id);
        duplicates[0].MatchedOn.ShouldBe("tin");
    }
}
