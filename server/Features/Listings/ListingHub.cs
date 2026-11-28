using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace server.Features.Listings;

[Authorize(Policy = "ReadListings")]
public sealed class ListingsHub : Hub
{
    public const string HubPath = "/hubs/listings";

    public static string GroupName(int listingId) => $"listing:{listingId}";

    public Task SubscribeToListing(int listingId) =>
        Groups.AddToGroupAsync(Context.ConnectionId, GroupName(listingId));

    public Task UnsubscribeFromListing(int listingId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupName(listingId));
}