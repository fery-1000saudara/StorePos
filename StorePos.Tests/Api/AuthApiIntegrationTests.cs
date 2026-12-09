using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using StorePos.Application.Common.Models;
using StorePos.Application.Features.Auth.Common;
using StorePos.Domain.Constants;
using StorePos.Tests.Helpers;
using Xunit;

namespace StorePos.Tests.Api;

public class AuthApiIntegrationTests
{
    [Fact]
    public async Task SeededAdmin_CanLogin_AccessMe_AndAccessUsersEndpoint()
    {
        await using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var unauthMe = await client.GetAsync("/api/auth/me");
        unauthMe.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            usernameOrEmail = "admin",
            password = "Admin@12345"
        });
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();
        auth.Should().NotBeNull();
        auth!.AccessToken.Should().NotBeNullOrWhiteSpace();
        auth.RefreshToken.Should().NotBeNullOrWhiteSpace();
        auth.User.Roles.Should().Contain(Roles.Admin);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        var meResponse = await client.GetAsync("/api/auth/me");
        meResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var me = await meResponse.Content.ReadFromJsonAsync<UserDto>();
        me!.Username.Should().Be("admin");
        me.Roles.Should().Contain(Roles.Admin);

        var usersResponse = await client.GetAsync("/api/users?page=1&pageSize=10");
        usersResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var users = await usersResponse.Content.ReadFromJsonAsync<PagedResult<UserDto>>();
        users!.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task Register_InvalidInput_Returns400ValidationProblemDetails()
    {
        await using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/register", new
        {
            username = "a",
            email = "invalid-email",
            fullName = "X",
            password = "123"
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        problem.Should().NotBeNull();
        problem!.Errors.Should().ContainKey("Username");
        problem.Errors.Should().ContainKey("Email");
        problem.Errors.Should().ContainKey("Password");
    }

    [Fact]
    public async Task RegisterAndLoginAsCashier_Gets403OnAdminUsersEndpoint()
    {
        await using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var regResponse = await client.PostAsJsonAsync("/api/auth/register", new
        {
            username = "cashier1",
            email = "cashier1@storepos.local",
            fullName = "Cashier Satu",
            password = "Password@123"
        });
        regResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            usernameOrEmail = "cashier1",
            password = "Password@123"
        });
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth!.AccessToken);

        var usersResponse = await client.GetAsync("/api/users");
        usersResponse.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Refresh_RotatesToken_AndReuseReturns401()
    {
        await using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new
        {
            usernameOrEmail = "admin",
            password = "Admin@12345"
        });
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();

        var refreshResponse = await client.PostAsJsonAsync("/api/auth/refresh", new
        {
            refreshToken = auth!.RefreshToken
        });
        refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotated = await refreshResponse.Content.ReadFromJsonAsync<AuthResponse>();
        rotated!.RefreshToken.Should().NotBe(auth.RefreshToken);

        var reuseResponse = await client.PostAsJsonAsync("/api/auth/refresh", new
        {
            refreshToken = auth.RefreshToken
        });
        reuseResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ForgotAndResetPassword_AllowsLoginWithNewPassword()
    {
        await using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();

        await client.PostAsJsonAsync("/api/auth/register", new
        {
            username = "cashier2",
            email = "cashier2@storepos.local",
            fullName = "Cashier Dua",
            password = "Password@123"
        });

        var forgotResponse = await client.PostAsJsonAsync("/api/auth/forgot-password", new
        {
            email = "cashier2@storepos.local"
        });
        forgotResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var forgot = await forgotResponse.Content.ReadFromJsonAsync<MessageResponse>();
        forgot!.DevToken.Should().NotBeNullOrWhiteSpace();

        var resetResponse = await client.PostAsJsonAsync("/api/auth/reset-password", new
        {
            email = "cashier2@storepos.local",
            token = forgot.DevToken,
            newPassword = "NewPassword@123"
        });
        resetResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var loginNew = await client.PostAsJsonAsync("/api/auth/login", new
        {
            usernameOrEmail = "cashier2",
            password = "NewPassword@123"
        });
        loginNew.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
