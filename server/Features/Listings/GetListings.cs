using Microsoft.EntityFrameworkCore;
using server.Infrastructure;
using System.Security.Claims;

namespace server.Features.Listings;

public static class GetListings
{
    public static void Map(RouteGroupBuilder listings) =>
        listings.MapGet("/", Handle);

    public static async Task<Ok<ListingResponse[]>> Handle(
        AppDbContext db,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken,
        bool mine = false)
    {
        var query = db.Listings
            .AsNoTracking()
            .Include(l => l.Images)
            .Include(l => l.Category)
            .Include(l => l.User)
            .AsQueryable();

        if (mine)
        {
            var email = principal.FindFirstValue("preferred_username")
                ?? principal.FindFirstValue(ClaimTypes.Email)
                ?? principal.FindFirstValue("email")
                ?? principal.FindFirstValue(ClaimTypes.Upn);

            if (!string.IsNullOrWhiteSpace(email))
            {
                query = query.Where(l => l.User != null && l.User.Email == email);
            }
        }
        var listings = await db.Listings
            .AsNoTracking()
            .Include(l => l.Images)
            .Include(l => l.Category)
            .Include(l => l.User)
            .OrderBy(l => l.Id)
            .ToListAsync(cancellationToken);

        var response = listings.Select(l => new ListingResponse(
            l.Id,
            l.Title,
            l.Price,
            l.Description,
            l.Images.FirstOrDefault(i => i.IsMain)?.Url
                ?? l.Images.FirstOrDefault()?.Url
                ?? "",
            $"Posted {l.CreatedAtUtc:yyyy-MM-dd}",
            l.Views,
            l.Inquiries,
            l.Status switch
            {
                server.Entities.ListingStatus.Sold => ListingStatus.Sold,
                server.Entities.ListingStatus.Archived => ListingStatus.Archived,
                _ => ListingStatus.Active
            },
            l.Category?.Name ?? "Home & Garden",
            l.Location,
            l.Condition,
            l.PickupNote,
            l.User is null ? null : new SellerDto(
                l.User.Id, l.User.Name, l.User.Rating, l.User.ItemsSoldCount, l.User.MemberSinceYear, l.User.IsVerified)
        )).ToArray();

        return TypedResults.Ok(response);
    }
}