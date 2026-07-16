using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Localization;
using WarehousePlatform.BlazorApp.Components;
using WarehousePlatform.BlazorApp.Services;
using WarehousePlatform.Sdk.Client;

var builder = WebApplication.CreateBuilder(args);

// Static server-side rendering — this is a BFF; the API token stays on the server (ADR-0014/0016).
builder.Services.AddRazorComponents();

// Bilingual: English (LTR) + Arabic (RTL), chosen via a culture cookie.
var supportedCultures = new[] { new CultureInfo(UiStrings.English), new CultureInfo(UiStrings.Arabic) };
builder.Services.Configure<RequestLocalizationOptions>(o =>
{
    o.DefaultRequestCulture = new RequestCulture(UiStrings.English);
    o.SupportedCultures = supportedCultures;
    o.SupportedUICultures = supportedCultures;
    o.RequestCultureProviders.Insert(0, new CookieRequestCultureProvider());
});

// Cookie auth: the pilot access token is stored server-side in the encrypted auth cookie (BFF) —
// never exposed to browser JS. Login is username/password against the API (ADR-0016), not OIDC.
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.Cookie.Name = "wp.bff";
        o.LoginPath = "/login";
        o.ExpireTimeSpan = TimeSpan.FromHours(8);
    });
builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ApiClientProvider>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStaticFiles();
app.UseRequestLocalization();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapRazorComponents<App>();

// Username/password login: exchange credentials for a token at the API, store it in the auth cookie.
app.MapPost("/auth/login", async (HttpContext ctx, IConfiguration cfg) =>
{
    var form = await ctx.Request.ReadFormAsync();
    var username = form["username"].ToString();
    var password = form["password"].ToString();
    var baseUrl = cfg["Api:BaseUrl"] ?? "http://warehousepro.runasp.net";

    var result = await PilotAuth.LoginAsync(baseUrl, username, password);
    if (result is null)
    {
        return Results.LocalRedirect("/login?error=1");
    }

    var identity = new ClaimsIdentity(
        [new Claim(ClaimTypes.Name, username)], CookieAuthenticationDefaults.AuthenticationScheme);
    var props = new AuthenticationProperties();
    props.StoreTokens([new AuthenticationToken { Name = "access_token", Value = result.AccessToken }]);
    await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity), props);
    return Results.LocalRedirect("/");
});

app.MapPost("/auth/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.LocalRedirect("/login");
});

app.MapGet("/lang/{culture}", (string culture, string? returnUrl, HttpContext ctx) =>
{
    ctx.Response.Cookies.Append(
        CookieRequestCultureProvider.DefaultCookieName,
        CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
        new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true });
    return Results.LocalRedirect(returnUrl ?? "/");
});

app.Run();
