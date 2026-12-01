using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace ServerRustMKZ;

/// <summary>Cliente do WebRCON do Rust (rcon.web 1).</summary>
public class RconClient : IDisposable
{
    ClientWebSocket ws;
    readonly CancellationTokenSource cts = new();
    readonly ConcurrentDictionary<int, TaskCompletionSource<string>> pending = new();
    readonly SemaphoreSlim sendLock = new(1, 1);
    int nextId = 1000;

    public bool Connected => ws != null && ws.State == WebSocketState.Open;

    public async Task<bool> ConnectAsync(string host, int port, string password)
    {
        try
        {
            ws = new ClientWebSocket();
            using var timeout = new CancellationTokenSource(4000);
            await ws.ConnectAsync(new Uri($"ws://{host}:{port}/{Uri.EscapeDataString(password ?? "")}"), timeout.Token);
            _ = Task.Run(ReceiveLoop);
            return true;
        }
        catch
        {
            return false;
        }
    }

    async Task ReceiveLoop()
    {
        var buf = new byte[64 * 1024];
        using var ms = new MemoryStream();
        try
        {
            while (ws.State == WebSocketState.Open && !cts.IsCancellationRequested)
            {
                var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf), cts.Token);
                if (r.MessageType == WebSocketMessageType.Close) break;
                ms.Write(buf, 0, r.Count);
                if (!r.EndOfMessage) continue;
                var json = Encoding.UTF8.GetString(ms.ToArray());
                ms.SetLength(0);
                Handle(json);
            }
        }
        catch { }
        foreach (var kv in pending) kv.Value.TrySetResult(null);
    }

    void Handle(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            int id = 0;
            if (root.TryGetProperty("Identifier", out var i) && i.ValueKind == JsonValueKind.Number)
                id = i.GetInt32();
            string msg = root.TryGetProperty("Message", out var m) && m.ValueKind == JsonValueKind.String
                ? m.GetString() : "";
            if (id > 0 && pending.TryRemove(id, out var tcs)) tcs.TrySetResult(msg);
        }
        catch { }
    }

    public async Task<string> SendAsync(string command, int timeoutMs = 5000)
    {
        if (!Connected) return null;
        int id = Interlocked.Increment(ref nextId);
        var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        pending[id] = tcs;
        var payload = JsonSerializer.Serialize(new { Identifier = id, Message = command, Name = "MKZ" });

        await sendLock.WaitAsync();
        try
        {
            await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(payload)),
                WebSocketMessageType.Text, true, cts.Token);
        }
        catch
        {
            pending.TryRemove(id, out _);
            return null;
        }
        finally
        {
            sendLock.Release();
        }

        var done = await Task.WhenAny(tcs.Task, Task.Delay(timeoutMs));
        pending.TryRemove(id, out _);
        return done == tcs.Task ? tcs.Task.Result : null;
    }

    public void Dispose()
    {
        try { cts.Cancel(); } catch { }
        try { ws?.Abort(); ws?.Dispose(); } catch { }
    }
}
