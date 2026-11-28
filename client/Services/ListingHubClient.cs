namespace client.Services;

using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.AspNetCore.SignalR.Client;

public interface IListingHubConnection : IAsyncDisposable
{
    HubConnectionState State { get; }
    event Func<string?, Task>? Reconnected;
    Task StartAsync(CancellationToken ct = default);
    Task InvokeSubscribeAsync(int listingId, CancellationToken ct = default);
    Task InvokeUnsubscribeAsync(int listingId, CancellationToken ct = default);
    IDisposable OnListingUpdated<T>(Action<T> handler);
}

public sealed class SignalRListingHubConnection : IListingHubConnection
{
    private readonly HubConnection _connection;

    public SignalRListingHubConnection(string hubUrl, IAccessTokenProvider tokenProvider)
    {
        _connection = new HubConnectionBuilder()
            .WithUrl(hubUrl, options =>
            {
                options.AccessTokenProvider = async () =>
                {
                    var result = await tokenProvider.RequestAccessToken();
                    return result.TryGetToken(out var token) ? token.Value : null;
                };
            })
            .WithAutomaticReconnect()
            .Build();
    }

    public HubConnectionState State => _connection.State;

    public event Func<string?, Task>? Reconnected
    {
        add => _connection.Reconnected += value;
        remove => _connection.Reconnected -= value;
    }

    public Task StartAsync(CancellationToken ct = default) =>
        _connection.StartAsync(ct);

    public Task InvokeSubscribeAsync(int listingId, CancellationToken ct = default) =>
        _connection.InvokeAsync("SubscribeToListing", listingId, ct);

    public Task InvokeUnsubscribeAsync(int listingId, CancellationToken ct = default) =>
        _connection.InvokeAsync("UnsubscribeFromListing", listingId, ct);

    public IDisposable OnListingUpdated<T>(Action<T> handler) =>
        _connection.On("ListingUpdated", handler);

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}

public sealed class ListingHubClient : IAsyncDisposable
{
    private readonly IListingHubConnection? _hub;
    private readonly HashSet<int> _subscribedListingIds = new();
    private readonly SemaphoreSlim _sync = new(1, 1);

    public IReadOnlyCollection<int> SubscribedListingIds => _subscribedListingIds;

    public ListingHubClient(IListingHubConnection? hub = null)
    {
        _hub = hub;
        if (_hub is not null)
        {
            _hub.Reconnected += OnReconnectedAsync;
        }
    }

    private async Task OnReconnectedAsync(string? newConnectionId)
    {
        if (_hub is null) return;

        int[] idsSnapshot;
        await _sync.WaitAsync();
        try
        {
            idsSnapshot = _subscribedListingIds.ToArray();
        }
        finally
        {
            _sync.Release();
        }

        foreach (var id in idsSnapshot)
        {
            await _hub.InvokeSubscribeAsync(id);
        }
    }

    public async Task SubscribeAsync(int listingId, CancellationToken ct = default)
    {
        await _sync.WaitAsync(ct);
        try
        {
            _subscribedListingIds.Add(listingId);
        }
        finally
        {
            _sync.Release();
        }

        if (_hub is null) return;

        if (_hub.State == HubConnectionState.Disconnected)
        {
            await _hub.StartAsync(ct);
        }

        if (_hub.State == HubConnectionState.Connected)
        {
            await _hub.InvokeSubscribeAsync(listingId, ct);
        }
    }

    public async Task UnsubscribeAsync(int listingId, CancellationToken ct = default)
    {
        await _sync.WaitAsync(ct);
        try
        {
            _subscribedListingIds.Remove(listingId);
        }
        finally
        {
            _sync.Release();
        }

        if (_hub is not null && _hub.State == HubConnectionState.Connected)
        {
            await _hub.InvokeUnsubscribeAsync(listingId, ct);
        }
    }

    public IDisposable OnListingUpdated<T>(Action<T> handler) =>
        _hub?.OnListingUpdated(handler) ?? NoopDisposable.Instance;

    public ValueTask DisposeAsync() =>
        _hub?.DisposeAsync() ?? ValueTask.CompletedTask;

    private sealed class NoopDisposable : IDisposable
    {
        public static readonly NoopDisposable Instance = new();
        public void Dispose() { }
    }
}