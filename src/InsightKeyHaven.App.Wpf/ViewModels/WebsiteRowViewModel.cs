using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class WebsiteRowViewModel : ViewModelBase
{
    public string Id { get; }
    public string Name { get; }
    public string PrimaryUrl { get; }
    public int LoginCount { get; }
    public bool IsFavorite { get; }
    public bool IsActive { get; }
    public IReadOnlyList<string> Tags { get; }

    private bool _isExpanded;
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }

    public ObservableCollection<WebsiteLogin> Logins { get; } = new();

    public ICommand ToggleExpandCommand { get; }

    public WebsiteRowViewModel(Website website, int loginCount, IEnumerable<WebsiteLogin>? logins = null)
    {
        Id = website.Id;
        Name = website.Name;
        PrimaryUrl = website.PrimaryUrl ?? string.Empty;
        IsFavorite = website.IsFavorite;
        IsActive = !website.DeletedAt.HasValue;
        LoginCount = loginCount;
        Tags = website.Tags ?? Array.Empty<string>();
        ToggleExpandCommand = new RelayCommand(() => IsExpanded = !IsExpanded);

        if (logins != null)
        {
            foreach (var l in logins) Logins.Add(l);
        }
    }

    public string DisplayName => Name;
    public string LoginCountDisplay => Services.LocalizationService.T(
        LoginCount == 1 ? "1 account" : $"{LoginCount} accounts",
        LoginCount == 1 ? "حساب واحد" : $"{LoginCount} حسابات");
    public string Description => !string.IsNullOrEmpty(PrimaryUrl)
        ? PrimaryUrl
        : (LoginCount > 0 ? LoginCountDisplay : string.Empty);
    public string TagsDisplay => Tags.Count > 0 ? string.Join(" ", Tags) : string.Empty;
}
