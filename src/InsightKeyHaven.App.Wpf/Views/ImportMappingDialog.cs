using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using InsightKeyHaven.ImportExport;

namespace InsightKeyHaven.App.Wpf.Views;

public sealed class ImportMappingDialog : Window
{
    private readonly Dictionary<string, ComboBox> _fields = new(StringComparer.OrdinalIgnoreCase);
    private readonly TextBlock _summary;
    public Dictionary<string, string> FieldMappings => _fields.ToDictionary(k => k.Key, v => v.Value.SelectedValue as string ?? "", StringComparer.OrdinalIgnoreCase);
    public bool SaveProfile => _save.IsChecked == true;
    private readonly CheckBox _save = new() { Foreground = Brushes.White, Content = "حفظ تعيين الأعمدة للملفات المشابهة (دون حفظ أي بيانات)", IsChecked = true, Margin = new Thickness(0, 12, 0, 12) };

    public ImportMappingDialog(ImportTable table, IReadOnlyDictionary<string, string> initial)
    {
        Title = "تعيين أعمدة الاستيراد"; Width = 680; Height = 650; MinWidth = 540; MinHeight = 450;
        WindowStartupLocation = WindowStartupLocation.CenterOwner; FlowDirection = FlowDirection.RightToLeft;
        Background = new SolidColorBrush(Color.FromRgb(16, 24, 39)); Foreground = Brushes.White;
        var panel = new StackPanel { Margin = new Thickness(22) };
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        panel.Children.Add(new TextBlock { Text = "حدد معنى كل عمود قبل الاستيراد", FontSize = 20, FontWeight = FontWeights.Bold });
        panel.Children.Add(new TextBlock { Text = $"الورقة: {table.Sheet} — {table.Rows.Count:N0} صفاً. الأعمدة غير المرتبطة تُحفظ كحقول إضافية مشفرة.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 14) });
        string[] targets = ["", "App_Name", "Vendor", "Version", "Edition", "Serial", "Activation_Code", "Website_Name", "Website_URL", "Username", "Email", "Password", "Label", "Secret_Type", "Secret_Value", "Notes", "TOTP_Secret", "Recovery_Codes", "Account_ID", "Customer_ID"];
        string[] labels = ["حفظ كحقل إضافي", "اسم البرنامج", "العلامة / الشركة", "الإصدار", "فئة الإصدار", "السيريال", "رمز التفعيل", "اسم الموقع", "رابط الموقع", "اسم المستخدم", "البريد", "كلمة المرور", "العنوان", "نوع السر", "قيمة السر", "الملاحظات", "سر المصادقة الثنائية", "رموز الاسترداد", "معرف الحساب", "معرف العميل"];
        var options = targets.Select((key, index) => new KeyValuePair<string, string>(key, labels[index])).ToArray();
        foreach (string header in table.Headers)
        {
            var row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(new TextBlock { Text = header, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = header });
            var field = new ComboBox { ItemsSource = options, DisplayMemberPath = "Value", SelectedValuePath = "Key", SelectedValue = initial.GetValueOrDefault(header) ?? "", MinHeight = 32, FlowDirection = FlowDirection.LeftToRight };
            if (field.SelectedValue == null) field.SelectedValue = "";
            Grid.SetColumn(field, 1); row.Children.Add(field); panel.Children.Add(row); _fields[header] = field;
        }
        panel.Children.Add(_save);
        _summary = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 10) }; panel.Children.Add(_summary);
        var preview = new Button { Style = TryFindResource("Button.Secondary") as Style, Content = "معاينة نتيجة الربط", Padding = new Thickness(14, 8, 14, 8), Margin = new Thickness(0, 4, 0, 8) };
        preview.Click += (_, _) => Preview(table); panel.Children.Add(preview);
        var accept = new Button { Style = TryFindResource("Button.Secondary") as Style, Content = "اعتماد الربط وعرض السجلات", IsDefault = true, Padding = new Thickness(14, 8, 14, 8) };
        accept.Click += (_, _) => { if (Preview(table)) DialogResult = true; }; panel.Children.Add(accept);
        var cancel = new Button { Style = TryFindResource("Button.Secondary") as Style, Content = "إلغاء هذه الورقة", IsCancel = true, Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(14, 8, 14, 8) }; panel.Children.Add(cancel);
    }

    private bool Preview(ImportTable table)
    {
        try
        {
            var result = TabularImportReader.Parse(table, FieldMappings);
            _summary.Text = $"النتيجة: {result.Items.Count:N0} سجلاً، منها {result.Items.Count(i => i.NeedsReview):N0} تحتاج مراجعة و{result.Items.Count(i => i.IsDuplicate):N0} مكررة. الأسرار مخفية في المعاينة.";
            return true;
        }
        catch (System.IO.InvalidDataException ex) { _summary.Text = ex.Message; return false; }
    }
}
