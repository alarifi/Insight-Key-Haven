using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class TrashViewModel : ViewModelBase
{
    private readonly VaultService? _vaultService;

    public ObservableRangeCollection<TrashItemViewModel> Items { get; } = new();
    public bool HasItems => Items.Count > 0;

    public ICommand RestoreCommand { get; }
    public ICommand HardDeleteCommand { get; }
    public ICommand EmptyTrashCommand { get; }

    public TrashViewModel()
    {
        RestoreCommand = new RelayCommand<TrashItemViewModel>(_ => { });
        HardDeleteCommand = new RelayCommand<TrashItemViewModel>(_ => { });
        EmptyTrashCommand = new RelayCommand(() => { });
    }

    public TrashViewModel(VaultService vaultService)
    {
        _vaultService = vaultService;
        RestoreCommand = new AsyncRelayCommand<TrashItemViewModel>(async (item, ct) =>
        {
            if (item != null)
            {
                await _vaultService.RestoreFromTrashAsync(item.Id, ct);
                await LoadAsync();
            }
        });
        HardDeleteCommand = new AsyncRelayCommand<TrashItemViewModel>(async (item, ct) =>
        {
            if (item != null)
            {
                var confirm = MessageBox.Show(
                    $"هل أنت متأكد من حذف \"{item.DisplayName}\" نهائياً؟ لا يمكن التراجع عن هذا الإجراء.",
                    "تأكيد الحذف النهائي",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (confirm == MessageBoxResult.Yes)
                {
                    await _vaultService.HardDeleteAsync(item.Id, ct);
                    await LoadAsync();
                }
            }
        });
        EmptyTrashCommand = new AsyncRelayCommand(async (ct) =>
        {
            if (!HasItems) return;
            var confirm = MessageBox.Show(
                $"هل أنت متأكد من إفراغ سلة المحذوفات بالكامل ({Items.Count} عنصر) نهائياً؟\n\nلا يمكن التراجع أو استعادة أي بيانات بعد هذا الإجراء.",
                "تأكيد إفراغ سلة المحذوفات",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm == MessageBoxResult.Yes)
            {
                await _vaultService.EmptyTrashAsync(ct);
                await LoadAsync();
            }
        });
    }

    public async Task LoadAsync()
    {
        if (_vaultService == null) return;
        try
        {
            var trashed = await _vaultService.ListTrashedAsync();
            var list = new List<TrashItemViewModel>(trashed.Count);
            foreach (var t in trashed)
            {
                list.Add(new TrashItemViewModel(t.Id, t.ItemType, t.DisplayName, RestoreCommand, HardDeleteCommand));
            }
            Items.ReplaceRange(list);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"Error loading trash: {ex}"); }
        OnPropertyChanged(nameof(HasItems));
    }
}

public class TrashItemViewModel : ViewModelBase
{
    public string Id { get; }
    public string ItemType { get; }
    public string DisplayName { get; }
    public string Description => ItemTypeLabel;
    public string ItemTypeLabel => ItemType switch
    {
        "website" => "موقع",
        "application" => "تطبيق",
        "secure_note" => "ملاحظة آمنة",
        "website_login" => "بيانات دخول",
        "license_entry" => "ترخيص ورمز تفعيل",
        "document" => "مستند مشفر",
        _ => ItemType
    };

    public ICommand RestoreItemCommand { get; }
    public ICommand DeletePermanentCommand { get; }

    public TrashItemViewModel(string id, string itemType, string displayName, ICommand? restoreCmd = null, ICommand? deleteCmd = null)
    {
        Id = id;
        ItemType = itemType;
        DisplayName = displayName;
        RestoreItemCommand = new RelayCommand(() => restoreCmd?.Execute(this));
        DeletePermanentCommand = new RelayCommand(() => deleteCmd?.Execute(this));
    }
}
