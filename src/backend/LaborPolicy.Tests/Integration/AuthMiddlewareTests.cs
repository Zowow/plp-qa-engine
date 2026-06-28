using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FluentAssertions;
using LaborPolicy.Core.Constants;
using LaborPolicy.Tests.Helpers;

namespace LaborPolicy.Tests.Integration;

public class AuthMiddlewareTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly HttpClient _client;

    public AuthMiddlewareTests(CustomWebApplicationFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task GetHealth_WithoutToken_ReturnsOk()
    {
        // Act
        var response = await _client.GetAsync("/health");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task GetAuth_WithoutToken_ReturnsUnauthorized()
    {
        // Act
        var response = await _client.GetAsync("/api/test/auth");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetAuth_WithExpiredToken_ReturnsUnauthorized()
    {
        // Arrange
        var token = MockJwtTokens.GenerateToken("u1", Roles.Employee, ["s1"], expirationMinutes: -10);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await _client.GetAsync("/api/test/auth");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetAuth_WithValidToken_ReturnsOkAndExtractsClaims()
    {
        // Arrange
        var token = MockJwtTokens.GenerateToken("user123", Roles.Employee, ["dept-hr", "dept-it"]);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await _client.GetAsync("/api/test/auth");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        var content = await response.Content.ReadAsStringAsync();
        var json = JsonDocument.Parse(content);
        
        json.RootElement.GetProperty("userId").GetString().Should().Be("user123");
        json.RootElement.GetProperty("role").GetString().Should().Be(Roles.Employee);
        json.RootElement.GetProperty("documentScopeIds").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task GetAdmin_WithEmployeeToken_ReturnsForbidden()
    {
        // Arrange
        var token = MockJwtTokens.GenerateToken("u1", Roles.Employee, ["s1"]);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await _client.GetAsync("/api/test/admin");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetAdmin_WithHRAdminToken_ReturnsOk()
    {
        // Arrange
        var token = MockJwtTokens.GenerateToken("u1", Roles.HRAdmin, ["s1"]);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await _client.GetAsync("/api/test/admin");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
