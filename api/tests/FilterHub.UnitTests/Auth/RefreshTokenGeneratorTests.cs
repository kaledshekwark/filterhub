using FilterHub.Application.Auth;
using Shouldly;

namespace FilterHub.UnitTests.Auth;

public class RefreshTokenGeneratorTests
{
    [Fact]
    public void New_tokens_are_64_random_bytes_in_url_safe_base64()
    {
        var token = RefreshTokenGenerator.NewToken();

        token.Length.ShouldBe(86); // 64 bytes -> 86 Base64 characters without padding
        token.ShouldNotContain("+");
        token.ShouldNotContain("/");
        token.ShouldNotContain("=");
        RefreshTokenGenerator.NewToken().ShouldNotBe(token);
    }

    [Fact]
    public void Hash_is_deterministic_sha256_hex()
    {
        var hash = RefreshTokenGenerator.Hash("abc");

        hash.ShouldBe("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD");
        RefreshTokenGenerator.Hash("abc").ShouldBe(hash);
    }
}
