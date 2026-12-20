using FilterHub.Domain.Entities;
using Shouldly;

namespace FilterHub.UnitTests.Domain;

public class UserLockoutTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Four_failures_do_not_lock_the_account()
    {
        var user = new User();
        for (var i = 0; i < 4; i++)
        {
            user.RegisterFailedLogin(Now);
        }

        user.IsLockedOut(Now).ShouldBeFalse();
        user.FailedLogins.ShouldBe(4);
    }

    [Fact]
    public void Fifth_failure_locks_the_account_for_fifteen_minutes()
    {
        var user = new User();
        for (var i = 0; i < 5; i++)
        {
            user.RegisterFailedLogin(Now);
        }

        user.LockedUntil.ShouldBe(Now.AddMinutes(15));
        user.IsLockedOut(Now.AddMinutes(14).AddSeconds(59)).ShouldBeTrue();
        user.IsLockedOut(Now.AddMinutes(15)).ShouldBeFalse();
    }

    [Fact]
    public void Successful_login_resets_failures_and_lock()
    {
        var user = new User { FailedLogins = 3, LockedUntil = Now.AddMinutes(5) };

        user.RegisterSuccessfulLogin();

        user.FailedLogins.ShouldBe(0);
        user.LockedUntil.ShouldBeNull();
    }
}
