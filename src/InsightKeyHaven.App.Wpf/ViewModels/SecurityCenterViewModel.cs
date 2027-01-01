using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Security;
using InsightKeyHaven.Security.PasswordHealth;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public sealed class SecurityProblemRowViewModel : ViewModelBase
{
    private readonly PasswordHealthItem _item;
    private readonly Action<string, Core.VaultItemType> _onNavigate;

    public string TargetId => _item.TargetId;
    public Core.VaultItemType ItemType => _item.ItemType;
    public string Title => _item.Title;
    public string AccountIdentifier => _item.AccountIdentifier;
    public PasswordStrength Strength => _item.Strength;
    public string StrengthLabel => PasswordEntropyCalculator.GetArabicLabel(_item.Strength);
    public string IssuesDescription { get; }

    public ICommand NavigateCommand { get; }

    public SecurityProblemRowViewModel(PasswordHealthItem item, Action<string, Core.VaultItemType> onNavigate)
    {
        _item = item;
        _onNavigate = onNavigate;

        var issuesList = new System.Collections.Generic.List<string>();
        foreach (var issue in item.Issues)
        {
            switch (issue)
            {
                case PasswordHealthIssue.Missing:
                    issuesList.Add(Services.LocalizationService.T("Missing password", "كلمة المرور مفقودة"));
                    break;
                case PasswordHealthIssue.VeryShort:
                    issuesList.Add(Services.LocalizationService.T("Very short (< 8 chars)", "قصيرة جداً (< 8 أحرف)"));
                    break;
                case PasswordHealthIssue.Weak:
                    issuesList.Add(Services.LocalizationService.T("Weak & easy to guess", "ضعيفة وسهلة التخمين"));
                    break;
                case PasswordHealthIssue.Reused:
                    issuesList.Add(Services.LocalizationService.T("Reused across accounts", "مكررة عبر حسابات متعددة"));
                    break;
                case PasswordHealthIssue.ObviousIdentifier:
                    issuesList.Add(Services.LocalizationService.T("Contains username or email", "تحتوي على اسم الحساب أو البريد"));
                    break;
                case PasswordHealthIssue.Old:
                    issuesList.Add(Services.LocalizationService.T("Old (> 6 months)", "قديمة (أكثر من 6 أشهر)"));
                    break;
            }
        }

        IssuesDescription = issuesList.Count > 0 ? string.Join(" • ", issuesList) : Services.LocalizationService.T("Strong & secure", "آمنة وجيدة");
        NavigateCommand = new RelayCommand(() => _onNavigate(TargetId, ItemType));
    }
}

public class SecurityCenterViewModel : ViewModelBase
{
    private readonly VaultService? _vaultService;
    private readonly PasswordHealthAnalyzer? _analyzer;
    private readonly Action<string, Core.VaultItemType>? _onNavigateToItem;

    private int _overallScore;
    public int OverallScore
    {
        get => _overallScore;
        private set
        {
            SetProperty(ref _overallScore, value);
            OnPropertyChanged(nameof(OverallScoreDisplay));
        }
    }

    public string OverallScoreDisplay => TotalAccounts == 0 ? "--" : _overallScore.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private string _ratingText = Services.LocalizationService.T("Insufficient data", "لا توجد بيانات كافية للتقييم");
    public string RatingText { get => _ratingText; private set => SetProperty(ref _ratingText, value); }

    private int _totalAccounts;
    public int TotalAccounts
    {
        get => _totalAccounts;
        private set
        {
            SetProperty(ref _totalAccounts, value);
            OnPropertyChanged(nameof(OverallScoreDisplay));
            OnPropertyChanged(nameof(ShowInsufficientDataMessage));
            OnPropertyChanged(nameof(ShowAllClearMessage));
        }
    }

    private int _weakCount;
    public int WeakCount { get => _weakCount; private set => SetProperty(ref _weakCount, value); }

    private int _reusedCount;
    public int ReusedCount { get => _reusedCount; private set => SetProperty(ref _reusedCount, value); }

    private int _missingCount;
    public int MissingCount { get => _missingCount; private set => SetProperty(ref _missingCount, value); }

