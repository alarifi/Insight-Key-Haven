using System;
using System.Windows.Input;
using System.Windows.Media;
using InsightKeyHaven.App.Wpf.Commands;
using InsightKeyHaven.App.Wpf.Services;
using InsightKeyHaven.Core.Security;
using InsightKeyHaven.Security.Cryptography;
using InsightKeyHaven.Security.PasswordHealth;

namespace InsightKeyHaven.App.Wpf.ViewModels;

public class PasswordGeneratorViewModel : ViewModelBase
{
    private readonly ClipboardService? _clipboardService;
    private readonly Action<string>? _onPasswordSelected;

    private int _length = 16;
    public int Length
    {
        get => _length;
        set
        {
            if (SetProperty(ref _length, value))
            {
                Generate();
            }
        }
    }

    private bool _includeUppercase = true;
    public bool IncludeUppercase
    {
        get => _includeUppercase;
        set
        {
            if (SetProperty(ref _includeUppercase, value))
            {
                EnsureAtLeastOneOption();
                Generate();
            }
        }
    }

    private bool _includeLowercase = true;
    public bool IncludeLowercase
    {
        get => _includeLowercase;
        set
        {
            if (SetProperty(ref _includeLowercase, value))
            {
                EnsureAtLeastOneOption();
                Generate();
            }
        }
    }

    private bool _includeNumbers = true;
    public bool IncludeNumbers
    {
        get => _includeNumbers;
        set
        {
            if (SetProperty(ref _includeNumbers, value))
            {
                EnsureAtLeastOneOption();
                Generate();
            }
        }
    }

    private bool _includeSymbols = true;
    public bool IncludeSymbols
    {
        get => _includeSymbols;
        set
        {
            if (SetProperty(ref _includeSymbols, value))
            {
                EnsureAtLeastOneOption();
                Generate();
            }
        }
    }

    private bool _excludeAmbiguous;
    public bool ExcludeAmbiguous
    {
        get => _excludeAmbiguous;
        set
        {
            if (SetProperty(ref _excludeAmbiguous, value))
            {
                Generate();
            }
        }
    }

    private static readonly SolidColorBrush VeryWeakBrush = CreateFrozenBrush("#FF4D4D");
    private static readonly SolidColorBrush WeakBrush = CreateFrozenBrush("#FF7A8A");
    private static readonly SolidColorBrush FairBrush = CreateFrozenBrush("#F6C760");
    private static readonly SolidColorBrush StrongBrush = CreateFrozenBrush("#79A0FF");
    private static readonly SolidColorBrush VeryStrongBrush = CreateFrozenBrush("#4FD1C5");

    private static SolidColorBrush CreateFrozenBrush(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    private string _generatedPassword = string.Empty;
    public string GeneratedPassword
    {
        get => _generatedPassword;
        private set
        {
            if (SetProperty(ref _generatedPassword, value))
            {
                Strength = PasswordEntropyCalculator.EvaluateStrength(value);
                StrengthLabel = PasswordEntropyCalculator.GetArabicLabel(Strength);
                Entropy = (int)Math.Round(PasswordEntropyCalculator.CalculateEntropy(value));

                (StrengthColorHex, StrengthPercent) = Strength switch
                {
                    PasswordStrength.VeryWeak => ("#FF4D4D", 20.0),
                    PasswordStrength.Weak => ("#FF7A8A", 40.0),
                    PasswordStrength.Fair => ("#F6C760", 60.0),
                    PasswordStrength.Strong => ("#79A0FF", 80.0),
                    _ => ("#4FD1C5", 100.0)
                };

                StrengthBrush = Strength switch
                {
                    PasswordStrength.VeryWeak => VeryWeakBrush,
                    PasswordStrength.Weak => WeakBrush,
                    PasswordStrength.Fair => FairBrush,
                    PasswordStrength.Strong => StrongBrush,
                    _ => VeryStrongBrush
                };
            }
        }
    }

    private PasswordStrength _strength;
    public PasswordStrength Strength { get => _strength; private set => SetProperty(ref _strength, value); }

    private string _strengthLabel = string.Empty;
    public string StrengthLabel { get => _strengthLabel; private set => SetProperty(ref _strengthLabel, value); }

    private string _strengthColorHex = "#4FD1C5";
    public string StrengthColorHex { get => _strengthColorHex; private set => SetProperty(ref _strengthColorHex, value); }

    private Brush _strengthBrush = VeryStrongBrush;
    public Brush StrengthBrush { get => _strengthBrush; private set => SetProperty(ref _strengthBrush, value); }

    private double _strengthPercent = 100;
    public double StrengthPercent { get => _strengthPercent; private set => SetProperty(ref _strengthPercent, value); }

    private int _entropy;
    public int Entropy { get => _entropy; private set => SetProperty(ref _entropy, value); }

    private string _statusMessage = string.Empty;
    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (SetProperty(ref _statusMessage, value))
            {
                OnPropertyChanged(nameof(HasStatusMessage));
            }
        }
    }

    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);

    public ICommand GenerateCommand { get; }
    public ICommand CopyCommand { get; }
    public ICommand UsePasswordCommand { get; }

    // Parameterless constructor for screenshot rendering
    public PasswordGeneratorViewModel()
    {
        _generatedPassword = "W#9kP!2mX$7vL@4z";
        _strength = PasswordStrength.VeryStrong;
        _strengthLabel = Services.LocalizationService.T("Very Strong", "قوية جداً");
        _strengthColorHex = "#4FD1C5";
        _strengthBrush = VeryStrongBrush;
        _strengthPercent = 100;
        _entropy = 95;
        GenerateCommand = new RelayCommand(() => { });
        CopyCommand = new RelayCommand(() => { });
        UsePasswordCommand = new RelayCommand(() => { });
    }

    public PasswordGeneratorViewModel(ClipboardService clipboardService, Action<string>? onPasswordSelected = null)
    {
        _clipboardService = clipboardService;
        _onPasswordSelected = onPasswordSelected;

        GenerateCommand = new RelayCommand(Generate);
        CopyCommand = new RelayCommand(CopyPassword);
        UsePasswordCommand = new RelayCommand(UsePassword);

        Generate();
    }

    private void EnsureAtLeastOneOption()
    {
        if (!_includeUppercase && !_includeLowercase && !_includeNumbers && !_includeSymbols)
        {
            _includeLowercase = true;
            OnPropertyChanged(nameof(IncludeLowercase));
        }
    }

    public void Generate()
    {
        var options = new PasswordGeneratorOptions(
            Length: Length,
            IncludeUppercase: IncludeUppercase,
            IncludeLowercase: IncludeLowercase,
            IncludeNumbers: IncludeNumbers,
            IncludeSymbols: IncludeSymbols,
            ExcludeAmbiguous: ExcludeAmbiguous
        );

        GeneratedPassword = CryptoRandomPasswordGenerator.Generate(options);
        StatusMessage = string.Empty;
    }

    private void CopyPassword()
    {
        if (!string.IsNullOrEmpty(GeneratedPassword) && _clipboardService != null)
        {
            _clipboardService.CopySecure(GeneratedPassword);
            StatusMessage = "تم نسخ كلمة المرور إلى الحافظة بأمان (تُمحى تلقائياً بعد 30 ثانية)";
        }
    }

    private void UsePassword()
    {
        if (!string.IsNullOrEmpty(GeneratedPassword))
        {
            _onPasswordSelected?.Invoke(GeneratedPassword);
        }
    }

    public override void ClearSensitiveData()
    {
        GeneratedPassword = string.Empty;
        StatusMessage = string.Empty;
    }
}
