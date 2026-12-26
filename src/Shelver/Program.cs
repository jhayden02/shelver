/***********************************************************************************************
*
*   Program.cs
*
*   Copyright (c) 2026 Josh Hayden (@jhayden02)
*
*   shelver is free software: you can redistribute it and/or modify
*   it under the terms of the GNU General Public License v3.0 as published
*   by the Free Software Foundation.
*
*   shelver is distributed in the hope that it will be useful,
*   but WITHOUT ANY WARRANTY; without even the implied warranty of
*   MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
*   GNU General Public License for more details.
*
*   You should have received a copy of the GNU General Public License
*   along with this program.  If not, see <https://www.gnu.org/licenses/>.
*
***********************************************************************************************/

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shelver.Accounts;
using Shelver.Data;
using Shelver.Models;
using Shelver.Store;

// A first argument naming a command runs that command and exits without starting the website.
// The command's arguments are kept away from the builder, which would read them as settings.
bool isResetAdminCommand = args.Length > 0 && args[0] == ResetAdminCommand.Name;
WebApplicationBuilder builder = WebApplication.CreateBuilder(isResetAdminCommand ? Array.Empty<string>() : args);

// Commands print their own messages, so the framework's log output is turned off for them.
if (isResetAdminCommand)
{
    builder.Logging.ClearProviders();
}

// Add services to the container.
builder.Services.AddControllersWithViews();

// A relative database path is resolved against the project folder rather than the working
// directory, so the same database is used however the app is started.
SqliteConnectionStringBuilder connectionStringBuilder = new SqliteConnectionStringBuilder(builder.Configuration.GetConnectionString("Shelver"));
connectionStringBuilder.DataSource = Path.Combine(builder.Environment.ContentRootPath, connectionStringBuilder.DataSource);
Directory.CreateDirectory(Path.GetDirectoryName(connectionStringBuilder.DataSource)!);
builder.Services.AddDbContext<ShelverDbContext>((DbContextOptionsBuilder options) => options.UseSqlite(connectionStringBuilder.ConnectionString));

// Identity's password rules are all turned off because the credential is a PIN, which
// PinValidator checks instead.
builder.Services.AddIdentity<ShelverUser, IdentityRole>((IdentityOptions options) =>
{
    options.Password.RequiredLength = PinValidator.PinLength;
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredUniqueChars = 1;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    options.Lockout.AllowedForNewUsers = true;
}).AddEntityFrameworkStores<ShelverDbContext>().AddPasswordValidator<PinValidator>();

builder.Services.ConfigureApplicationCookie((CookieAuthenticationOptions options) =>
{
    options.LoginPath = "/Account/SignIn";
    options.LogoutPath = "/Account/SignOut";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Events.OnSigningIn = SessionValidator.StampSignInAsync;
    options.Events.OnValidatePrincipal = SessionValidator.ValidateAsync;
});

builder.Services.AddOptions<SignOutLimitsOptions>().Bind(builder.Configuration.GetSection(SignOutLimitsOptions.SectionName)).Validate((SignOutLimitsOptions limits) => limits.IsValid(), "Every sign-out limit must be greater than zero.").ValidateOnStart();

// One client is shared so its access token is reused until it expires. It is created when the
// store is first used, which is at startup, so missing or invalid settings stop the app there.
ShopifySettings shopifySettings = builder.Configuration.GetSection(ShopifySettings.SectionName).Get<ShopifySettings>() ?? new ShopifySettings();
builder.Services.AddSingleton<ShopifyClient>((IServiceProvider services) => new ShopifyClient(shopifySettings, services.GetRequiredService<TimeProvider>()));
// The store keeps nothing but the shared client, so one is shared too, which lets the search's
// copy of the variants keep checking the store after the request that started the check.
builder.Services.AddSingleton<IStore, ShopifyStore>();
builder.Services.AddSingleton<VariantCatalog>();
builder.Services.AddScoped<VariantShelfWriter>();

// Times are read through TimeProvider so tests can move the clock forward.
builder.Services.AddSingleton(TimeProvider.System);

// Every page requires a signed-in user unless it opts out with [AllowAnonymous], so a new
// controller is protected even if its attributes are forgotten.
builder.Services.AddAuthorization((AuthorizationOptions options) =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
});

WebApplication app = builder.Build();

// Pending migrations are applied at startup because a locally hosted install has no
// separate deployment step to run them. The roles are created afterwards if they are missing.
using (IServiceScope scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<ShelverDbContext>().Database.Migrate();

    RoleManager<IdentityRole> roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (string roleName in Roles.All)
    {
        if (!await roleManager.RoleExistsAsync(roleName))
        {
            IdentityResult result = await roleManager.CreateAsync(new IdentityRole(roleName));
            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"The {roleName} role could not be created: {string.Join(" ", result.Errors.Select((IdentityError error) => error.Description))}");
            }
        }
    }
}

if (isResetAdminCommand)
{
    return await ResetAdminCommand.RunAsync(app.Services, args.Skip(1).ToList(), Console.In, Console.Out, Console.Error);
}

// The store's definitions are created before the first page is served. Commands skip this so
// they work without a store connection.
using (IServiceScope scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<IStore>().CreateDefinitionsAsync();
}

// The search's copy of the variants is read in the background, so pages are served at once. A
// failed read is retried at the next search.
_ = app.Services.GetRequiredService<VariantCatalog>().LoadAsync();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Static files are endpoints too, so they would fall under the sign-in requirement and leave
// the sign-in page without its styles.
app.MapStaticAssets().AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
return 0;

// This makes the compiler-generated Program class public so the test project's
// WebApplicationFactory can start the app.
public partial class Program { }
