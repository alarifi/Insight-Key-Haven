from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(rel: str) -> str:
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def test_mstest_v4_uses_current_exception_assertions():
    offenders = []
    for path in (ROOT / "tests").rglob("*.cs"):
        if any(part in {"bin", "obj"} for part in path.parts):
            continue
        if "Assert.ThrowsException<" in path.read_text(encoding="utf-8-sig"):
            offenders.append(str(path.relative_to(ROOT)))
    assert not offenders, "MSTest v4 removed Assert.ThrowsException: " + ", ".join(offenders)


def test_wpf_files_using_io_identifiers_import_system_io():
    required = [
        "src/InsightKeyHaven.App.Wpf/Services/AppPaths.cs",
        "src/InsightKeyHaven.App.Wpf/ViewModels/CreateVaultViewModel.cs",
        "src/InsightKeyHaven.App.Wpf/ViewModels/UnlockViewModel.cs",
    ]
    offenders = [rel for rel in required if "using System.IO;" not in read(rel)]
    assert not offenders, "Missing explicit System.IO import: " + ", ".join(offenders)


def test_secure_password_marshaller_uses_span_destination_overload():
    text = read("src/InsightKeyHaven.App.Wpf/Services/SecurePasswordMarshaller.cs")
    assert "Encoding.UTF8.GetBytes(buffer.AsSpan(0, secureString.Length))" not in text
    assert "Encoding.UTF8.GetByteCount" in text
    assert "Encoding.UTF8.GetBytes(" in text and "bytes.AsSpan()" in text


def test_inactivity_monitor_uses_guard_api_for_timeout():
    text = read("src/InsightKeyHaven.App.Wpf/Services/InactivityMonitor.cs")
    assert "ArgumentOutOfRangeException.ThrowIfLessThanOrEqual" in text
    assert "if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException" not in text


def test_main_window_documents_wpf_lifecycle_disposal_for_ca1001():
    text = read("src/InsightKeyHaven.App.Wpf/MainWindow.xaml.cs")
    has_suppression = "CA1001" in text and "Closed" in text and "Dispose" in text
    implements_disposable = "class MainWindow : Window, IDisposable" in text
    assert has_suppression or implements_disposable
