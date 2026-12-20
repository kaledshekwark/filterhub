using FilterHub.Application.Abstractions;
using FilterHub.Domain.Entities;

namespace FilterHub.UnitTests.Fakes;

public sealed class FakeAccessTokenIssuer(TimeProvider clock) : IAccessTokenIssuer
{
    private int _count;

    public AccessToken Issue(User user) =>
        new($"access-{user.Id}-{++_count}", clock.GetUtcNow().AddMinutes(15));
}
