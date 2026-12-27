/***********************************************************************************************
*
*   ShopifyStore.cs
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

using System.Text.Json;

namespace Shelver.Store;

// This implements the store interface with Shopify's GraphQL Admin API. Shelves are entries of
// the app-owned $app:shelf metaobject type. A variant's shelves are its $app.location
// metafield, a list of references to those entries, and its levels are its $app.levels
// metafield, JSON mapping an entry's ID to a list of levels. Other apps cannot read anything
// app-owned, so a variant's shelf names are also written as plain text to its shelver.location
// metafield, which any app can read.
public class ShopifyStore : IStore
{
    private const string ShelfType = "$app:shelf";
    private const string AppNamespace = "$app";
    private const string LocationKey = "location";
    private const string LocationType = "list.metaobject_reference";
    private const string LevelsKey = "levels";
    private const string LevelsType = "json";
    private const string PrintableNamespace = "shelver";
    private const string PrintableType = "single_line_text_field";

    // This is the most nodes Shopify returns in one request.
    private const int PageSize = 250;

    // This is how many products' variants are searched for at once.
    private const int ProductsPerSearch = 50;

    // A variant without its own image shows its product's main image. Pictures are shown at
    // most 80 pixels wide, so Shopify is asked for them at twice that, for sharp screens,
    // instead of the full-size photo.
    private const string VariantFields = """
        fragment VariantFields on ProductVariant {
            id
            title
            sku
            inventoryQuantity
            image { url(transform: { maxWidth: 160, maxHeight: 160 }) }
            product { id title featuredMedia { preview { image { url(transform: { maxWidth: 160, maxHeight: 160 }) } } } }
            location: metafield(namespace: "$app", key: "location") { jsonValue }
            levels: metafield(namespace: "$app", key: "levels") { jsonValue }
            printableLocation: metafield(namespace: "shelver", key: "location") { value }
        }
        """;

    private readonly ShopifyClient _client;

    public ShopifyStore(ShopifyClient client)
    {
        _client = client;
    }

    // Each definition is created only if it is missing, so this is safe to run at every start.
    public async Task CreateDefinitionsAsync()
    {
        const string query = """
            query {
                metaobjectDefinitionByType(type: "$app:shelf") { id }
                location: metafieldDefinitions(first: 1, ownerType: PRODUCTVARIANT, namespace: "$app", key: "location") { nodes { id } }
                levels: metafieldDefinitions(first: 1, ownerType: PRODUCTVARIANT, namespace: "$app", key: "levels") { nodes { id } }
                printableLocation: metafieldDefinitions(first: 1, ownerType: PRODUCTVARIANT, namespace: "shelver", key: "location") { nodes { id } }
            }
            """;
        JsonElement data = await _client.SendAsync(query, new Dictionary<string, object?>());

        string shelfDefinitionId;
        if (data.GetProperty("metaobjectDefinitionByType").ValueKind == JsonValueKind.Null)
        {
            const string createShelf = """
                mutation {
                    metaobjectDefinitionCreate(definition: {
                        type: "$app:shelf", name: "Shelf", displayNameKey: "name",
                        access: { admin: MERCHANT_READ },
                        fieldDefinitions: [
                            { key: "name", name: "Name", type: "single_line_text_field", required: true },
                            { key: "levels", name: "Levels", type: "number_integer", required: true }
                        ]
                    }) { metaobjectDefinition { id } userErrors { message } }
                }
                """;
            JsonElement created = ThrowOnUserErrors((await _client.SendAsync(createShelf, new Dictionary<string, object?>())).GetProperty("metaobjectDefinitionCreate"));
            shelfDefinitionId = created.GetProperty("metaobjectDefinition").GetProperty("id").GetString()!;
        }
        else
        {
            shelfDefinitionId = data.GetProperty("metaobjectDefinitionByType").GetProperty("id").GetString()!;
        }

        if (data.GetProperty("location").GetProperty("nodes").GetArrayLength() == 0)
        {
            const string createLocation = """
                mutation($shelfDefinitionId: String!) {
                    metafieldDefinitionCreate(definition: {
                        namespace: "$app", key: "location", name: "Location", ownerType: PRODUCTVARIANT,
                        type: "list.metaobject_reference",
                        validations: [{ name: "metaobject_definition_id", value: $shelfDefinitionId }],
                        access: { admin: MERCHANT_READ }
                    }) { createdDefinition { id } userErrors { message } }
                }
                """;
            JsonElement createdLocation = await _client.SendAsync(createLocation, new Dictionary<string, object?> { ["shelfDefinitionId"] = shelfDefinitionId });
            ThrowOnUserErrors(createdLocation.GetProperty("metafieldDefinitionCreate"));
        }

        if (data.GetProperty("levels").GetProperty("nodes").GetArrayLength() == 0)
        {
            const string createLevels = """
                mutation {
                    metafieldDefinitionCreate(definition: {
                        namespace: "$app", key: "levels", name: "Levels", ownerType: PRODUCTVARIANT,
                        type: "json",
                        access: { admin: MERCHANT_READ }
                    }) { createdDefinition { id } userErrors { message } }
                }
                """;
            JsonElement createdLevels = await _client.SendAsync(createLevels, new Dictionary<string, object?>());
            ThrowOnUserErrors(createdLevels.GetProperty("metafieldDefinitionCreate"));
        }

        // This namespace is not reserved for the app, so the merchant owns the field and every
        // app with access to products can read it. Merchant-owned fields take no access
        // setting.
        if (data.GetProperty("printableLocation").GetProperty("nodes").GetArrayLength() == 0)
        {
            const string createPrintableLocation = """
                mutation {
                    metafieldDefinitionCreate(definition: {
                        namespace: "shelver", key: "location", name: "Shelf location", ownerType: PRODUCTVARIANT,
                        type: "single_line_text_field",
                        description: "Written by shelver. Changes made here are overwritten."
                    }) { createdDefinition { id } userErrors { message } }
                }
                """;
            JsonElement createdPrintableLocation = await _client.SendAsync(createPrintableLocation, new Dictionary<string, object?>());
            ThrowOnUserErrors(createdPrintableLocation.GetProperty("metafieldDefinitionCreate"));
        }
    }

    public async Task<List<StoreVariant>> GetAllVariantsAsync()
    {
        return await FindVariantsAsync(null);
    }

    // Shopify's search filters take times in UTC, such as '2026-12-25T10:00:00Z'. A product's
    // variants are found by its numeric ID, the end of its global ID, a few products at a time
    // so the search text stays short.
    public async Task<List<StoreVariant>> GetVariantsChangedSinceAsync(DateTimeOffset since)
    {
        string changedSince = $"updated_at:>'{since.UtcDateTime:yyyy-MM-ddTHH:mm:ssZ}'";
        List<StoreVariant> variants = await FindVariantsAsync(changedSince);
        const string productsQuery = """
            query($query: String!, $after: String) {
                products(first: 250, after: $after, query: $query) {
                    nodes { id }
                    pageInfo { hasNextPage endCursor }
                }
            }
            """;
        List<JsonElement> products = await ReadAllPagesAsync(productsQuery, new Dictionary<string, object?> { ["query"] = changedSince }, (JsonElement data) => data.GetProperty("products"));
        foreach (JsonElement[] productsInSearch in products.Chunk(ProductsPerSearch))
        {
            string search = string.Join(" OR ", productsInSearch.Select((JsonElement product) => $"product_id:{product.GetProperty("id").GetString()!.Split('/').Last()}"));
            variants.AddRange(await FindVariantsAsync(search));
        }
        return variants.DistinctBy((StoreVariant variant) => variant.Id).ToList();
    }

    // Without a limit, Shopify stops counting at 10,000.
    public async Task<int> CountVariantsAsync()
    {
        const string query = """
            query {
                productVariantsCount(limit: null) { count }
            }
            """;
        JsonElement data = await _client.SendAsync(query, new Dictionary<string, object?>());
        return data.GetProperty("productVariantsCount").GetProperty("count").GetInt32();
    }

    // IDs that no longer exist are left out.
    public async Task<List<StoreVariant>> GetVariantsAsync(List<string> variantIds)
    {
        const string query = """
            query($ids: [ID!]!) {
                nodes(ids: $ids) { ...VariantFields }
            }
            """ + VariantFields;
        List<StoreVariant> variants = new List<StoreVariant>();
        foreach (string[] idsInRequest in variantIds.Chunk(PageSize))
        {
            JsonElement data = await _client.SendAsync(query, new Dictionary<string, object?> { ["ids"] = idsInRequest });
            variants.AddRange(data.GetProperty("nodes").EnumerateArray().Where((JsonElement node) => node.ValueKind != JsonValueKind.Null).Select(ToStoreVariant));
        }
        return variants;
    }

    public async Task<List<StoreVariant>> GetVariantsOnShelfAsync(string shelfId)
    {
        const string query = """
            query($id: ID!, $after: String) {
                metaobject(id: $id) {
                    referencedBy(first: 250, after: $after) {
                        nodes { referencer { ... on ProductVariant { ...VariantFields } } }
                        pageInfo { hasNextPage endCursor }
                    }
                }
            }
            """ + VariantFields;
        List<JsonElement> nodes = await ReadAllPagesAsync(query, new Dictionary<string, object?> { ["id"] = shelfId }, (JsonElement data) => data.GetProperty("metaobject").ValueKind == JsonValueKind.Null ? default : data.GetProperty("metaobject").GetProperty("referencedBy"));
        return nodes.Select((JsonElement node) => node.GetProperty("referencer")).Where((JsonElement referencer) => referencer.TryGetProperty("id", out JsonElement _)).Select(ToStoreVariant).ToList();
    }

    // Shopify cannot search variants by a metafield, so this reads every variant.
    public async Task<List<StoreVariant>> GetVariantsWithNoShelfAsync()
    {
        return (await GetAllVariantsAsync()).Where((StoreVariant variant) => variant.Shelves.Count == 0).ToList();
    }

    public async Task SetVariantShelvesAsync(List<VariantShelves> changes)
    {
        if (changes.Count > IStore.MaxVariantsPerWrite)
        {
            throw new ArgumentException($"At most {IStore.MaxVariantsPerWrite} variants can be written at once, not {changes.Count}.");
        }
        // Shopify refuses empty text, so an empty printable location is deleted instead of set.
        // Both mutations go in one request and run in order. The set is all or none, but the
        // delete runs even if the set is refused, so a refused write can still remove the
        // printable location of a variant that was being taken off its last shelf.
        const string mutation = """
            mutation($metafields: [MetafieldsSetInput!]!, $deletions: [MetafieldIdentifierInput!]!) {
                metafieldsSet(metafields: $metafields) { userErrors { message } }
                metafieldsDelete(metafields: $deletions) { userErrors { message } }
            }
            """;
        // Shelves with no levels are left out of the levels field.
        List<Dictionary<string, object?>> metafields = new List<Dictionary<string, object?>>();
        List<Dictionary<string, object?>> deletions = new List<Dictionary<string, object?>>();
        foreach (VariantShelves change in changes)
        {
            List<ShelfPlacement> shelves = ShelfPlacement.MergeByShelf(change.Shelves);
            Dictionary<string, List<int>> levels = shelves.Where((ShelfPlacement shelf) => shelf.Levels.Count > 0).ToDictionary((ShelfPlacement shelf) => shelf.ShelfId, (ShelfPlacement shelf) => shelf.Levels);
            metafields.Add(new Dictionary<string, object?> { ["ownerId"] = change.VariantId, ["namespace"] = AppNamespace, ["key"] = LocationKey, ["type"] = LocationType, ["value"] = JsonSerializer.Serialize(shelves.Select((ShelfPlacement shelf) => shelf.ShelfId).ToList()) });
            metafields.Add(new Dictionary<string, object?> { ["ownerId"] = change.VariantId, ["namespace"] = AppNamespace, ["key"] = LevelsKey, ["type"] = LevelsType, ["value"] = JsonSerializer.Serialize(levels) });
            if (change.LocationText == "")
            {
                deletions.Add(new Dictionary<string, object?> { ["ownerId"] = change.VariantId, ["namespace"] = PrintableNamespace, ["key"] = LocationKey });
            }
            else
            {
                metafields.Add(new Dictionary<string, object?> { ["ownerId"] = change.VariantId, ["namespace"] = PrintableNamespace, ["key"] = LocationKey, ["type"] = PrintableType, ["value"] = change.LocationText });
            }
        }
        JsonElement data = await _client.SendAsync(mutation, new Dictionary<string, object?> { ["metafields"] = metafields, ["deletions"] = deletions });
        ThrowOnUserErrors(data.GetProperty("metafieldsSet"));
        ThrowOnUserErrors(data.GetProperty("metafieldsDelete"));
    }

    public async Task<string> CreateShelfAsync(ShelfEntry entry)
    {
        const string mutation = """
            mutation($metaobject: MetaobjectCreateInput!) {
                metaobjectCreate(metaobject: $metaobject) { metaobject { id } userErrors { message } }
            }
            """;
        Dictionary<string, object?> metaobject = new Dictionary<string, object?> { ["type"] = ShelfType, ["fields"] = ShelfFields(entry) };
        JsonElement data = await _client.SendAsync(mutation, new Dictionary<string, object?> { ["metaobject"] = metaobject });
        return ThrowOnUserErrors(data.GetProperty("metaobjectCreate")).GetProperty("metaobject").GetProperty("id").GetString()!;
    }

    public async Task UpdateShelvesAsync(List<ShelfEntry> entries)
    {
        const string mutation = """
            mutation($id: ID!, $metaobject: MetaobjectUpdateInput!) {
                metaobjectUpdate(id: $id, metaobject: $metaobject) { userErrors { message } }
            }
            """;
        foreach (ShelfEntry entry in entries)
        {
            Dictionary<string, object?> metaobject = new Dictionary<string, object?> { ["fields"] = ShelfFields(entry) };
            JsonElement data = await _client.SendAsync(mutation, new Dictionary<string, object?> { ["id"] = entry.Id, ["metaobject"] = metaobject });
            ThrowOnUserErrors(data.GetProperty("metaobjectUpdate"));
        }
    }

    // Shopify removes a deleted entry from every variant's location field itself. Its levels
    // stay in the levels field, where reads ignore them and the next write drops them.
    public async Task DeleteShelfAsync(string shelfId)
    {
        const string mutation = """
            mutation($id: ID!) {
                metaobjectDelete(id: $id) { userErrors { message } }
            }
            """;
        JsonElement data = await _client.SendAsync(mutation, new Dictionary<string, object?> { ["id"] = shelfId });
        ThrowOnUserErrors(data.GetProperty("metaobjectDelete"));
    }

    // This reads every variant matching Shopify's search text, or every variant without one.
    private async Task<List<StoreVariant>> FindVariantsAsync(string? search)
    {
        const string query = """
            query($query: String, $after: String) {
                productVariants(first: 250, after: $after, query: $query) {
                    nodes { ...VariantFields }
                    pageInfo { hasNextPage endCursor }
                }
            }
            """ + VariantFields;
        List<JsonElement> nodes = await ReadAllPagesAsync(query, new Dictionary<string, object?> { ["query"] = search }, (JsonElement data) => data.GetProperty("productVariants"));
        return nodes.Select(ToStoreVariant).ToList();
    }

    // This follows the connection's pages until the last one. The connection selector returns
    // default when the parent object does not exist, which counts as no results.
    private async Task<List<JsonElement>> ReadAllPagesAsync(string query, Dictionary<string, object?> variables, Func<JsonElement, JsonElement> connection)
    {
        List<JsonElement> nodes = new List<JsonElement>();
        string? after = null;
        while (true)
        {
            Dictionary<string, object?> pageVariables = new Dictionary<string, object?>(variables) { ["after"] = after };
            JsonElement page = connection(await _client.SendAsync(query, pageVariables));
            if (page.ValueKind == JsonValueKind.Undefined)
            {
                return nodes;
            }
            nodes.AddRange(page.GetProperty("nodes").EnumerateArray());
            JsonElement pageInfo = page.GetProperty("pageInfo");
            if (!pageInfo.GetProperty("hasNextPage").GetBoolean())
            {
                return nodes;
            }
            after = pageInfo.GetProperty("endCursor").GetString();
        }
    }

    private static List<Dictionary<string, string>> ShelfFields(ShelfEntry entry)
    {
        return new List<Dictionary<string, string>>
        {
            new Dictionary<string, string> { ["key"] = "name", ["value"] = entry.Name },
            new Dictionary<string, string> { ["key"] = "levels", ["value"] = entry.LevelCount.ToString() }
        };
    }

    private static JsonElement ThrowOnUserErrors(JsonElement payload)
    {
        List<string> messages = payload.GetProperty("userErrors").EnumerateArray().Select((JsonElement error) => error.GetProperty("message").GetString()!).ToList();
        if (messages.Count > 0)
        {
            throw new InvalidOperationException($"The store refused the change: {string.Join(" ", messages)}");
        }
        return payload;
    }

    // An empty location field is stored as an empty list, and a variant that was never placed
    // has no field at all. Both mean the variant is on no shelf. Levels are looked up for each
    // shelf in the location field, so levels for any other shelf are ignored.
    private StoreVariant ToStoreVariant(JsonElement node)
    {
        JsonElement product = node.GetProperty("product");
        JsonElement location = node.GetProperty("location");
        JsonElement levels = node.GetProperty("levels");
        List<string> shelfIds = location.ValueKind == JsonValueKind.Null ? new List<string>() : location.GetProperty("jsonValue").EnumerateArray().Select((JsonElement id) => id.GetString()!).ToList();
        Dictionary<string, List<int>> levelsByShelf = levels.ValueKind == JsonValueKind.Null ? new Dictionary<string, List<int>>() : levels.GetProperty("jsonValue").Deserialize<Dictionary<string, List<int>>>()!;
        return new StoreVariant
        {
            Id = node.GetProperty("id").GetString()!,
            ProductTitle = product.GetProperty("title").GetString()!,
            VariantAdminUrl = $"https://{_client.Domain}/admin/products/{NumericId(product.GetProperty("id").GetString()!)}/variants/{NumericId(node.GetProperty("id").GetString()!)}",
            VariantTitle = node.GetProperty("title").GetString()!,
            Sku = node.GetProperty("sku").GetString() ?? "",
            ImageUrl = ReadImageUrl(node.GetProperty("image")) ?? ReadProductImageUrl(product.GetProperty("featuredMedia")),
            TotalQuantity = node.GetProperty("inventoryQuantity").ValueKind == JsonValueKind.Null ? 0 : node.GetProperty("inventoryQuantity").GetInt32(),
            Shelves = shelfIds.Select((string shelfId) => new ShelfPlacement { ShelfId = shelfId, Levels = levelsByShelf.GetValueOrDefault(shelfId) ?? new List<int>() }).ToList(),
            LocationText = node.GetProperty("printableLocation").ValueKind == JsonValueKind.Null ? "" : node.GetProperty("printableLocation").GetProperty("value").GetString()!
        };
    }

    // A global ID such as gid://shopify/Product/123 ends with the number the admin's addresses
    // use.
    private static string NumericId(string globalId)
    {
        return globalId[(globalId.LastIndexOf('/') + 1)..];
    }

    private static string? ReadImageUrl(JsonElement image)
    {
        return image.ValueKind == JsonValueKind.Null ? null : image.GetProperty("url").GetString();
    }

    private static string? ReadProductImageUrl(JsonElement featuredMedia)
    {
        if (featuredMedia.ValueKind == JsonValueKind.Null || featuredMedia.GetProperty("preview").GetProperty("image").ValueKind == JsonValueKind.Null)
        {
            return null;
        }
        return featuredMedia.GetProperty("preview").GetProperty("image").GetProperty("url").GetString();
    }
}
