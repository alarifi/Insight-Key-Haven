using System;
using System.Collections.Generic;
using System.Linq;
using InsightKeyHaven.Core;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.Services;

public class RecentItemsService
{
    private readonly List<RecentItem> _items = new();
    private readonly object _lock = new();

    public void RecordAccess(string id, VaultItemType type, string displayName)
    {
        lock (_lock)
        {
            var existing = _items.FirstOrDefault(x => x.Id == id && x.ItemType == type);
            if (existing != null)
            {
                _items.Remove(existing);
            }

            _items.Insert(0, new RecentItem(id, type, displayName, DateTimeOffset.UtcNow));

            if (_items.Count > 10)
            {
                _items.RemoveAt(10);
            }
        }
    }

    public IReadOnlyList<RecentItem> GetRecent()
    {
        lock (_lock)
        {
            return _items.ToList();
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _items.Clear();
        }
    }
}