    private int _oldCount;
    public int OldCount { get => _oldCount; private set => SetProperty(ref _oldCount, value); }

    private int _strongCount;
    public int StrongCount { get => _strongCount; private set => SetProperty(ref _strongCount, value); }

    public ObservableRangeCollection<SecurityProblemRowViewModel> ProblemItems { get; } = new();
    public bool HasProblems => ProblemItems.Count > 0;
    public bool ShowAllClearMessage => TotalAccounts > 0 && !HasProblems;
    public bool ShowInsufficientDataMessage => TotalAccounts == 0;

    public ICommand ScanCommand { get; }

    // Parameterless constructor for screenshot rendering
    public SecurityCenterViewModel()
    {
        _overallScore = 88;
        _ratingText = Services.LocalizationService.T("Very Good", "جيد جداً");
        _totalAccounts = 12;
        _strongCount = 9;
        _weakCount = 1;
        _reusedCount = 2;
        _missingCount = 0;
        _oldCount = 1;
        ScanCommand = new RelayCommand(() => { });

        ProblemItems.Add(new SecurityProblemRowViewModel(
            new PasswordHealthItem("1", Core.VaultItemType.WebsiteLogin, "Google Account", "user@gmail.com", PasswordStrength.Weak, new[] { PasswordHealthIssue.Weak, PasswordHealthIssue.Reused }, 6, 28.5),
            (_, _) => { }));
        ProblemItems.Add(new SecurityProblemRowViewModel(
            new PasswordHealthItem("2", Core.VaultItemType.AppAccount, "Steam Gaming", "player1", PasswordStrength.Fair, new[] { PasswordHealthIssue.Reused, PasswordHealthIssue.Old }, 10, 47.0),
            (_, _) => { }));
    }

    public SecurityCenterViewModel(
        VaultService vaultService,
        PasswordHealthAnalyzer analyzer,
        Action<string, Core.VaultItemType> onNavigateToItem)
    {
        _vaultService = vaultService;
        _analyzer = analyzer;
        _onNavigateToItem = onNavigateToItem;

        ScanCommand = new AsyncRelayCommand(RunAuditAsync);
    }

    public async Task RunAuditAsync()
    {
        if (_vaultService == null || _analyzer == null) return;

        var loginsTask = _vaultService.ListAllWebsiteLoginsAsync();
        var websitesTask = _vaultService.ListWebsitesAsync(false);
        var appAccountsTask = _vaultService.ListAllAppAccountsAsync();
        var appRecordsTask = _vaultService.ListAppRecordsAsync(false);

        await Task.WhenAll(loginsTask, websitesTask, appAccountsTask, appRecordsTask);

        var logins = await loginsTask;
        var websites = await websitesTask;
        var appAccounts = await appAccountsTask;
        var appRecords = await appRecordsTask;

        var (report, problemVms) = await Task.Run(() =>
        {
            var r = _analyzer.Analyze(logins, websites, appAccounts, appRecords);
            var vms = r.Items
                .Where(item => item.Issues.Count > 0)
                .Select(item => new SecurityProblemRowViewModel(item, _onNavigateToItem ?? ((_, _) => { })))
                .ToList();
            return (r, vms);
        });

        OverallScore = report.Summary.OverallScore;
        RatingText = report.Summary.RatingText;
        TotalAccounts = report.Summary.TotalAccounts;
        WeakCount = report.Summary.WeakCount;
        ReusedCount = report.Summary.ReusedCount;
        MissingCount = report.Summary.MissingCount;
        OldCount = report.Summary.OldCount;
        StrongCount = report.Summary.StrongCount;

        ProblemItems.ReplaceRange(problemVms);
        OnPropertyChanged(nameof(HasProblems));
        OnPropertyChanged(nameof(ShowAllClearMessage));
        OnPropertyChanged(nameof(ShowInsufficientDataMessage));
    }

    public override void ClearSensitiveData()
    {
        // Zero or clear problem items
        ProblemItems.Clear();
        OnPropertyChanged(nameof(HasProblems));
        OnPropertyChanged(nameof(ShowAllClearMessage));
        OnPropertyChanged(nameof(ShowInsufficientDataMessage));
    }
}

