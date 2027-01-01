using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.Services;

public sealed class VaultIpcServer : IDisposable
{
    public const string PipeName = "InsightKeyHaven_IPC_Pipe";
    private static readonly string[] s_defaultBrowserTags = new[] { "browser", "autofill" };

    private readonly VaultCoordinator _coordinator;
    private readonly VaultService _vaultService;
    private readonly CancellationTokenSource _cts = new();
    private Task? _listenerTask;

    public VaultIpcServer(VaultCoordinator coordinator, VaultService vaultService)
    {
        _coordinator = coordinator;
        _vaultService = vaultService;
    }

    public event Action? LockRequested;

    public void Start()
    {
        if (_listenerTask != null) return;
        _listenerTask = Task.Run(() => ListenLoopAsync(_cts.Token));
    }

    public void Stop()
    {
        _cts.Cancel();
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }

    private async Task ListenLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var pipe = new NamedPipeServerStream(
                    PipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                await pipe.WaitForConnectionAsync(ct).ConfigureAwait(false);

                // Read length-prefixed request
                var reqBytes = await ReadLengthPrefixedAsync(pipe, ct).ConfigureAwait(false);
                if (reqBytes == null || reqBytes.Length == 0) continue;

                var reqJson = Encoding.UTF8.GetString(reqBytes);
                var respJson = await HandleRequestJsonAsync(reqJson, ct).ConfigureAwait(false);

                // Write length-prefixed response
                var respBytes = Encoding.UTF8.GetBytes(respJson);
                await WriteLengthPrefixedAsync(pipe, respBytes, ct).ConfigureAwait(false);
                await pipe.FlushAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[VaultIpcServer] Exception: {ex.Message}");
                await Task.Delay(100, ct).ConfigureAwait(false);
            }
        }
    }

    private async Task<string> HandleRequestJsonAsync(string json, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var type = root.TryGetProperty("type", out var typeProp) ? typeProp.GetString() : "ping";

            switch (type)
            {
                case "ping":
                case "get_vault_status":
                    return JsonSerializer.Serialize(new
                    {
                        status = "ok",
                        isUnlocked = _coordinator.IsUnlocked,
                        version = "0.8.1"
                    });

                case "lock_vault":
                    if (LockRequested == null)
                        return JsonSerializer.Serialize(new { status = "error", error = "Desktop lock handler unavailable" });
                    var dispatcher = Application.Current?.Dispatcher;
                    if (dispatcher != null && !dispatcher.CheckAccess())
                        await dispatcher.InvokeAsync(() => LockRequested.Invoke());
                    else
                        LockRequested.Invoke();
                    return JsonSerializer.Serialize(new { status = "ok", isUnlocked = false });

                case "open_gui":
                    Application.Current?.Dispatcher?.Invoke(() =>
                    {
                        var win = Application.Current.MainWindow;
                        if (win != null)
                        {
                            if (win.WindowState == WindowState.Minimized)
                                win.WindowState = WindowState.Normal;
                            win.Show();
                            win.Activate();
                        }
                    });
                    return JsonSerializer.Serialize(new { status = "ok" });

                case "get_logins_for_url":
                    if (!_coordinator.IsUnlocked)
                    {
                        return JsonSerializer.Serialize(new { status = "ok", isUnlocked = false, logins = Array.Empty<object>() });
                    }
                    var url = root.TryGetProperty("url", out var uProp) ? uProp.GetString() ?? "" : "";
                    var logins = await GetLoginsForUrlAsync(url, ct).ConfigureAwait(false);
                    return JsonSerializer.Serialize(new { status = "ok", isUnlocked = _coordinator.IsUnlocked, logins = _coordinator.IsUnlocked ? logins : new List<object>() });

                case "get_all_logins":
                    if (!_coordinator.IsUnlocked)
                    {
                        return JsonSerializer.Serialize(new { status = "ok", isUnlocked = false, logins = Array.Empty<object>() });
                    }
                    var allLogins = await GetAllLoginsAsync(ct).ConfigureAwait(false);
                    return JsonSerializer.Serialize(new { status = "ok", isUnlocked = _coordinator.IsUnlocked, logins = _coordinator.IsUnlocked ? allLogins : new List<object>() });

                case "save_login":
                    if (!_coordinator.IsUnlocked)
                    {
                        return JsonSerializer.Serialize(new { status = "error", error = "Vault is locked" });
                    }
                    var saveUrl = root.TryGetProperty("url", out var su) ? su.GetString() ?? "" : "";
                    var user = root.TryGetProperty("username", out var un) ? un.GetString() ?? "" : "";
                    var pass = root.TryGetProperty("password", out var pw) ? pw.GetString() ?? "" : "";
                    var siteName = root.TryGetProperty("siteName", out var sn) ? sn.GetString() ?? "" : "";

                    var (siteId, loginId) = await SaveCredentialsAsync(saveUrl, user, pass, siteName, ct).ConfigureAwait(false);
                    return JsonSerializer.Serialize(new { status = "ok", success = true, siteId, loginId });

                case "get_payment_cards":
                    if (!_coordinator.IsUnlocked)
                    {
                        return JsonSerializer.Serialize(new { status = "ok", isUnlocked = false, cards = Array.Empty<object>() });
                    }
                    var cards = await _vaultService.ListPaymentCardsAsync(false, ct).ConfigureAwait(false);
                    var cardDtos = new List<object>();
                    foreach (var c in cards)
                    {
                        cardDtos.Add(new
                        {
                            id = c.Id,
                            label = c.Label,
                            cardholderName = c.CardholderName,
                            cardNumber = c.CardNumber,
                            expiryMonth = c.ExpiryMonth,
                            expiryYear = c.ExpiryYear,
                            cvv = c.Cvv,
                            brand = c.Brand
                        });
                    }
                    return JsonSerializer.Serialize(new { status = "ok", isUnlocked = true, cards = cardDtos });

                default:
                    return JsonSerializer.Serialize(new { status = "error", error = $"Unknown command '{type}'" });
            }
        }
        catch (Exception ex)
        {
            return JsonSerializer.Serialize(new { status = "error", error = ex.Message });
        }
    }

    private async Task<List<object>> GetLoginsForUrlAsync(string targetUrl, CancellationToken ct)
    {
        var result = new List<object>();
        var domain = ExtractDomain(targetUrl);
        if (string.IsNullOrEmpty(domain)) return result;

        var websites = await _vaultService.ListWebsitesAsync(includeTrashed: false, ct).ConfigureAwait(false);
        foreach (var site in websites)
        {
            var siteDomain = ExtractDomain(site.PrimaryUrl);
            var isMatch = !string.IsNullOrEmpty(siteDomain) && string.Equals(domain, siteDomain, StringComparison.Ordinal);

            if (isMatch)
            {
                var siteLogins = await _vaultService.ListWebsiteLoginsAsync(site.Id, ct).ConfigureAwait(false);
                foreach (var log in siteLogins)
                {
                    result.Add(new
                    {
                        id = log.Id,
                        siteId = site.Id,
                        siteName = site.Name,
                        label = log.Label,
                        username = log.Username,
                        email = log.Email,
                        password = log.Password
                    });
                }
            }
        }

        return result;
    }

    private async Task<List<object>> GetAllLoginsAsync(CancellationToken ct)
    {
        var result = new List<object>();
        var websites = await _vaultService.ListWebsitesAsync(includeTrashed: false, ct).ConfigureAwait(false);
        var siteMap = new Dictionary<string, string>();
        foreach (var s in websites) siteMap[s.Id] = s.Name;

        var logins = await _vaultService.ListAllWebsiteLoginsAsync(ct).ConfigureAwait(false);
        foreach (var l in logins)
        {
            siteMap.TryGetValue(l.WebsiteId, out var sName);
            result.Add(new
            {
                id = l.Id,
                siteId = l.WebsiteId,
                siteName = sName ?? "Website",
                label = l.Label,
                username = l.Username,
                email = l.Email,
                password = l.Password
            });
        }

        return result;
    }

    private async Task<(string SiteId, string LoginId)> SaveCredentialsAsync(string url, string username, string password, string siteName, CancellationToken ct)
    {
        var domain = ExtractDomain(url);
        var name = !string.IsNullOrWhiteSpace(siteName) ? siteName : (domain ?? "Website");

        var websites = await _vaultService.ListWebsitesAsync(includeTrashed: false, ct).ConfigureAwait(false);
        Website? targetSite = null;
        if (!string.IsNullOrEmpty(domain))
        {
            foreach (var s in websites)
            {
                var sd = ExtractDomain(s.PrimaryUrl);
                if (!string.IsNullOrEmpty(sd) && sd.Equals(domain, StringComparison.OrdinalIgnoreCase))
                {
                    targetSite = s;
                    break;
                }
            }
        }

        string targetSiteId;
        if (targetSite == null)
        {
            targetSiteId = Guid.NewGuid().ToString("N");
            var newSite = new Website(
                targetSiteId,
                name,
                url,
                Array.Empty<string>(),
                "Saved automatically via Insight KeyHaven Browser Extension",
                s_defaultBrowserTags,
                false,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                null
            );
            await _vaultService.SaveWebsiteAsync(newSite, ct).ConfigureAwait(false);
        }
        else
        {
            targetSiteId = targetSite.Id;
        }

        var loginId = Guid.NewGuid().ToString("N");
        var newLogin = new WebsiteLogin(
            loginId,
            targetSiteId,
            name,
            username,
            username.Contains('@', StringComparison.Ordinal) ? username : string.Empty,
            password,
            string.Empty,
            string.Empty,
            Array.Empty<string>(),
            "Auto-saved from browser",
            false,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow
        );

        await _vaultService.SaveWebsiteLoginAsync(newLogin, ct).ConfigureAwait(false);
        return (targetSiteId, loginId);
    }

    private static string? ExtractDomain(string? rawUrl)
    {
        if (string.IsNullOrWhiteSpace(rawUrl)) return null;
        if (!rawUrl.Contains("://", StringComparison.Ordinal)) rawUrl = "https://" + rawUrl;
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || string.IsNullOrEmpty(uri.Host)) return null;
        try
        {
            // Exact canonical host policy: no implicit www or subdomain sharing.
            return uri.IdnHost.TrimEnd('.').ToLowerInvariant();
        }
        catch (UriFormatException)
        {
            return null;
        }
    }

    private static async Task<byte[]?> ReadLengthPrefixedAsync(Stream stream, CancellationToken ct)
    {
        var lenBytes = new byte[4];
        var bytesRead = await ReadExactAsync(stream, lenBytes, 4, ct).ConfigureAwait(false);
        if (bytesRead < 4) return null;

        var len = BitConverter.ToInt32(lenBytes, 0);
        if (len <= 0 || len > 10 * 1024 * 1024) return null; // 10MB limit

        var payload = new byte[len];
        var payloadRead = await ReadExactAsync(stream, payload, len, ct).ConfigureAwait(false);
        if (payloadRead < len) return null;

        return payload;
    }

    private static async Task WriteLengthPrefixedAsync(Stream stream, byte[] payload, CancellationToken ct)
    {
        var lenBytes = BitConverter.GetBytes(payload.Length);
        await stream.WriteAsync(lenBytes, ct).ConfigureAwait(false);
        await stream.WriteAsync(payload, ct).ConfigureAwait(false);
    }

    private static async Task<int> ReadExactAsync(Stream stream, byte[] buffer, int count, CancellationToken ct)
    {
        int total = 0;
        while (total < count)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(total, count - total), ct).ConfigureAwait(false);
            if (read == 0) break;
            total += read;
        }
        return total;
    }
}
