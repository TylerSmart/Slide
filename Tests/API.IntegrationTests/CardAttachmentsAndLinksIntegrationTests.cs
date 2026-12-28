using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using App.Core.Authentication;
using App.Core.Boards;
using App.Core.Cards;
using App.Core.Notifications;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace App.API.IntegrationTests;

[TestClass]
public sealed class CardAttachmentsAndLinksIntegrationTests
{
    private AppWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;
    private HttpClient _outsiderClient = null!;
    private HttpClient _anonClient = null!;

    [TestInitialize]
    public void Setup()
    {
        _factory = new AppWebApplicationFactory();
        _client = _factory.CreateClient();
        _outsiderClient = _factory.CreateClient();
        _anonClient = _factory.CreateClient();
    }

    [TestCleanup]
    public void Cleanup()
    {
        _client.Dispose();
        _outsiderClient.Dispose();
        _anonClient.Dispose();
        _factory.Dispose();
    }

    [TestMethod]
    public async Task Attachments_UploadThumbnailCoverSecurityAndDelete_WorkEndToEnd()
    {
        await RegisterAndAuthenticateAsync(_client, "att@example.com", "attuser");
        await RegisterAndAuthenticateAsync(_outsiderClient, "outsider@example.com", "outsider");

        var boardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(Title: "Media Board", KeyPrefix: "MED")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var col = board.Columns[0];

        var cardResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards",
            new CreateCardRequest(col.Id, Title: "Design Mockups")
        );
        var card = await cardResp.Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(card);

        // Upload valid BMP image
        var bmpBytes = CreateBmpBytes(160, 120);
        using var imgForm = new MultipartFormDataContent();
        var imgContent = new ByteArrayContent(bmpBytes);
        imgContent.Headers.ContentType = new MediaTypeHeaderValue("image/bmp");
        imgForm.Add(imgContent, "file", "hero-banner.bmp");

