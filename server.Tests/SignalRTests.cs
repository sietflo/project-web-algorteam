using System.Net;
using System.Net.Http.Json;
using client.Services;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

public class SignalRTests(ApiFactory app) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _http = app.CreateClient();

    private HubConnection CreateHubConnection()
    {
        var token = _http.DefaultRequestHeaders.Authorization!.Parameter!;

        return new HubConnectionBuilder()
            .WithUrl(new Uri(app.Server.BaseAddress, "/hubs/listings"), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => app.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
    }

    [Fact]
    public async Task Saving_listing_sends_message_only_to_groups_subscribed_to_that_listing()
    {
        var res1 = await _http.PostAsJsonAsync("/api/listings", new
        {
            name = $"SignalR Item A {Guid.NewGuid():N}",
            price = 100m,
            description = "Desc A",
            image = "/a.png",
            status = 0
        });
        var item1 = await res1.Content.ReadFromJsonAsync<ListingResponse>();

        var res2 = await _http.PostAsJsonAsync("/api/listings", new
        {
            name = $"SignalR Item B {Guid.NewGuid():N}",
            price = 200m,
            description = "Desc B",
            image = "/b.png",
            status = 0
        });
        var item2 = await res2.Content.ReadFromJsonAsync<ListingResponse>();

        await using var clientSubscribedTo1 = CreateHubConnection();
        await using var clientSubscribedTo2 = CreateHubConnection();

        var receivedByClient1 = new TaskCompletionSource<ListingResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        var receivedByClient2 = false;

        clientSubscribedTo1.On<ListingResponse>("ListingUpdated", dto => receivedByClient1.TrySetResult(dto));
        clientSubscribedTo2.On<ListingResponse>("ListingUpdated", _ => receivedByClient2 = true);

        await clientSubscribedTo1.StartAsync();
        await clientSubscribedTo2.StartAsync();

        await clientSubscribedTo1.InvokeAsync("SubscribeToListing", item1!.Id);
        await clientSubscribedTo2.InvokeAsync("SubscribeToListing", item2!.Id);

        var putResponse = await _http.PutAsJsonAsync($"/api/listings/{item1.Id}", new
        {
            name = item1.Name,
            price = 155m,
            description = "Updated via PUT",
            image = "/a.png",
            status = 0
        });
        Assert.Equal(HttpStatusCode.NoContent, putResponse.StatusCode);
        var completed = await Task.WhenAny(receivedByClient1.Task, Task.Delay(TimeSpan.FromSeconds(5)));
        Assert.Same(receivedByClient1.Task, completed);
        var payload = await receivedByClient1.Task;
        Assert.Equal(item1.Id, payload.Id);
        Assert.Equal(155m, payload.Price);
        await Task.Delay(200);
        Assert.False(receivedByClient2);
    }

    [Fact]
    public async Task Client_rejoins_all_subscribed_groups_after_Reconnected()
    {
        var fakeHub = new ReconnectableTestHubConnection();
        await using var hubClient = new ListingHubClient(fakeHub);

        await hubClient.SubscribeAsync(10);
        await hubClient.SubscribeAsync(25);

        Assert.Equal(new[] { 10, 25 }, fakeHub.SubscribedCalls);

        fakeHub.SubscribedCalls.Clear();
        await fakeHub.TriggerReconnectedAsync("new-conn-id-123");

        Assert.Equal(2, fakeHub.SubscribedCalls.Count);
        Assert.Contains(10, fakeHub.SubscribedCalls);
        Assert.Contains(25, fakeHub.SubscribedCalls);
    }

    private sealed class ReconnectableTestHubConnection : IListingHubConnection
    {
        public HubConnectionState State { get; private set; } = HubConnectionState.Disconnected;
        public List<int> SubscribedCalls { get; } = new();
        public event Func<string?, Task>? Reconnected;

        public Task StartAsync(CancellationToken ct = default)
        {
            State = HubConnectionState.Connected;
            return Task.CompletedTask;
        }

        public Task InvokeSubscribeAsync(int listingId, CancellationToken ct = default)
        {
            SubscribedCalls.Add(listingId);
            return Task.CompletedTask;
        }

        public Task InvokeUnsubscribeAsync(int listingId, CancellationToken ct = default) =>
            Task.CompletedTask;

        public IDisposable OnListingUpdated<T>(Action<T> handler) => DummyDisposable.Instance;

        public Task TriggerReconnectedAsync(string? connectionId) =>
            Reconnected?.Invoke(connectionId) ?? Task.CompletedTask;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private sealed class DummyDisposable : IDisposable
        {
            public static readonly DummyDisposable Instance = new();
            public void Dispose() { }
        }
    }
}