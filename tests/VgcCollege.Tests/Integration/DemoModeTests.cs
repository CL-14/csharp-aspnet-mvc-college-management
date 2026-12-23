using System.Net;
using Microsoft.AspNetCore.Hosting;

namespace VgcCollege.Tests.Integration;

/// <summary>The app as the public demo runs it (Demo:Enabled = true).</summary>
public class DemoAppFactory : CollegeAppFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Demo:Enabled", "true");
    }
}

public class DemoModeTests(DemoAppFactory factory) : IClassFixture<DemoAppFactory>
{
    [Theory]
    [InlineData("/Identity/Account/Register")]
    [InlineData("/Identity/Account/Manage")]
    [InlineData("/Identity/Account/Manage/ChangePassword")]
    [InlineData("/Identity/Account/Manage/DeletePersonalData")]
    [InlineData("/Identity/Account/ForgotPassword")]
    public async Task Account_pages_that_change_users_are_switched_off(string url)
    {
        var client = await factory.LoginAsAdminAsync();

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Login_page_offers_one_click_sign_in()
    {
        var html = await factory.CreateAnonymousClient().GetStringAsync("/Identity/Account/Login");

        Assert.Contains("Click an account to sign in", html);
        Assert.Contains("document.forms[0].submit();", html);
    }

    [Fact]
    public async Task Demo_accounts_can_still_sign_in_and_see_the_banner()
    {
        var client = await factory.LoginAsAdminAsync();

        var html = await client.GetStringAsync("/Admin");

        Assert.Contains("Public demo with made-up data", html);
    }
}

public class NormalModeTests(CollegeAppFactory factory) : IClassFixture<CollegeAppFactory>
{
    [Fact]
    public async Task Login_page_only_autofills_outside_the_demo()
    {
        var html = await factory.CreateAnonymousClient().GetStringAsync("/Identity/Account/Login");

        Assert.Contains("Click any row to autofill credentials", html);
        Assert.DoesNotContain("document.forms[0].submit();", html);
    }
}
