/***********************************************************************************************
*
*   BuildingsPageTests.cs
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

using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shelver.Data;
using Shelver.Models;

namespace Shelver.Tests.Integration;

// Each test starts the whole app with its own empty database, so tests never see each
// other's buildings.
public class BuildingsPageTests
{
    [Fact]
    public async Task GetIndex_NoBuildings_ShowsOnlyCreateButton()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        HttpResponseMessage response = await client.GetAsync("/Buildings");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("building-empty", body);
        Assert.Contains("Create building", body);
        Assert.DoesNotContain("<table", body);
    }

    [Fact]
    public async Task PostCreate_ValidForm_RedirectsToEdit()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator, new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        HttpResponseMessage response = await PostCreateAsync(client, "Warehouse", "65.5", "40");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Matches(@"^/Buildings/Edit/\d+$", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task PostCreate_ValidForm_SavesBuildingInSetupState()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        await PostCreateAsync(client, "Warehouse", "65.5", "40");

        using IServiceScope scope = factory.Services.CreateScope();
        ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
        Building building = await database.Buildings.SingleAsync();
        Assert.Equal("Warehouse", building.Name);
        Assert.Equal(19964, building.WidthMm);
        Assert.Equal(12192, building.HeightMm);
        Assert.Equal(BuildingState.Setup, building.State);
    }

    [Fact]
    public async Task PostCreate_BlankName_ShowsValidationError()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        HttpResponseMessage response = await PostCreateAsync(client, "", "65.5", "40");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The Name field is required.", body);
    }

    [Fact]
    public async Task PostCreate_WidthOutOfRange_ShowsValidationError()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        HttpResponseMessage response = await PostCreateAsync(client, "Warehouse", "0", "40");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The field Width (ft) must be between 3 and 3000.", body);
    }

    [Fact]
    public async Task GetIndex_AfterCreate_ListsBuilding()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "65.5", "40");

        HttpResponseMessage response = await client.GetAsync("/Buildings");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Contains("<table", body);
        Assert.Contains("Warehouse", body);
        Assert.Contains("65.5 &times; 40 ft", body);
        Assert.DoesNotContain("building-empty", body);
    }

    [Fact]
    public async Task GetEdit_UnknownId_ReturnsNotFound()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        HttpResponseMessage response = await client.GetAsync("/Buildings/Edit/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // This submits the create form the way a browser does: it loads the form first so the
    // client holds the antiforgery cookie, then posts the matching token from the form.
    private static async Task<HttpResponseMessage> PostCreateAsync(HttpClient client, string name, string widthFeet, string heightFeet)
    {
        string formPage = await client.GetStringAsync("/Buildings/Create");
        string antiforgeryToken = Regex.Match(formPage, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;

        Dictionary<string, string> fields = new Dictionary<string, string>
        {
            ["Name"] = name,
            ["WidthFeet"] = widthFeet,
            ["HeightFeet"] = heightFeet,
            ["__RequestVerificationToken"] = antiforgeryToken
        };
        return await client.PostAsync("/Buildings/Create", new FormUrlEncodedContent(fields));
    }
}
