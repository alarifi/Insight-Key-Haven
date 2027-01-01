using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using InsightKeyHaven.ImportExport;

namespace InsightKeyHaven.App.Wpf.Views;

public sealed class ImportRecordDialog : Window
{
    private readonly ImportItem _item;
    private readonly ComboBox _type;
    private readonly TextBox _title, _parent, _vendor, _user, _url;
    private readonly PasswordBox _secret, _activation;
    private readonly TextBox _visibleSecret;
    private readonly TextBlock _error;

    public ImportRecordDialog(ImportItem item)
    {
        _item = item; Title = "مراجعة السجل وتصنيفه"; Width = 620; Height = 720; MinWidth = 500; MinHeight = 500;
        FlowDirection = FlowDirection.RightToLeft; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(16, 24, 39)); Foreground = Brushes.White;
        var panel = new StackPanel { Margin = new Thickness(22) };
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        panel.Children.Add(new TextBlock { Text = item.ReviewReason ?? "تعديل التصنيف والربط", TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = $"المصدر: {item.SourceFile} — السطر/الصف: {item.SourceLine}", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 8) });
        panel.Children.Add(new TextBlock { Text = "نوع السجل" });
        _type = new ComboBox { ItemsSource = new Dictionary<ImportItemType, string> { [ImportItemType.Application] = "برنامج", [ImportItemType.Website] = "موقع",
            [ImportItemType.WebsiteLogin] = "حساب موقع", [ImportItemType.AppAccount] = "حساب برنامج", [ImportItemType.LicenseEntry] = "ترخيص / سيريال",
            [ImportItemType.AppSecret] = "سر برنامج", [ImportItemType.SecureNote] = "ملاحظة / رمز استرداد" },
            DisplayMemberPath = "Value", SelectedValuePath = "Key", SelectedValue = item.ItemType, Margin = new Thickness(0, 4, 0, 10), MinHeight = 30 }; panel.Children.Add(_type);
        TextBox Field(string label, string value)
        {
            panel.Children.Add(new TextBlock { Text = label });
            var box = new TextBox { Text = value, Margin = new Thickness(0, 4, 0, 10), MinHeight = 30 }; panel.Children.Add(box); return box;
        }
        _title = Field("العنوان", item.DisplayTitle); _vendor = Field("العلامة / الشركة", item.Vendor);
        _parent = Field("اسم البرنامج أو الموقع المرتبط", item.ParentName); _url = Field("رابط الموقع", item.Url);
        _user = Field("اسم المستخدم أو البريد", item.UsernameOrEmail);
        panel.Children.Add(new TextBlock { Text = "السيريال / كلمة المرور / السر" });
        _secret = new PasswordBox { Password = item.PrimarySecret, MinHeight = 30, Margin = new Thickness(0, 4, 0, 8) }; panel.Children.Add(_secret);
        _visibleSecret = new TextBox { Text = item.PrimarySecret, AcceptsReturn = true, MinHeight = 60, MaxHeight = 150, Visibility = Visibility.Collapsed, TextWrapping = TextWrapping.Wrap }; panel.Children.Add(_visibleSecret);
        panel.Children.Add(new TextBlock { Text = "رمز التفعيل الإضافي للترخيص، إن وجد", Margin = new Thickness(0, 6, 0, 0) });
        _activation = new PasswordBox { Password = item.ActivationCode, MinHeight = 30, Margin = new Thickness(0, 4, 0, 8) }; panel.Children.Add(_activation);
        var reveal = new CheckBox { Foreground = Brushes.White, Content = "إظهار السر للتحرير", Margin = new Thickness(0, 6, 0, 10) };
        reveal.Checked += (_, _) => { _visibleSecret.Text = _secret.Password; _visibleSecret.Visibility = Visibility.Visible; _secret.Visibility = Visibility.Collapsed; };
        reveal.Unchecked += (_, _) => { _secret.Password = _visibleSecret.Text; _visibleSecret.Visibility = Visibility.Collapsed; _secret.Visibility = Visibility.Visible; }; panel.Children.Add(reveal);
        _error = new TextBlock { Foreground = Brushes.Orange, TextWrapping = TextWrapping.Wrap }; panel.Children.Add(_error);
        var apply = new Button { Style = TryFindResource("Button.Secondary") as Style, Content = "اعتماد التصحيح وإعادة فحص التكرار", IsDefault = true, Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 8, 0, 8) };
        apply.Click += (_, _) => Apply(); panel.Children.Add(apply);
        panel.Children.Add(new Button { Style = TryFindResource("Button.Secondary") as Style, Content = "إلغاء", IsCancel = true, Padding = new Thickness(12, 8, 12, 8) });
    }

    private void Apply()
    {
        var type = (ImportItemType)_type.SelectedValue;
        string secret = _visibleSecret.IsVisible ? _visibleSecret.Text : _secret.Password;
        bool child = type is ImportItemType.LicenseEntry or ImportItemType.AppAccount or ImportItemType.AppSecret or ImportItemType.WebsiteLogin;
        if (string.IsNullOrWhiteSpace(_title.Text) || (child && string.IsNullOrWhiteSpace(_parent.Text)) ||
            (type is not (ImportItemType.Application or ImportItemType.Website) && string.IsNullOrWhiteSpace(secret)) ||
            (type is ImportItemType.WebsiteLogin or ImportItemType.AppAccount && string.IsNullOrWhiteSpace(_user.Text)))
        { _error.Text = "أكمل العنوان والسر وبيانات الربط المطلوبة لنوع السجل."; return; }
        _item.ItemType = type; _item.DisplayTitle = _title.Text.Trim(); _item.ParentName = _parent.Text.Trim();
        _item.Vendor = _vendor.Text.Trim(); _item.UsernameOrEmail = _user.Text.Trim(); _item.Url = _url.Text.Trim();
        _item.Serial = type == ImportItemType.LicenseEntry ? secret : "";
        _item.ActivationCode = type == ImportItemType.LicenseEntry ? _activation.Password : "";
        if (_item.Username != _user.Text.Trim())
        {
            _item.Username = _user.Text.Trim();
            if (_user.Text.Contains('@', StringComparison.Ordinal)) _item.Email = _user.Text.Trim();
        }
        _item.PrimarySecret = secret; _item.ParentTempId = null; _item.ExistingItemId = _item.ExistingParentId = null;
        _item.DuplicateOfTempId = null; _item.IsDuplicate = false; _item.DuplicateReason = null;
        _item.NeedsReview = false; _item.ReviewReason = null; _item.IsValid = true; _item.ValidationError = null;
        _item.IsSelectedForImport = true; DialogResult = true;
    }
}