        var imgUploadResp = await _client.PostAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/attachments",
            imgForm
        );
        Assert.AreEqual(HttpStatusCode.Created, imgUploadResp.StatusCode);
        var imgAttachment = await imgUploadResp.Content.ReadFromJsonAsync<CardAttachmentDto>();
        Assert.IsNotNull(imgAttachment);
        Assert.IsTrue(imgAttachment.IsImage);
        Assert.IsTrue(imgAttachment.HasThumbnail);

        // Upload non-image file
        using var txtForm = new MultipartFormDataContent();
        var txtContent = new ByteArrayContent(Encoding.UTF8.GetBytes("spec details"));
        txtContent.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        txtForm.Add(txtContent, "file", "notes.txt");

        var txtUploadResp = await _client.PostAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/attachments",
            txtForm
        );
        Assert.AreEqual(HttpStatusCode.Created, txtUploadResp.StatusCode);
        var txtAttachment = await txtUploadResp.Content.ReadFromJsonAsync<CardAttachmentDto>();
        Assert.IsNotNull(txtAttachment);
        Assert.IsFalse(txtAttachment.IsImage);

        // Non-image cannot be set as card cover
        var badCoverResp = await _client.PutAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/attachments/{txtAttachment.Id}/cover",
            null
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, badCoverResp.StatusCode);

        // Image can be set as cover
        var setCoverResp = await _client.PutAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/attachments/{imgAttachment.Id}/cover",
            null
        );
        Assert.AreEqual(HttpStatusCode.OK, setCoverResp.StatusCode);
        var summaryAfterCover = await setCoverResp.Content.ReadFromJsonAsync<CardSummaryDto>();
        Assert.IsNotNull(summaryAfterCover);
        Assert.AreEqual(imgAttachment.Id, summaryAfterCover.CoverAttachmentId);

        // Authenticated download includes nosniff + attachment filename; thumbnail is image/webp
        var dlResp = await _client.GetAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/attachments/{txtAttachment.Id}/download"
        );
        Assert.AreEqual(HttpStatusCode.OK, dlResp.StatusCode);
        Assert.AreEqual("nosniff", dlResp.Headers.GetValues("X-Content-Type-Options").First());
        Assert.AreEqual("spec details", await dlResp.Content.ReadAsStringAsync());

        var thumbResp = await _client.GetAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/attachments/{imgAttachment.Id}/thumbnail"
        );
        Assert.AreEqual(HttpStatusCode.OK, thumbResp.StatusCode);
        Assert.AreEqual("image/webp", thumbResp.Content.Headers.ContentType?.MediaType);

        // Outsider cannot access attachment endpoints
        var outsiderDl = await _outsiderClient.GetAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/attachments/{imgAttachment.Id}/download"
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, outsiderDl.StatusCode);

        // Public share can ONLY load active cover thumbnail, never arbitrary attachments
        var shareResp = await _client.PutAsJsonAsync(
            $"/api/boards/{board.Id}/sharing/link",
            new UpsertBoardShareLinkRequest(IsActive: true)
        );
        var shareLink = await shareResp.Content.ReadFromJsonAsync<BoardShareLinkDto>();
        Assert.IsNotNull(shareLink);

        var pubCoverThumb = await _anonClient.GetAsync(
            $"/api/share/{shareLink.Token}/cards/{card.Id}/attachments/{imgAttachment.Id}/thumbnail"
        );
        Assert.AreEqual(HttpStatusCode.OK, pubCoverThumb.StatusCode);

        var pubOtherThumb = await _anonClient.GetAsync(
            $"/api/share/{shareLink.Token}/cards/{card.Id}/attachments/{txtAttachment.Id}/thumbnail"
        );
        Assert.AreEqual(HttpStatusCode.NotFound, pubOtherThumb.StatusCode);

        // Deleting cover attachment clears CoverAttachmentId cleanly
        var delResp = await _client.DeleteAsync(
            $"/api/boards/{board.Id}/cards/{card.Id}/attachments/{imgAttachment.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, delResp.StatusCode);

        var refreshed = await _client.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{card.Id}"
        );
        Assert.IsNotNull(refreshed);
        Assert.IsNull(refreshed.CoverAttachmentId);
        Assert.HasCount(1, refreshed.Attachments);
    }

    [TestMethod]
    public async Task CardLinks_BlockingStateStageTransitionsAndCyclePrevention_WorkEndToEnd()
    {
        await RegisterAndAuthenticateAsync(_client, "links@example.com", "linksuser");

        var boardResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(Title: "Dependency Board", KeyPrefix: "DEP")
        );
        var board = await boardResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(board);
        var backlogCol = board.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var doneCol = board.Columns.First(c => c.Stage == ColumnStage.Done);

        var c1 = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(backlogCol.Id, Title: "Foundation")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        var c2 = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{board.Id}/cards",
                new CreateCardRequest(backlogCol.Id, Title: "Feature UI")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(c1);
        Assert.IsNotNull(c2);

        // c1 blocks c2
        var linkResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{c1.Id}/links",
            new CreateCardLinkRequest(c2.Id, CardLinkDirection.Blocks)
        );
        Assert.AreEqual(HttpStatusCode.Created, linkResp.StatusCode);
        var createdLink = await linkResp.Content.ReadFromJsonAsync<CardLinkViewDto>();
        Assert.IsNotNull(createdLink);

        var c2Detail = await _client.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{c2.Id}"
        );
        Assert.IsNotNull(c2Detail);
        Assert.IsTrue(c2Detail.IsBlocked);
        Assert.AreEqual(1, c2Detail.ActiveBlockerCount);
        Assert.AreEqual(CardLinkDirection.BlockedBy, c2Detail.Links[0].Direction);

        // Cycle prevention: c2 cannot block c1
        var cycleResp = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{c2.Id}/links",
            new CreateCardLinkRequest(c1.Id, CardLinkDirection.Blocks)
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, cycleResp.StatusCode);

        // Moving blocker c1 into Done unblocks c2
        await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{c1.Id}/move",
            new MoveCardRequest(doneCol.Id)
        );

        var c2AfterDone = await _client.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{board.Id}/cards/{c2.Id}"
        );
        Assert.IsNotNull(c2AfterDone);
        Assert.IsFalse(c2AfterDone.IsBlocked);
        Assert.AreEqual(0, c2AfterDone.ActiveBlockerCount);

        // RelatedTo duplicate in reverse direction rejected with 409 Conflict
        var rel1 = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{c1.Id}/links",
            new CreateCardLinkRequest(c2.Id, CardLinkDirection.RelatedTo)
        );
        Assert.AreEqual(HttpStatusCode.Created, rel1.StatusCode);

        var relDup = await _client.PostAsJsonAsync(
            $"/api/boards/{board.Id}/cards/{c2.Id}/links",
            new CreateCardLinkRequest(c1.Id, CardLinkDirection.RelatedTo)
        );
        Assert.AreEqual(HttpStatusCode.Conflict, relDup.StatusCode);

        // Delete blocking link
        var delLink = await _client.DeleteAsync(
            $"/api/boards/{board.Id}/cards/{c1.Id}/links/{createdLink.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, delLink.StatusCode);
    }

    [TestMethod]
    public async Task CrossBoardLinks_ViewerAccessRedaction_ParentOfReconciliation_AndCardUnblockedNotifications_Work()
    {
        await RegisterAndAuthenticateAsync(_client, "xbowner@example.com", "xbowner");
        var memberAuth = await RegisterAndAuthenticateAsync(
            _outsiderClient,
            "xbmember@example.com",
            "xbmember"
        );

        var boardAResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(Title: "Shared Frontend", KeyPrefix: "FE")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardAResp.StatusCode);
        var boardA = await boardAResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(boardA);

        var boardBResp = await _client.PostAsJsonAsync(
            "/api/boards",
            new CreateBoardRequest(Title: "Secret Platform", KeyPrefix: "SEC")
        );
        Assert.AreEqual(HttpStatusCode.Created, boardBResp.StatusCode);
        var boardB = await boardBResp.Content.ReadFromJsonAsync<BoardDetailDto>();
        Assert.IsNotNull(boardB);

        // Add xbmember to Board A as Editor, but NOT to Board B
        var addMemberResp = await _client.PostAsJsonAsync(
            $"/api/boards/{boardA.Id}/sharing/members",
            new AddBoardMemberRequest("xbmember", BoardRole.Editor)
        );
        Assert.AreEqual(HttpStatusCode.Created, addMemberResp.StatusCode);

        var aBacklog = boardA.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var bBacklog = boardB.Columns.First(c => c.Stage == ColumnStage.Backlog);
        var bDone = boardB.Columns.First(c => c.Stage == ColumnStage.Done);

        var aParent = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{boardA.Id}/cards",
                new CreateCardRequest(aBacklog.Id, Title: "Parent Epic")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        var aChild = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{boardA.Id}/cards",
                new CreateCardRequest(
                    aBacklog.Id,
                    Title: "UI Consumer",
                    AssigneeIds: [memberAuth.Id]
                )
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        var bBlocker = await (
            await _client.PostAsJsonAsync(
                $"/api/boards/{boardB.Id}/cards",
                new CreateCardRequest(bBacklog.Id, Title: "Secret API Migration")
            )
        ).Content.ReadFromJsonAsync<CardDetailDto>();
        Assert.IsNotNull(aParent);
        Assert.IsNotNull(aChild);
        Assert.IsNotNull(bBlocker);

        // Non-member cannot link across to private Board B
        var forbiddenCrossResp = await _outsiderClient.PostAsJsonAsync(
            $"/api/boards/{boardA.Id}/cards/{aChild.Id}/links",
            new CreateCardLinkRequest(bBlocker.Id, CardLinkDirection.BlockedBy)
        );
        Assert.AreEqual(HttpStatusCode.Forbidden, forbiddenCrossResp.StatusCode);

        // Cross-board ParentOf is disallowed
        var badCrossParent = await _client.PostAsJsonAsync(
            $"/api/boards/{boardA.Id}/cards/{aParent.Id}/links",
            new CreateCardLinkRequest(bBlocker.Id, CardLinkDirection.ParentOf)
        );
        Assert.AreEqual(HttpStatusCode.BadRequest, badCrossParent.StatusCode);

        // Owner creates cross-board Blocks link: bBlocker -> aChild
        var crossBlockResp = await _client.PostAsJsonAsync(
            $"/api/boards/{boardA.Id}/cards/{aChild.Id}/links",
            new CreateCardLinkRequest(bBlocker.Id, CardLinkDirection.BlockedBy)
        );
        Assert.AreEqual(HttpStatusCode.Created, crossBlockResp.StatusCode);
        var crossLink = await crossBlockResp.Content.ReadFromJsonAsync<CardLinkViewDto>();
        Assert.IsNotNull(crossLink);
        Assert.AreEqual(boardB.Id, crossLink.OtherBoardId);
        Assert.AreEqual("Secret Platform", crossLink.OtherBoardTitle);
        Assert.IsFalse(crossLink.IsRestricted);

        // Owner sees unredacted target details; Board A collaborator without Board B access sees RESTRICTED
        var ownerChildView = await _client.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{boardA.Id}/cards/{aChild.Id}"
        );
        Assert.IsNotNull(ownerChildView);
        Assert.IsTrue(ownerChildView.IsBlocked);
        Assert.AreEqual(bBlocker.CardKey, ownerChildView.Links[0].OtherCardKey);
        Assert.IsFalse(ownerChildView.Links[0].IsRestricted);

        var memberChildView = await _outsiderClient.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{boardA.Id}/cards/{aChild.Id}"
        );
        Assert.IsNotNull(memberChildView);
        Assert.IsTrue(memberChildView.IsBlocked);
        Assert.AreEqual("RESTRICTED", memberChildView.Links[0].OtherCardKey);
        Assert.IsNull(memberChildView.Links[0].OtherBoardId);
        Assert.IsTrue(memberChildView.Links[0].IsRestricted);

        // Completing the sole blocker on Board B fires NotificationType.CardUnblocked to aChild assignee
        var completeBlocker = await _client.PostAsJsonAsync(
            $"/api/boards/{boardB.Id}/cards/{bBlocker.Id}/move",
            new MoveCardRequest(bDone.Id)
        );
        Assert.AreEqual(HttpStatusCode.OK, completeBlocker.StatusCode);

        var feed = await _outsiderClient.GetFromJsonAsync<NotificationFeedDto>(
            "/api/notifications?unreadOnly=true"
        );
        Assert.IsNotNull(feed);
        Assert.IsTrue(
            feed.Items.Any(n => n.Type == NotificationType.CardUnblocked && n.CardId == aChild.Id)
        );

        // Same-board ParentOf link sets Card.ParentCardId, and DeleteLinkAsync clears it
        var parentLinkResp = await _client.PostAsJsonAsync(
            $"/api/boards/{boardA.Id}/cards/{aParent.Id}/links",
            new CreateCardLinkRequest(aChild.Id, CardLinkDirection.ParentOf)
        );
        Assert.AreEqual(HttpStatusCode.Created, parentLinkResp.StatusCode);
        var createdParentLink = await parentLinkResp.Content.ReadFromJsonAsync<CardLinkViewDto>();
        Assert.IsNotNull(createdParentLink);

        var syncedChild = await _client.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{boardA.Id}/cards/{aChild.Id}"
        );
        Assert.AreEqual(aParent.Id, syncedChild?.ParentCardId);

        var delParentLink = await _client.DeleteAsync(
            $"/api/boards/{boardA.Id}/cards/{aParent.Id}/links/{createdParentLink.Id}"
        );
        Assert.AreEqual(HttpStatusCode.NoContent, delParentLink.StatusCode);

        var clearedChild = await _client.GetFromJsonAsync<CardDetailDto>(
            $"/api/boards/{boardA.Id}/cards/{aChild.Id}"
        );
        Assert.IsNull(clearedChild?.ParentCardId);
    }

    private static async Task<AuthResponse> RegisterAndAuthenticateAsync(
        HttpClient client,
        string email,
        string username
    )
    {
        var resp = await client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest(email, username, "Password123!")
        );
        resp.EnsureSuccessStatusCode();
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.IsNotNull(auth);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.Token
        );
        return auth;
    }

    private static byte[] CreateBmpBytes(int width, int height)
    {
        var rowStride = (width * 3 + 3) & ~3;
        var pixelSize = rowStride * height;
        var totalSize = 54 + pixelSize;
        var bytes = new byte[totalSize];

        bytes[0] = (byte)'B';
        bytes[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2, 4), totalSize);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(10, 4), 54);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14, 4), 40);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18, 4), width);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22, 4), height);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(26, 2), 1);
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(28, 2), 24);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(34, 4), pixelSize);

        return bytes;
    }
}
