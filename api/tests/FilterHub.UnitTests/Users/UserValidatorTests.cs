using FilterHub.Application.Auth;
using FilterHub.Application.Users;
using FilterHub.Domain.Enums;
using Shouldly;

namespace FilterHub.UnitTests.Users;

public class UserValidatorTests
{
    [Theory]
    [InlineData("short1")]
    [InlineData("onlyletters")]
    [InlineData("1234567890")]
    public void Weak_passwords_are_rejected(string password)
    {
        var result = new CreateUserRequestValidator().Validate(new CreateUserRequest("Name", "a@b.test", password, UserRole.Editor));

        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserRequest.Password));
    }

    [Fact]
    public void Valid_create_request_passes()
    {
        new CreateUserRequestValidator().Validate(new CreateUserRequest("Name", "a@b.test", "Password-123", UserRole.Admin))
            .IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Undefined_role_is_rejected()
    {
        new CreateUserRequestValidator().Validate(new CreateUserRequest("Name", "a@b.test", "Password-123", (UserRole)42))
            .IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Empty_update_is_rejected()
    {
        new UpdateUserRequestValidator().Validate(new UpdateUserRequest(null, null, null, null)).IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData("", "secret")]
    [InlineData("not-an-email", "secret")]
    [InlineData("a@b.test", "")]
    public void Invalid_login_requests_are_rejected(string email, string password)
    {
        new LoginRequestValidator().Validate(new LoginRequest(email, password)).IsValid.ShouldBeFalse();
    }
}
