using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using server.Infrastructure;
using DbListing = server.Entities.Listing;
using DbListingStatus = server.Entities.ListingStatus;

namespace server.Features.Listings;

public sealed record CreateListingRequest(
    [property: Required, StringLength(80)] string Name,
    [property: Range(0, 100000)] decimal Price,
    [property: StringLength(500)] string? Description,
    [property: StringLength(200)] string? Image,
    [property: EnumDataType(typeof(ListingStatus))] ListingStatus Status,
    [property: StringLength(50)] string? Category = null,
    [property: StringLength(100)] string? Location = null,
    [property: StringLength(100)] string? Condition = null,
    [property: StringLength(300)] string? PickupNote = null);

public static class CreateListing
{
    public static void Map(RouteGroupBuilder listings) =>
        listings.MapPost("/", Handle)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

    public static async Task<Results<CreatedAtRoute<ListingResponse>, ProblemHttpResult>> Handle(
        CreateListingRequest request,
        AppDbContext db,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken)
    {
        var exists = await db.Listings
            .AnyAsync(l => l.Title == request.Name, cancellationToken);

        if (exists)
        {
            return TypedResults.Problem(
                "A listing with this name already exists.",
                statusCode: 409);
        }

        var email = principal.FindFirstValue("preferred_username")
            ?? principal.FindFirstValue(ClaimTypes.Email)
            ?? principal.FindFirstValue("email")
            ?? principal.FindFirstValue(ClaimTypes.Upn)
            ?? "maya@example.com";

        var user = await db.Users
            .FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null)
        {
            var displayName = principal.FindFirstValue("name")
                ?? principal.FindFirstValue(ClaimTypes.Name)
                ?? email.Split('@')[0];

            user = new server.Entities.User
            {
                Name = displayName,
                Email = email,
                Rating = 5.0,
                MemberSinceYear = DateTime.UtcNow.Year,
                IsVerified = true
            };

            db.Users.Add(user);
            await db.SaveChangesAsync(cancellationToken);
        }

        var categoryName = string.IsNullOrWhiteSpace(request.Category)
            ? "Home & Garden"
            : request.Category.Trim();

        var category = await db.Categories
            .FirstOrDefaultAsync(c => c.Name == categoryName, cancellationToken);

        if (category is null)
        {
            category = new server.Entities.Category { Name = categoryName };
            db.Categories.Add(category);
            await db.SaveChangesAsync(cancellationToken);
        }

        var listing = new DbListing
        {
            Title = request.Name,
            Price = request.Price,
            Description = request.Description ?? "",
            Location = request.Location?.Trim() ?? "",
            Condition = request.Condition?.Trim() ?? "",
            PickupNote = request.PickupNote?.Trim() ?? "",
            Status = request.Status switch
            {
                ListingStatus.Sold => DbListingStatus.Sold,
                ListingStatus.Archived => DbListingStatus.Archived,
                _ => DbListingStatus.Active
            },
            UserId = user.Id,
            CategoryId = category.Id,
            CreatedAtUtc = DateTime.UtcNow
        };

        if (!string.IsNullOrWhiteSpace(request.Image))
        {
            listing.Images.Add(new server.Entities.ListingImage
            {
                Url = request.Image,
                IsMain = true
            });
        }

        db.Listings.Add(listing);
        await db.SaveChangesAsync(cancellationToken);

        var response = new ListingResponse(
            listing.Id,
            listing.Title,
            listing.Price,
            listing.Description,
            request.Image ?? "",
            $"Posted {listing.CreatedAtUtc:yyyy-MM-dd}",
            listing.Views,
            listing.Inquiries,
            request.Status,
            category.Name,
            listing.Location,
            listing.Condition,
            listing.PickupNote,
            new SellerDto(user.Id, user.Name, user.Rating, user.ItemsSoldCount, user.MemberSinceYear, user.IsVerified)
        );

        return TypedResults.CreatedAtRoute(
            response,
            GetListing.Name,
            new { id = listing.Id });
    }
}