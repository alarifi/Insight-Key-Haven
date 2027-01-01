using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.App.Wpf.Services;

public static class NativeMessagingHostRunner
{
    public static async Task RunAsync()
    {
        using var stdin = Console.OpenStandardInput();
        using var stdout = Console.OpenStandardOutput();

        while (true)
        {
            try
            {
                // 1. Read 4-byte length
                var lenBytes = new byte[4];
                var bytesRead = await ReadExactAsync(stdin, lenBytes, 4).ConfigureAwait(false);
                if (bytesRead < 4) break; // Chrome closed pipe / EOF

                var len = BitConverter.ToInt32(lenBytes, 0);
                if (len <= 0 || len > 10 * 1024 * 1024) break;

                // 2. Read JSON payload
                var payload = new byte[len];
                var payloadRead = await ReadExactAsync(stdin, payload, len).ConfigureAwait(false);
                if (payloadRead < len) break;

                var reqText = Encoding.UTF8.GetString(payload);

                // 3. Connect to desktop GUI app via NamedPipe
                byte[] responseBytes;
                try
                {
                    using var pipeClient = new NamedPipeClientStream(".", VaultIpcServer.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                    await pipeClient.ConnectAsync(cts.Token).ConfigureAwait(false);

                    // Send request to GUI
                    await WriteLengthPrefixedAsync(pipeClient, payload).ConfigureAwait(false);
                    await pipeClient.FlushAsync().ConfigureAwait(false);

                    // Read response from GUI
                    responseBytes = await ReadLengthPrefixedAsync(pipeClient).ConfigureAwait(false)
                        ?? Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { status = "error", error = "Empty response from vault" }));
                }
                catch
                {
                    // GUI app is not running
                    // If request is open_gui, launch the main desktop executable!
                    if (IsOpenGuiRequest(reqText))
                    {
                        try
                        {
                            var exeToLaunch = Path.Combine(AppContext.BaseDirectory, "InsightKeyHaven.exe");
                            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                            {
                                FileName = exeToLaunch,
                                UseShellExecute = true
                            });
                        }
                        catch { }
                    }

                    var offlineResponse = JsonSerializer.Serialize(new
                    {
                        status = "error",
                        isUnlocked = false,
                        connected = true, // Bridge is connected and responsive
                        appRunning = false,
                        message = "Insight KeyHaven desktop app is not running. Please open Insight KeyHaven."
                    });
                    responseBytes = Encoding.UTF8.GetBytes(offlineResponse);
                }


                // 4. Send response to Chrome via stdout
                await WriteLengthPrefixedAsync(stdout, responseBytes).ConfigureAwait(false);
                await stdout.FlushAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                System.Diagnostics.Debug.WriteLine("Native messaging stopped after a transport error.");
                break;
            }
        }
    }

    public static bool IsOpenGuiRequest(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String && type.GetString() == "open_gui";
        }
        catch (JsonException) { return false; }
    }

    private static async Task<byte[]?> ReadLengthPrefixedAsync(Stream stream)
    {
        var lenBytes = new byte[4];
        var bytesRead = await ReadExactAsync(stream, lenBytes, 4).ConfigureAwait(false);
        if (bytesRead < 4) return null;

        var len = BitConverter.ToInt32(lenBytes, 0);
        if (len <= 0 || len > 10 * 1024 * 1024) return null;

        var payload = new byte[len];
        var payloadRead = await ReadExactAsync(stream, payload, len).ConfigureAwait(false);
        if (payloadRead < len) return null;

        return payload;
    }

    private static async Task WriteLengthPrefixedAsync(Stream stream, byte[] payload)
    {
        var lenBytes = BitConverter.GetBytes(payload.Length);
        await stream.WriteAsync(lenBytes).ConfigureAwait(false);
        await stream.WriteAsync(payload).ConfigureAwait(false);
    }

    private static async Task<int> ReadExactAsync(Stream stream, byte[] buffer, int count)
    {
        int total = 0;
        while (total < count)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total, count - total)).ConfigureAwait(false);
            if (read == 0) break;
            total += read;
        }
        return total;
    }
}
