/***********************************************************************************************
*
*   ShopifySettings.cs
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

using System.Text.RegularExpressions;

namespace Shelver.Store;

// This is bound to the Store:Shopify section of the configuration. The values come from user
// secrets in development and environment variables elsewhere, never from a file in the
// repository.
public class ShopifySettings
{
    public const string SectionName = "Store:Shopify";

    // This is the store's permanent domain, such as example.myshopify.com.
    public string Domain { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";

    public bool IsComplete()
    {
        return Domain != "" && ClientId != "" && ClientSecret != "";
    }

    // A custom domain or an admin URL would only fail once a request is sent, so the domain's
    // form is checked first.
    public bool IsDomainValid()
    {
        return Regex.IsMatch(Domain, @"^[a-z0-9][a-z0-9-]*\.myshopify\.com$");
    }
}
