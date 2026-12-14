using Microsoft.Extensions.Time.Testing;
using Shouldly;
using Taza.Application.Common.Auth;
using Taza.Application.Features.Users;
using Taza.Application.Tests.TestSupport;
using Taza.Domain.Users;

namespace Taza.Application.Tests.Features.Users;

[Trait("Phase", "P01")]
public sealed class UsersHandlersTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task CreateUser_WithoutUsersManagePermission_ReturnsForbidden()
    {
        // UT-01-23
        var users = new FakeUserRepository();
        var handler = new CreateUserHandler(TestCurrentUser.For(Role.FirstManager), users);

        var result = await handler.HandleAsync(new CreateUserCommand(
            "newop", "New Operator", Role.PrintOperator, 2, "Test@12345"));

        result.IsSuccess.ShouldBeFalse();
        result.Error!.Code.ShouldBe("AUTH_FORBIDDEN");
        users.CreateCalls.ShouldBe(0);
    }

    [Fact]
    public async Task DeactivateUser_RotatesStampRevokesTokensAndInvalidatesSnapshot()
    {
        // UT-01-24
        var state = new UserState();
        var oldStamp = state.User.SecurityStamp;
        var handler = new DeactivateUserHandler(state.Admin, state.Mutations);

        var result = await handler.HandleAsync(new DeactivateUserCommand(state.User.Id));

        result.IsSuccess.ShouldBeTrue();
        state.User.IsActive.ShouldBeFalse();
        state.AssertSessionsRevoked(oldStamp);
    }

    [Fact]
    public async Task UpdateUser_ChangingRole_InvalidatesSnapshotAndRevokesTokens()
    {
        // UT-01-25
        var state = new UserState();
        var oldStamp = state.User.SecurityStamp;
        var handler = new UpdateUserHandler(state.Admin, state.Mutations);

        var result = await handler.HandleAsync(new UpdateUserCommand(
            state.User.Id, Role: Role.PrintOperator, Floor: FloorRules.PrintingFloor));

        result.IsSuccess.ShouldBeTrue();
        result.Value.Role.ShouldBe(Role.PrintOperator);
        result.Value.Floor.ShouldBe(FloorRules.PrintingFloor);
        state.AssertSessionsRevoked(oldStamp);
    }

    [Fact]
    public async Task ResetPassword_ResetsAndInvalidatesSnapshot()
    {
        // UT-01-26
        var state = new UserState();
        var oldStamp = state.User.SecurityStamp;
        var handler = new ResetPasswordHandler(state.Admin, state.Users, state.Mutations);

        var result = await handler.HandleAsync(new ResetPasswordCommand(state.User.Id, "NewPassword@123"));

        result.IsSuccess.ShouldBeTrue();
        state.Users.ResetPasswordCalls.ShouldBe(1);
        state.AssertSessionsRevoked(oldStamp);
    }

    private sealed class UserState
    {
        public UserState()
        {
            Users.Users.Add(User);
            Mutations = new UserAdminMutations(Users, RefreshTokens, Snapshots, UnitOfWork, new FakeTimeProvider(Now));
        }

        public FakeUserRepository Users { get; } = new();
        public FakeRefreshTokenRepository RefreshTokens { get; } = new();
        public FakeUserAuthSnapshotStore Snapshots { get; } = new();
        public FakeUnitOfWork UnitOfWork { get; } = new();
        public UserRecord User { get; } = UserRecordFactory.Create();
        public TestCurrentUser Admin { get; } = TestCurrentUser.For(Role.SecondManager);
        public UserAdminMutations Mutations { get; }

        public void AssertSessionsRevoked(string oldStamp)
        {
            User.SecurityStamp.ShouldNotBe(oldStamp);
            RefreshTokens.RevokedUsers.ShouldBe([User.Id]);
            UnitOfWork.SaveCalls.ShouldBe(1);
            Snapshots.Invalidated.ShouldBe([User.Id]);
        }
    }
}
