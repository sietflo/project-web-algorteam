using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using server.Infrastructure;

namespace server.Features.Listings;

public static class DeleteListing
{
    public static void Map(RouteGroupBuilder listings) =>
        listings.MapDelete("/{id:int}", Handle);

    public static async Task<Results<NoContent, NotFound, ForbidHttpResult>> Handle(
        int id,
        AppDbContext db,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var listing = await db.Listings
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

        db.Listings.Remove(listing);
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.NoContent();
    }
}