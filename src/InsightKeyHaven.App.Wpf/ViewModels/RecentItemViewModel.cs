using InsightKeyHaven.Core;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class RecentItemViewModel : ViewModelBase
{
    public string Id { get; }
    public VaultItemType ItemType { get; }
    public string DisplayName { get; }
    public string ItemTypeLabel { get; }
    public string AccessedAtLabel { get; }

    public RecentItemViewModel(RecentItem item)
    {
        Id = item.Id;
        ItemType = item.ItemType;
        DisplayName = item.DisplayName;
        AccessedAtLabel = item.AccessedAt.ToString("g", System.Globalization.CultureInfo.CurrentCulture);

        ItemTypeLabel = ItemType switch
        {
            VaultItemType.Website => "موقع",
            VaultItemType.Application => "تطبيق",
            VaultItemType.SecureNote => "ملاحظة",
            _ => "سري"
        };
    }
}
