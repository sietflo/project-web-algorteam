namespace server.Features.Listings;

public enum ListingStatus { Active, Sold, Archived }

public sealed record SellerDto(
    int Id,
    string Name,
    double Rating,
    int ItemsSoldCount,
    int MemberSinceYear,
    bool IsVerified);

public sealed record Listing(
    int Id, string Name, decimal Price, string Description, string Image,
    string Posted, int Views, int Inquiries, ListingStatus Status, string Category = "Home & Garden");

public sealed record ListingResponse(
    int Id, string Name, decimal Price, string Description, string Image,
    string Posted, int Views, int Inquiries, ListingStatus Status, string Category = "Home & Garden",
    string Location = "", string Condition = "", string PickupNote = "", SellerDto? Seller = null)
{
    public static ListingResponse From(Listing l) =>
        new(l.Id, l.Name, l.Price, l.Description, l.Image, l.Posted, l.Views, l.Inquiries, l.Status, l.Category);
}