namespace client.Services;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using System.Net.Http.Json;
using client.Models;

public class ListingStateService
{
    private readonly HttpClient? _http;

    public ListingStateService(HttpClient? http = null)
    {
        _http = http;
    }

    public List<ListingItem> Items { get; private set; } = new();
    public bool IsLoading { get; set; } = false;
    public string? ErrorMessage { get; set; } = null;

    public string SearchQuery { get; set; } = string.Empty;
    public bool IsAuthenticated { get; private set; } = false;
    public string CurrentUserName { get; private set; } = string.Empty;

    public event Action? OnChange;
    public bool RequiresAuth { get; private set; } = false;
    public virtual async Task LoadItemsAsync()
    {
        IsLoading = true;
        ErrorMessage = null;
        RequiresAuth = false;
        NotifyStateChanged();

        try
        {
            // Fallback для unit-тестів клiєнта без HttpClient
            if (_http is null)
            {
                await Task.Delay(100);
                if (Items.Count == 0)
                    Items = GetMockItems();
                return;
            }

            var dtos = await _http.GetFromJsonAsync<List<ListingApiDto>>("/api/listings");
            Items = dtos?.Select(MapToListingItem).ToList() ?? new();
        }
        catch (AccessTokenNotAvailableException)
        {
            RequiresAuth = true;
            Items = new();
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            ErrorMessage = "Please sign in to view listings.";
            Items = new();
        }
        catch (Exception)
        {
            ErrorMessage = "Failed to load listings. Please try again later.";
        }
        finally
        {
            IsLoading = false;
            NotifyStateChanged();
        }
    }

