using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Features.Profile;
using Taza.Application.Tests.TestSupport;

namespace Taza.Application.Tests.Features.Profile;

[Trait("Phase", "P01")]
public sealed class ProfileHandlersTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 22, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetMe_ReturnsServerTodayInAddisAbaba()
    {
        // UT-01-27
        var user = UserRecordFactory.Create();
        var users = new FakeUserRepository();
        users.Users.Add(user);
        var handler = new GetMeHandler(new TestCurrentUser { UserId = user.Id }, users, new FakeTimeProvider(Now));

        var result = await handler.HandleAsync(new GetMeQuery());

        result.IsSuccess.ShouldBeTrue();
        result.Value.ServerToday.ShouldBe(new DateOnly(2026, 11, 29));
    }

    [Fact]
    public async Task UpdateMe_UpdatesLanguageAndCalendarPrefAndInvalidatesSnapshot()
    {
        // UT-01-28
        var user = UserRecordFactory.Create();
        var users = new FakeUserRepository();
        users.Users.Add(user);
        var snapshots = new FakeUserAuthSnapshotStore();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateMeHandler(
            new TestCurrentUser { UserId = user.Id }, users, snapshots, unitOfWork, new FakeTimeProvider(Now));

        var result = await handler.HandleAsync(new UpdateMeCommand("am", "gregorian"));

        result.IsSuccess.ShouldBeTrue();
        user.Language.ShouldBe("am");
        user.CalendarPref.ShouldBe("gregorian");
        result.Value.Language.ShouldBe("am");
        result.Value.CalendarPref.ShouldBe("gregorian");
        snapshots.Invalidated.ShouldBe([user.Id]);
    }
}
