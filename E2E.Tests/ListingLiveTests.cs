using Microsoft.Playwright;
using Microsoft.Playwright.Xunit;

public class ListingLiveTests(E2EApp app) : PageTest, IClassFixture<E2EApp>
{
    [Fact]
    public async Task A_replaced_listing_reaches_an_open_page_without_a_reload()
    {
        var created = await app.Api.PostAsJsonAsync("/api/listings", Body("Old title"));
        created.EnsureSuccessStatusCode();
        var listing = (await created.Content.ReadFromJsonAsync<ListingResponse>())!;

        await Page.GotoAsync($"{app.Client.Url}listings/{listing.Id}");
        await Expect(Title("Old title")).ToBeVisibleAsync(new() { Timeout = 15_000 });

        // Сторінка підписується на SignalR після завантаження, тож PUT повторюється, доки нова назва не з'явиться
        for (var attempt = 1; ; attempt++)
        {
            (await app.Api.PutAsJsonAsync($"/api/listings/{listing.Id}", Body("New title"))).EnsureSuccessStatusCode();
            try
            {
                await Expect(Title("New title")).ToBeVisibleAsync(new() { Timeout = 1_000 });
                break;
            }
            catch (PlaywrightException) when (attempt < 15) { }
        }
    }

    private ILocator Title(string title) =>
        Page.GetByRole(AriaRole.Heading, new() { Name = title, Exact = true });

    private static object Body(string name) =>
        new { name, price = 120m, description = "E2E", image = "/e2e.png", status = 0 };
}
