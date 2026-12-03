using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using server.Infrastructure;
using DbListingStatus = server.Entities.ListingStatus;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace server.Features.Listings;

public static class ReplaceListing
{
    public static void Map(RouteGroupBuilder listings) =>
        listings.MapPut("/{id:int}", Handle)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

    public static async Task<Results<NoContent, NotFound, ForbidHttpResult, ProblemHttpResult>> Handle(
        int id,
        CreateListingRequest request,
        AppDbContext db,
        IHubContext<ListingsHub> hubContext,
        ILogger<ListingsHub> logger,
        CancellationToken cancellationToken,
        ClaimsPrincipal principal)
    {
        
        var listing = await db.Listings
            .Include(l => l.Images)
            .Include(l => l.Category)
            .Include(l => l.User)
            .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);

        if (listing is null)
        {
            return TypedResults.NotFound();
        }
        var email = principal.FindFirstValue("preferred_username")
            ?? principal.FindFirstValue(ClaimTypes.Email)
            ?? principal.FindFirstValue("email")
            ?? principal.FindFirstValue(ClaimTypes.Upn);

        var isAdmin = principal.IsInRole("Admin");

        if (!string.IsNullOrWhiteSpace(email) && !isAdmin &&
            !string.Equals(listing.User?.Email, email, StringComparison.OrdinalIgnoreCase))
        {
            return TypedResults.Forbid();
        }
        var duplicateExists = await db.Listings
            .AnyAsync(l => l.Title == request.Name && l.Id != id,
                cancellationToken);

        if (duplicateExists)
        {
            return TypedResults.Problem(
                "A listing with this name already exists.",
                statusCode: 409);
        }

        listing.Title = request.Name;
        listing.Price = request.Price;
        listing.Description = request.Description ?? "";
        if (request.Location is not null) listing.Location = request.Location.Trim();
        if (request.Condition is not null) listing.Condition = request.Condition.Trim();
        if (request.PickupNote is not null) listing.PickupNote = request.PickupNote.Trim();
        listing.Status = request.Status switch
        {
            ListingStatus.Sold => DbListingStatus.Sold,
            ListingStatus.Archived => DbListingStatus.Archived,
            _ => DbListingStatus.Active
        };

        var mainImage = listing.Images.FirstOrDefault(i => i.IsMain)
            ?? listing.Images.FirstOrDefault();

        if (string.IsNullOrWhiteSpace(request.Image))
        {
            if (mainImage is not null)
            {
                db.Images.Remove(mainImage);
            }
        }
        else if (mainImage is not null)
        {
            mainImage.Url = request.Image;
            mainImage.IsMain = true;
        }
        else
        {
            listing.Images.Add(new server.Entities.ListingImage
            {
                Url = request.Image,
                IsMain = true
            });
        }

        await db.SaveChangesAsync(cancellationToken);

        var updatedResponse = new ListingResponse(
            listing.Id,
            listing.Title,
            listing.Price,
            listing.Description,
            request.Image ?? "",
            $"Posted {listing.CreatedAtUtc:yyyy-MM-dd}",
            listing.Views,
            listing.Inquiries,
            request.Status,
            listing.Category?.Name ?? "Home & Garden",
            listing.Location,
            listing.Condition,
            listing.PickupNote,
            listing.User is null ? null : new SellerDto(
                listing.User.Id, listing.User.Name, listing.User.Rating, listing.User.ItemsSoldCount, listing.User.MemberSinceYear, listing.User.IsVerified)
        );

        var groupName = ListingsHub.GroupName(id);

        using (var activity = NearBuyTelemetry.ActivitySource
            .StartActivity("SignalR.Broadcast", ActivityKind.Internal))
        {
            activity?.SetTag("listing.id", id);
            activity?.SetTag("signalr.group", groupName);

            await hubContext.Clients
                .Groups(groupName)
                .SendAsync("ListingUpdated", updatedResponse, cancellationToken);

            TelemetryLog.ListingBroadcastCompleted(
                logger,
                id,
                groupName);
        }

        return TypedResults.NoContent();
    }
}