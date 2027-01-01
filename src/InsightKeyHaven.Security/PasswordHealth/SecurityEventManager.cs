using System;
using System.Collections.Generic;

namespace InsightKeyHaven.Security.PasswordHealth;

public enum SecurityEventType
{
    VaultCreated,
    VaultUnlocked,
    VaultLocked,
    BackupCreated,
    RestoreCompleted,
    HealthScanCompleted
}

public sealed record SecurityEventEntry(
    SecurityEventType EventType,
    string Description,
    DateTimeOffset Timestamp
);

public sealed class SecurityEventManager
{
    private readonly List<SecurityEventEntry> _events = new();
    private readonly object _lock = new();

    public void RecordEvent(SecurityEventType eventType, string description)
    {
        lock (_lock)
        {
            _events.Insert(0, new SecurityEventEntry(eventType, description, DateTimeOffset.UtcNow));
            if (_events.Count > 50)
            {
                _events.RemoveAt(_events.Count - 1);
            }
        }
    }

    public IReadOnlyList<SecurityEventEntry> GetRecentEvents()
    {
        lock (_lock)
        {
            return _events.ToArray();
        }
    }
}
