using Postviora.Client.Common.Models;
using Postviora.Client.Services.Auth;
using Xunit;

namespace Postviora.Client.Tests;

public class AuthValidationTests
{
    private readonly LoginRequestValidator _loginValidator = new();
    private readonly RefreshTokenRequestValidator _refreshValidator = new();

    [Theory]
    [InlineData("admin@postviora.com", "Valid-Unit-Test-Only-72!", true)]
    [InlineData("", "Valid-Unit-Test-Only-72!", false)]
    [InlineData("not-an-email", "Valid-Unit-Test-Only-72!", false)]
    [InlineData("admin@postviora.com", "123", false)]
    public void LoginRequestValidator_Validates_Correctly(string email, string password, bool expectedValid)
    {
        var request = new LoginRequest { Email = email, Password = password };
        var result = _loginValidator.Validate(request);
        Assert.Equal(expectedValid, result.IsValid);
    }

    [Theory]
    [InlineData("valid_token_xyz", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    public void RefreshTokenRequestValidator_Validates_Correctly(string token, bool expectedValid)
    {
        var request = new RefreshTokenRequest { RefreshToken = token };
        var result = _refreshValidator.Validate(request);
        Assert.Equal(expectedValid, result.IsValid);
    }

    [Fact]
    public void PagedResponse_Calculates_TotalPages_Correctly()
    {
        var response = new PagedResponse<string>
        {
            Items = ["item1", "item2"],
            Page = 1,
            PageSize = 10,
            TotalCount = 25
        };

        Assert.Equal(3, response.TotalPages);
        Assert.True(response.HasNextPage);
        Assert.False(response.HasPreviousPage);
    }

    [Fact]
    public void Server_ApiResponse_Ok_Creates_Success_Envelope()
    {
        var response = Postviora.Api.Common.Responses.ApiResponse<string>.Ok("test_data", 200, "Success", "trace-123");

        Assert.True(response.Success);
        Assert.Equal(200, response.StatusCode);
        Assert.Equal("test_data", response.Data);
        Assert.Equal("Success", response.Message);
        Assert.Equal("trace-123", response.TraceId);
    }
}
