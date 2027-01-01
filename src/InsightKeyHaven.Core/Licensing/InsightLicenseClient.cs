using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Insight.Licensing.Client
{
    /// <summary>
    /// Reusable client SDK for Insight Tools applications to validate and activate licenses against Insight SaaS backend.
    /// Pure .NET built-in libraries: System.Net.Http and System.Text.Json only.
    /// </summary>
    public sealed class InsightLicenseClient : IDisposable
    {
        public const string DefaultBaseUrl = "http://127.0.0.1:8000";
        public const int DefaultOfflineGraceDays = 7;

        private readonly HttpClient _httpClient;
        private readonly bool _ownsHttpClient;
        private readonly string _productId;
        private readonly string _cacheDirectory;
        private readonly string _cacheFilePath;
        private readonly string _deviceIdentifierFilePath;

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            WriteIndented = true
        };

        public string BaseUrl { get; set; }
        public int OfflineGraceDays { get; set; } = DefaultOfflineGraceDays;

        public InsightLicenseClient(string productId = "INSIGHT_KEYHAVEN", string baseUrl = DefaultBaseUrl, HttpClient? httpClient = null)
        {
            _productId = string.IsNullOrWhiteSpace(productId) ? "INSIGHT_TOOLS" : productId.Trim();
            BaseUrl = string.IsNullOrWhiteSpace(baseUrl) ? DefaultBaseUrl : baseUrl.Trim().TrimEnd('/');

            if (httpClient != null)
            {
                _httpClient = httpClient;
                _ownsHttpClient = false;
            }
            else
            {
                _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
                _ownsHttpClient = true;
            }

            // Path: %LocalAppData%\Insight Tools\Licensing\<ProductId>\activation.json
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            _cacheDirectory = Path.Combine(localAppData, "Insight Tools", "Licensing", _productId);
            _cacheFilePath = Path.Combine(_cacheDirectory, "activation.json");
            _deviceIdentifierFilePath = Path.Combine(localAppData, "Insight Tools", "Licensing", "device_id.dat");
        }

        #region Public API Methods

        /// <summary>
        /// Checks if the license server is online and healthy.
        /// </summary>
        public async Task<bool> CheckServerHealthAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                using var response = await _httpClient.GetAsync($"{BaseUrl}/licenses/health", cancellationToken).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                    return content.Contains("ready", StringComparison.OrdinalIgnoreCase);
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Validates a serial key with the server, falling back to local cached activation if offline.
        /// </summary>
        public async Task<LicenseValidationResult> ValidateLicenseAsync(string serialKey, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(serialKey))
            {
                return LicenseValidationResult.Failed("EMPTY_SERIAL", "Serial key cannot be empty.");
            }

            serialKey = serialKey.Trim();

            // 1. Try server validation
            try
            {
                var payload = new { serial_key = serialKey };
                var jsonBody = JsonSerializer.Serialize(payload, JsonOptions);
                using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

                using var response = await _httpClient.PostAsync($"{BaseUrl}/licenses/validate", content, cancellationToken).ConfigureAwait(false);
                var rawJson = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    var serverResult = JsonSerializer.Deserialize<ServerValidateResponse>(rawJson, JsonOptions);
                    if (serverResult != null)
                    {
                        var result = new LicenseValidationResult
                        {
                            Valid = serverResult.Valid,
                            Reason = serverResult.Reason ?? (serverResult.Valid ? "VALID" : "INVALID"),
                            LicenseId = serverResult.LicenseId,
                            ProductId = serverResult.ProductId,
                            CustomerId = serverResult.CustomerId,
                            Status = serverResult.Status ?? (serverResult.Valid ? "active" : "invalid"),
                            ExpiresAt = serverResult.ExpiresAt,
                            MaxDevices = serverResult.MaxDevices,
                            ActiveDevicesCount = serverResult.ActiveDevicesCount,
                            IsOfflineTrusted = false
                        };

                        if (result.Valid)
                        {
                            // Update last successful check timestamp in local cache if cached
                            var cached = LoadLocalActivation();
                            if (cached != null && string.Equals(cached.SerialKey, serialKey, StringComparison.OrdinalIgnoreCase))
                            {
                                cached.LastSuccessfulCheckAt = DateTime.UtcNow;
                                SaveLocalActivation(cached);
                            }
                        }

                        return result;
                    }
                }

                return LicenseValidationResult.Failed("SERVER_ERROR", $"Server returned HTTP {response.StatusCode}");
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is TimeoutException)
            {
                // Server is offline or unreachable - check local cache with grace period
                var cached = LoadLocalActivation();
                if (cached != null && string.Equals(cached.SerialKey, serialKey, StringComparison.OrdinalIgnoreCase))
                {
                    if (IsLocalActivationStillTrusted(cached, OfflineGraceDays, out var daysRemaining))
                    {
                        return new LicenseValidationResult
                        {
                            Valid = true,
                            Reason = "OFFLINE_TRUSTED",
                            LicenseId = cached.LicenseId,
                            ProductId = cached.ProductId,
                            CustomerId = cached.CustomerId,
                            Status = cached.Status,
                            IsOfflineTrusted = true,
                            ErrorMessage = $"Server offline. Operating under grace period ({daysRemaining} days remaining)."
                        };
                    }
                    else
                    {
                        return LicenseValidationResult.Failed("OFFLINE_GRACE_EXPIRED", "Server is offline and the offline grace period has expired.");
                    }
                }

                return LicenseValidationResult.Failed("SERVER_OFFLINE", "License server is offline and no valid local cache exists.");
            }
            catch (Exception ex)
            {
                return LicenseValidationResult.Failed("CLIENT_EXCEPTION", ex.Message);
            }
        }

        /// <summary>
        /// Activates the license on this device. Upon success, stores activation in local cache.
        /// </summary>
        public async Task<LicenseActivationResult> ActivateLicenseAsync(string serialKey, string? deviceId = null, string? deviceName = null, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(serialKey))
            {
                return LicenseActivationResult.Failed("EMPTY_SERIAL", "Serial key cannot be empty.");
            }

            serialKey = serialKey.Trim();
            var finalDeviceId = string.IsNullOrWhiteSpace(deviceId) ? GetOrCreateDeviceId() : deviceId.Trim();
            var finalDeviceName = string.IsNullOrWhiteSpace(deviceName) ? Environment.MachineName : deviceName.Trim();

            try
            {
                var payload = new
                {
                    serial_key = serialKey,
                    device_id = finalDeviceId,
                    device_name = finalDeviceName
                };

                var jsonBody = JsonSerializer.Serialize(payload, JsonOptions);
                using var content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

                using var response = await _httpClient.PostAsync($"{BaseUrl}/licenses/activate", content, cancellationToken).ConfigureAwait(false);
                var rawJson = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

                if (response.IsSuccessStatusCode)
                {
                    var serverResult = JsonSerializer.Deserialize<ServerActivateResponse>(rawJson, JsonOptions);
                    if (serverResult != null && serverResult.Activated)
                    {
                        // Save local activation cache
                        var state = new LocalActivationState
                        {
                            SerialKey = serialKey,
                            LicenseId = serverResult.LicenseId ?? "UNKNOWN",
                            ProductId = _productId,
                            CustomerId = "UNKNOWN",
                            Status = "active",
                            ActivatedAt = DateTime.UtcNow,
                            LastSuccessfulCheckAt = DateTime.UtcNow,
                            DeviceId = finalDeviceId,
                            ServerUrl = BaseUrl
                        };
                        SaveLocalActivation(state);

                        return new LicenseActivationResult
                        {
                            Activated = true,
                            Reason = serverResult.Reason ?? "ACTIVATED",
                            ActivationId = serverResult.ActivationId,
                            LicenseId = serverResult.LicenseId,
                            Status = serverResult.Status ?? "active"
                        };
                    }
                    else
                    {
                        var reason = serverResult?.Reason ?? "ACTIVATION_FAILED";
                        return LicenseActivationResult.Failed(reason, serverResult?.Reason ?? "Activation failed.");
                    }
                }
                else
                {
                    return LicenseActivationResult.Failed("HTTP_ERROR", $"Server returned HTTP {response.StatusCode}");
                }
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is TimeoutException)
            {
                return LicenseActivationResult.Failed("SERVER_OFFLINE", "Cannot activate while license server is offline.");
            }
            catch (Exception ex)
            {
                return LicenseActivationResult.Failed("CLIENT_EXCEPTION", ex.Message);
            }
        }

        #endregion

        #region Device and Cache Management

        /// <summary>
        /// Retrieves or creates a stable local device identifier.
        /// </summary>
        public string GetOrCreateDeviceId()
        {
            try
            {
                if (File.Exists(_deviceIdentifierFilePath))
                {
                    var id = File.ReadAllText(_deviceIdentifierFilePath).Trim();
                    if (!string.IsNullOrWhiteSpace(id) && id.Length >= 8)
                    {
                        return id;
                    }
                }

                // Generate deterministic machine fingerprint from hardware traits
                var rawFingerprint = $"{Environment.MachineName}_{Environment.UserName}_{Environment.ProcessorCount}_{Environment.OSVersion}";
                var hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawFingerprint));
                var hex = Convert.ToHexString(hash).Substring(0, 16);
                var deviceId = $"DEV-{Environment.MachineName.ToUpperInvariant()}-{hex}";

                var dir = Path.GetDirectoryName(_deviceIdentifierFilePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(_deviceIdentifierFilePath, deviceId, Encoding.UTF8);
                return deviceId;
            }
            catch
            {
                return $"DEV-{Environment.MachineName.ToUpperInvariant()}";
            }
        }

        /// <summary>
        /// Saves activation state to local JSON cache.
        /// </summary>
        public bool SaveLocalActivation(LocalActivationState state)
        {
            try
            {
                Directory.CreateDirectory(_cacheDirectory);
                var json = JsonSerializer.Serialize(state, JsonOptions);
                File.WriteAllText(_cacheFilePath, json, Encoding.UTF8);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Loads local activation state from cache file.
        /// </summary>
        public LocalActivationState? LoadLocalActivation()
        {
            try
            {
                if (!File.Exists(_cacheFilePath))
                {
                    return null;
                }
                var json = File.ReadAllText(_cacheFilePath, Encoding.UTF8);
                return JsonSerializer.Deserialize<LocalActivationState>(json, JsonOptions);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Checks if the cached local activation is still trusted based on offline grace period.
        /// </summary>
        public bool IsLocalActivationStillTrusted(int offlineGraceDays = DefaultOfflineGraceDays)
        {
            var cached = LoadLocalActivation();
            if (cached == null) return false;
            return IsLocalActivationStillTrusted(cached, offlineGraceDays, out _);
        }

        private static bool IsLocalActivationStillTrusted(LocalActivationState state, int graceDays, out int daysRemaining)
        {
            daysRemaining = 0;
            if (state == null || string.IsNullOrWhiteSpace(state.SerialKey)) return false;
            if (!string.Equals(state.Status, "active", StringComparison.OrdinalIgnoreCase)) return false;

            var elapsed = DateTime.UtcNow - state.LastSuccessfulCheckAt;
            var maxGrace = TimeSpan.FromDays(graceDays);

            if (elapsed <= maxGrace)
            {
                daysRemaining = Math.Max(0, (int)(maxGrace - elapsed).TotalDays);
                return true;
            }

            return false;
        }

        public void ClearLocalCache()
        {
            try
            {
                if (File.Exists(_cacheFilePath))
                {
                    File.Delete(_cacheFilePath);
                }
            }
            catch { }
        }

        public void Dispose()
        {
            if (_ownsHttpClient)
            {
                _httpClient.Dispose();
            }
        }

        #endregion

        #region Internal Protocol Models

        private sealed class ServerValidateResponse
        {
            public bool Valid { get; set; }
            public string? Reason { get; set; }
            public string? LicenseId { get; set; }
            public string? ProductId { get; set; }
            public string? CustomerId { get; set; }
            public string? Status { get; set; }
            public string? ExpiresAt { get; set; }
            public int MaxDevices { get; set; } = 1;
            public int ActiveDevicesCount { get; set; }
        }

        private sealed class ServerActivateResponse
        {
            public bool Activated { get; set; }
            public string? Reason { get; set; }
            public string? ActivationId { get; set; }
            public string? LicenseId { get; set; }
            public string? Status { get; set; }
        }

        #endregion
    }

    #region Public DTOs and Result Models

    public sealed class LicenseValidationResult
    {
        public bool Valid { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string? LicenseId { get; set; }
        public string? ProductId { get; set; }
        public string? CustomerId { get; set; }
        public string? Status { get; set; }
        public string? ExpiresAt { get; set; }
        public int MaxDevices { get; set; }
        public int ActiveDevicesCount { get; set; }
        public bool IsOfflineTrusted { get; set; }
        public string? ErrorMessage { get; set; }

        public static LicenseValidationResult Failed(string reason, string message) =>
            new LicenseValidationResult
            {
                Valid = false,
                Reason = reason,
                ErrorMessage = message
            };
    }

    public sealed class LicenseActivationResult
    {
        public bool Activated { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string? ActivationId { get; set; }
        public string? LicenseId { get; set; }
        public string? Status { get; set; }
        public string? ErrorMessage { get; set; }

        public static LicenseActivationResult Failed(string reason, string message) =>
            new LicenseActivationResult
            {
                Activated = false,
                Reason = reason,
                ErrorMessage = message
            };
    }

    public sealed class LocalActivationState
    {
        public string SerialKey { get; set; } = string.Empty;
        public string LicenseId { get; set; } = string.Empty;
        public string ProductId { get; set; } = string.Empty;
        public string CustomerId { get; set; } = string.Empty;
        public string Status { get; set; } = "active";
        public DateTime ActivatedAt { get; set; }
        public DateTime LastSuccessfulCheckAt { get; set; }
        public string DeviceId { get; set; } = string.Empty;
        public string ServerUrl { get; set; } = string.Empty;
    }

    #endregion
}
