using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace InsightKeyHaven.ImportExport;

public sealed record MappingProfile(
    string ProfileId,
    string DisplayName,
    string HeaderSignature,
    Dictionary<string, string> FieldMappings,
    DateTimeOffset CreatedAtUtc
);

public static class MappingProfileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static async Task SaveProfileAsync(string configDir, MappingProfile profile, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configDir);
        ArgumentNullException.ThrowIfNull(profile);

        string profilesDir = Path.Combine(configDir, "mappings");
        Directory.CreateDirectory(profilesDir);

        string filePath = Path.Combine(profilesDir, $"{profile.ProfileId}.json");
        string json = JsonSerializer.Serialize(profile, JsonOptions);
        await File.WriteAllTextAsync(filePath, json, ct);
    }

    public static async Task<IReadOnlyList<MappingProfile>> LoadProfilesAsync(string configDir, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(configDir);
        string profilesDir = Path.Combine(configDir, "mappings");
        if (!Directory.Exists(profilesDir)) return Array.Empty<MappingProfile>();

        var result = new List<MappingProfile>();
        var files = Directory.GetFiles(profilesDir, "*.json");

        foreach (var file in files)
        {
            try
            {
                string json = await File.ReadAllTextAsync(file, ct);
                var profile = JsonSerializer.Deserialize<MappingProfile>(json, JsonOptions);
                if (profile != null)
                {
                    result.Add(profile);
                }
            }
            catch
            {
                // Ignore corrupt individual profile files safely
            }
        }

        return result;
    }

    public static MappingProfile? FindBestMatch(IReadOnlyList<MappingProfile> profiles, string sampleHeader)
    {
        if (profiles.Count == 0 || string.IsNullOrWhiteSpace(sampleHeader)) return null;

        string normSample = sampleHeader.Trim().ToLowerInvariant();

        foreach (var profile in profiles)
        {
            if (string.Equals(profile.HeaderSignature?.Trim(), normSample, StringComparison.OrdinalIgnoreCase))
            {
                return profile;
            }
        }

        return null;
    }
}