    public async Task<bool> AddItemAsync(ListingItem item)
    {
        ErrorMessage = null;

        if (_http is null)
        {
            AddItem(item);
            return true;
        }

        try
        {
            var request = new CreateListingApiRequest(
                Name: item.Title,
                Price: item.Price,
                Description: item.Description,
                Image: item.ImageUrls.FirstOrDefault() ?? "/images/placeholder.png",
                Status: item.Status switch
                {
                    "Sold" => 1,
                    "Archived" => 2,
                    _ => 0
                },
                Category: string.IsNullOrWhiteSpace(item.Category) ? "Home" : item.Category,
                Location: item.Location,
                Condition: item.Condition,
                PickupNote: item.PickupNote
            );

            var response = await _http.PostAsJsonAsync("/api/listings", request);

            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                ErrorMessage = $"Failed to create listing ({(int)response.StatusCode}): {errorBody}";
                NotifyStateChanged();
                return false;
            }

            var created = await response.Content.ReadFromJsonAsync<ListingApiDto>();
            if (created is not null)
            {
                var mapped = MapToListingItem(created);
                if (item.ImageUrls.Count > 1)
                    mapped.ImageUrls = item.ImageUrls;
                if (!string.IsNullOrWhiteSpace(item.Location))
                    mapped.Location = item.Location;
                if (!string.IsNullOrWhiteSpace(item.Condition))
                    mapped.Condition = item.Condition;
                if (!string.IsNullOrWhiteSpace(item.PickupNote))
                    mapped.PickupNote = item.PickupNote;

                Items.Add(mapped);
                NotifyStateChanged();
            }

            return true;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error creating listing: {ex.Message}";
            NotifyStateChanged();
            return false;
        }
    }

    public async Task<bool> DeleteItemAsync(int id)
    {
        if (_http is null)
        {
            Items.RemoveAll(x => x.Id == id);
            NotifyStateChanged();
            return true;
        }

        var response = await _http.DeleteAsync($"/api/listings/{id}");
        if (response.IsSuccessStatusCode)
        {
            Items.RemoveAll(x => x.Id == id);
            NotifyStateChanged();
            return true;
        }

        ErrorMessage = $"Failed to delete listing ({(int)response.StatusCode}).";
        NotifyStateChanged();
        return false;
    }

    public ListingItem? GetById(int id) => Items.FirstOrDefault(i => i.Id == id);

    public void AddItem(ListingItem item)
    {
        item.Id = Items.Count > 0 ? Items.Max(x => x.Id) + 1 : 1;
        Items.Add(item);
        NotifyStateChanged();
    }

    private static ListingItem MapToListingItem(ListingApiDto dto) => new()
    {
        Id = dto.Id,
        Title = dto.Name,
        Price = dto.Price,
        Description = dto.Description ?? string.Empty,
        Category = string.IsNullOrWhiteSpace(dto.Category) ? "Home" : dto.Category,
        Location = string.IsNullOrWhiteSpace(dto.Location) ? "Campus Area" : dto.Location,
        Condition = string.IsNullOrWhiteSpace(dto.Condition) ? "Good condition" : dto.Condition,
        PickupNote = string.IsNullOrWhiteSpace(dto.PickupNote) ? "Local pickup preferred." : dto.PickupNote,
        Status = dto.Status switch
        {
            1 => "Sold",
            2 => "Archived",
            _ => "Available"
        },
        ImageUrls = string.IsNullOrWhiteSpace(dto.Image)
            ? new List<string>()
            : new List<string> { dto.Image },
        Seller = dto.Seller is not null
            ? new Seller
            {
                Id = dto.Seller.Id,
                Name = dto.Seller.Name,
                Rating = dto.Seller.Rating,
                ItemsSoldCount = dto.Seller.ItemsSoldCount,
                MemberSinceYear = dto.Seller.MemberSinceYear,
                IsVerified = dto.Seller.IsVerified
            }
            : new Seller
            {
                Id = 101,
                Name = "Campus Seller",
                Rating = 4.9,
                ItemsSoldCount = 12,
                MemberSinceYear = 2024,
                IsVerified = true
            },
        Details = new ItemDetails
        {
            PostedTimeAgo = dto.Posted ?? "Recently"
        }
    };
    private static List<ListingItem> GetMockItems() => new()
    {
        new ListingItem { Id = 1, Title = "Vintage Oak Chair", Price = 85, Category = "Furniture", Location = "North Park" },
        new ListingItem { Id = 2, Title = "Noise-Canceling Headphones", Price = 68, Category = "Electronics", Location = "North Campus" }
    };

    public void Login(string userName = "Maya R.")
    {
        IsAuthenticated = true;
        CurrentUserName = userName;
        NotifyStateChanged();
    }

    public void Logout()
    {
        IsAuthenticated = false;
        CurrentUserName = "Guest";
        NotifyStateChanged();
    }

    private void NotifyStateChanged() => OnChange?.Invoke();
    public void ApplyLiveUpdate(ListingApiDto dto)
    {
        var index = Items.FindIndex(x => x.Id == dto.Id);
        if (index >= 0)
        {
            var existing = Items[index];
            var updated = MapToListingItem(dto);
            updated.Location = existing.Location;
            updated.Condition = existing.Condition;
            updated.PickupNote = existing.PickupNote;
            if (existing.ImageUrls.Count > 1 && updated.ImageUrls.Count <= 1)
                updated.ImageUrls = existing.ImageUrls;

            Items[index] = updated;
        }
        else
        {
            Items.Add(MapToListingItem(dto));
        }

        NotifyStateChanged();
    }
    // DTO
    // DTO
    public sealed record SellerApiDto(
        int Id,
        string Name,
        double Rating,
        int ItemsSoldCount,
        int MemberSinceYear,
        bool IsVerified);

    public sealed record ListingApiDto(
        int Id,
        string Name,
        decimal Price,
        string? Description,
        string? Image,
        string? Posted,
        int Views,
        int Inquiries,
        int Status,
        string? Category,
        string? Location = null,
        string? Condition = null,
        string? PickupNote = null,
        SellerApiDto? Seller = null);

    private sealed record CreateListingApiRequest(
        string Name,
        decimal Price,
        string? Description,
        string? Image,
        int Status,
        string? Category,
        string? Location = null,
        string? Condition = null,
        string? PickupNote = null);
}