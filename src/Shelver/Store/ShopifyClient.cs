/***********************************************************************************************
*
*   ShopifyClient.cs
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

using System.Net.Http.Json;
using System.Text.Json;

namespace Shelver.Store;

// This sends GraphQL requests to the store's Admin API. It gets an access token with the
// client credentials grant and requests a new one shortly before the old one expires.
public class ShopifyClient
{
    public const string ApiVersion = "2026-10";

    private static readonly TimeSpan TokenRenewalMargin = TimeSpan.FromMinutes(5);

    private readonly HttpClient _httpClient = new HttpClient();
    private readonly ShopifySettings _settings;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _tokenLock = new SemaphoreSlim(1, 1);
    private string _token = "";
    private DateTimeOffset _tokenRenewsAt = DateTimeOffset.MinValue;

    public ShopifyClient(ShopifySettings settings, TimeProvider clock)
    {
        if (!settings.IsComplete())
        {
            throw new InvalidOperationException("Store:Shopify:Domain, Store:Shopify:ClientId, and Store:Shopify:ClientSecret must all be set.");
        }
        if (!settings.IsDomainValid())
        {
            throw new InvalidOperationException($"Store:Shopify:Domain must be the store's myshopify.com domain, such as example.myshopify.com, not {settings.Domain}.");
        }
        _settings = settings;
        _clock = clock;
    }

    // This returns the response's data. Errors in the request itself are thrown; errors in a
    // mutation's input come back in its userErrors, which the caller checks.
    // This is the store's permanent domain, which also leads to the store's admin.
    public string Domain => _settings.Domain;

    public async Task<JsonElement> SendAsync(string query, Dictionary<string, object?> variables)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, $"https://{_settings.Domain}/admin/api/{ApiVersion}/graphql.json");
        request.Headers.Add("X-Shopify-Access-Token", await GetTokenAsync());
        request.Content = JsonContent.Create(new Dictionary<string, object?> { ["query"] = query, ["variables"] = variables });
        using HttpResponseMessage response = await _httpClient.SendAsync(request);
        response.EnsureSuccessStatusCode();
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        if (body.TryGetProperty("errors", out JsonElement errors))
        {
            throw new InvalidOperationException($"The store refused the request: {errors}");
        }
        return body.GetProperty("data");
    }

    private async Task<string> GetTokenAsync()
    {
        await _tokenLock.WaitAsync();
        try
        {
            if (_clock.GetUtcNow() < _tokenRenewsAt)
            {
                return _token;
            }
            Dictionary<string, string> form = new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = _settings.ClientId,
                ["client_secret"] = _settings.ClientSecret
            };
            using HttpResponseMessage response = await _httpClient.PostAsync($"https://{_settings.Domain}/admin/oauth/access_token", new FormUrlEncodedContent(form));
            response.EnsureSuccessStatusCode();
            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
            _token = body.GetProperty("access_token").GetString()!;
            _tokenRenewsAt = _clock.GetUtcNow().AddSeconds(body.GetProperty("expires_in").GetInt32()) - TokenRenewalMargin;
            return _token;
        }
        finally
        {
            _tokenLock.Release();
        }
    }
}
