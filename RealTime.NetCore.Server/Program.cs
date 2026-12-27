using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Listen on port 5050 unless ASPNETCORE_URLS / --urls says otherwise
if (string.IsNullOrEmpty(builder.Configuration["urls"]))
{
    builder.WebHost.UseUrls("http://localhost:5050");
}

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();
app.UseCors();

// Serve the demo pages (RealTime.Web) from the same server, so http://localhost:5050 just works
var webRoot = app.Configuration["WebRoot"] ?? Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "RealTime.Web"));
if (Directory.Exists(webRoot))
{
    var files = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(webRoot);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
}

var clients = new ConcurrentDictionary<string, Client>();

app.UseWebSockets();
app.Map("/ws", async context =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
        return;
    }

    using var ws = await context.WebSockets.AcceptWebSocketAsync();
    var connectionId = Guid.NewGuid().ToString();
    var client = new Client(ws);
    clients.TryAdd(connectionId, client);
    Console.WriteLine($"[WS] Connection({connectionId}) established. {clients.Count} users connected");

    var stopping = context.RequestServices.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping;
    try
    {
        var buffer = new byte[1024 * 4];
        while (ws.State == WebSocketState.Open && !stopping.IsCancellationRequested)
        {
            // Read one whole message, even if it arrives in several frames
            using var message = new MemoryStream();
            WebSocketReceiveResult result;
            do
            {
                result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), stopping);
                message.Write(buffer, 0, result.Count);
            } while (!result.EndOfMessage && result.MessageType != WebSocketMessageType.Close);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closed by client", CancellationToken.None);
                break;
            }

            if (result.MessageType == WebSocketMessageType.Text)
            {
                var receivedMessage = Encoding.UTF8.GetString(message.ToArray());
                Console.WriteLine($"[WS] Received from Connection({connectionId}): {receivedMessage}");

                if (receivedMessage.StartsWith("subscribe:"))
                {
                    client.Topic = receivedMessage["subscribe:".Length..].Trim();
                    Console.WriteLine($"     topic={client.Topic}");
                }
            }
        }
    }
    catch (OperationCanceledException)
    {
        // Server is shutting down
        if (ws.State == WebSocketState.Open)
        {
            await ws.CloseAsync(WebSocketCloseStatus.EndpointUnavailable, "Server is shutting down", CancellationToken.None);
        }
    }
    catch (WebSocketException ex)
    {
        // The browser went away without a close frame (tab closed, network lost)
        Console.WriteLine($"[WS] Connection({connectionId}) lost: {ex.Message}");
    }
    finally
    {
        clients.TryRemove(connectionId, out _);
        Console.WriteLine($"[WS] Connection({connectionId}) closed. {clients.Count} users remain");
    }
});

app.MapGet("/send/{topic}/{message}", async (string topic, string message) =>
{
    Console.WriteLine($"[WS] Send: topic={topic}; message={message}");
    var bytes = Encoding.UTF8.GetBytes($"{DateTime.Now};{message}");

    var receivers = clients.Values
        .Where(c => c.Topic == topic && c.Socket.State == WebSocketState.Open)
        .ToList();
    await Task.WhenAll(receivers.Select(c => c.SendAsync(bytes)));
    return $"Sent message to {receivers.Count} clients.";
});

app.Run();

class Client(WebSocket socket)
{
    // A WebSocket allows only one send at a time; the lock keeps parallel /send calls apart
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public WebSocket Socket { get; } = socket;
    public string? Topic { get; set; }

    public async Task SendAsync(byte[] bytes)
    {
        await _sendLock.WaitAsync();
        try
        {
            if (Socket.State == WebSocketState.Open)
            {
                await Socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
            }
        }
        catch (WebSocketException)
        {
            // The client went away; the receive loop removes it
        }
        finally
        {
            _sendLock.Release();
        }
    }
}
