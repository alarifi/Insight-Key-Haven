# تقرير التحقق — Insight KeyHaven Windows MVP Foundation v0.1.4

تاريخ المراجعة: 19 سبتمبر 2026

## الدليل الوارد من Windows
تشغيل v0.1.3 على Windows باستخدام .NET SDK 10.0.401 أظهر:
- `restore`: نجح.
- `build`: نجح لكل المشاريع، بما فيها `InsightKeyHaven.App.Wpf`.
- `dotnet test`: 19 إجماليًا، 14 نجح، 5 فشل.

## تحليل الإخفاقات الخمسة
### Security — 3 اختبارات
`AesGcm.Decrypt` أعاد `AuthenticationTagMismatchException` عند المفتاح الخاطئ أو العبث. هذا مشتق من `CryptographicException`، لكن `Assert.ThrowsExactly<CryptographicException>` يطلب النوع نفسه حرفيًا.

### Storage — اختباران
Windows رفض حذف/قراءة `vault.db` لأن `Microsoft.Data.Sqlite` يحتفظ باتصالات pooled افتراضيًا حتى بعد `Dispose` المنطقي للاتصال.

## إصلاحات v0.1.4
- استخدام `Assert.Throws<CryptographicException>` في اختبارات AES-GCM التي تختبر عقدًا عامًا من نوع CryptographicException.
- تغيير اتصالات SQLite القصيرة من `Cache=Shared` إلى `Cache=Private;Pooling=False`.
- إضافة `tests/test_runtime_test_regressions.py`.

## التحقق المنفذ في بيئة إعداد الحزمة
- `python -m pytest tests -q`: PASS — 19/19.
- `scripts/verify_structure.py`: PASS.
- `scripts/deep_static_audit.py`: PASS.
- authored C# source files: 31.
- authored XAML files: 8.
- C# source/test files lexer-checked: 41.

## القيد المتبقي
بيئة إعداد الحزمة الحالية لا تشغل WPF/.NET Windows build. لذلك لا توجد مطالبة بأن اختبارات .NET الخاصة بـv0.1.4 نجحت على Windows حتى يعاد تشغيل pipeline على جهاز Windows.

## أمر التحقق المطلوب

```powershell
.\scripts\Build-And-Test.ps1 -NoLaunch
```

إذا نجح بالكامل، يكون الأمر التالي للمراجعة البصرية:

```powershell
dotnet run --project .\src\InsightKeyHaven.App.Wpf\InsightKeyHaven.App.Wpf.csproj -c Release
```
