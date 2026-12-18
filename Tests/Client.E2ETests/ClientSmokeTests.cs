using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace App.Client.E2ETests;

[TestClass]
public sealed class ClientSmokeTests : E2ETestBase
{
    [TestMethod]
    [Timeout(DefaultTestTimeoutMs)]
    public async Task RegisterAndCreateBoardAndCard_WorksEndToEnd()
    {
        await RegisterAndLoginAsync();

        await Expect(Page.Locator("h1")).ToContainTextAsync("Your Work");

        // Create a board from the hub
        await Page.GetByTestId("new-board-btn").ClickAsync();
        var dialog = Page.Locator("app-board-dialog");
        await Expect(dialog).ToBeVisibleAsync();

        var boardTitle = $"Smoke Board {Guid.NewGuid():N}"[..22];
        await dialog.Locator("input[formcontrolname='title']").FillAsync(boardTitle);
        await dialog.Locator("input[formcontrolname='keyPrefix']").FillAsync("SMK");
        await dialog.Locator("button[type='submit']").ClickAsync();
        await Expect(dialog).Not.ToBeVisibleAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(".*/boards/[0-9a-f-]+"));
        await Expect(Page.Locator("h1")).ToContainTextAsync(boardTitle);

        // Create a card in the first column via popup dialog
        var firstColumn = Page.GetByTestId("kanban-column").First;
        await firstColumn.GetByTestId("quick-add-trigger").ClickAsync();
        var createDialog = Page.GetByTestId("create-card-dialog");
        await Expect(createDialog).ToBeVisibleAsync();
        await createDialog.GetByTestId("create-card-title-input").FillAsync("First Kanban card");
        await createDialog.GetByTestId("create-card-submit-btn").ClickAsync();
        await Expect(createDialog).Not.ToBeVisibleAsync();

        var card = Page.GetByTestId("kanban-card").Filter(new() { HasText = "First Kanban card" });
        await Expect(card).ToBeVisibleAsync();
        await Expect(card).ToContainTextAsync("SMK-1");
    }
}
