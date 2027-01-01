# حالة مشروع Insight KeyHaven — المرجع الموحد (v0.8)

> **آخر تحديث:** 2026-12-03
> **المسار الرسمي النشط للمشروع:** `E:\PortableApps\insight software\InsightKeyHaven`

---

## 1. تنظيم المجلدات والأرشفة
تم توحيد المشروع في هذا المسار وأرشفة النسخ والملفات السابقة داخل `_archive/`:
- `_archive/InsightKeyHaven_Windows_v0.1.4/` — نسخة التأسيس القديمة (v0.1.4) ونسختها الاحتياطية.
- `_archive/design_and_assets/` — ملفات الصور والأيقونات المبعثرة ومجلدات التصميم السابقة.
- تم الإبقاء على مجلد `E:\PortableApps\insight software\بيت الاسرار\اسرار` دون تغيير لاحتوائه على بيانات/مفاتيح شخصية.

---

## 2. ما تم إنجازه فعليًا حتى الآن (`v0.8`)

### أ. النواة والأمان والتخزين (`Core` / `Security` / `Storage`)
- حل .NET 10 / C# / WPF + MVVM متعدد المشاريع (`InsightKeyHaven.sln`).
- إنشاء خزنة محلية، اشتقاق المفتاح بـ **Argon2id**، وتشفير VDK والبيانات بـ **AES-256-GCM**.
- التحقق من الـ Metadata، وإدارة جلسة الخزنة (`VaultSession`) مع تصفير المفتاح والقفل التلقائي عند الخمول.
- قاعدة بيانات SQLite بهيكل مشفر (`EncryptedPayload + Nonce + Tag`).
- نماذج البيانات الكاملة: المواقع والحسابات، التطبيقات والإصدارات والسيريالات، التراخيص، الملاحظات الآمنة، المستندات المشفرة، المفضلة، الوسوم، السلة، وتقارير فحص الأمان.
- إضافة ملف عميل التراخيص SaaS في `src/InsightKeyHaven.Core/Licensing/InsightLicenseClient.cs` (منقول من نسخة `2026-10-11`).

### ب. الواجهة المدمجة والشاشات (`App.Wpf` — 24 شاشة و32 ViewModel)
- تطبيق الواجهة المدمجة (`1280×720`، `MinWidth=1024`, `MinHeight=600`) مع اختصار `Ctrl+K` للبحث.
- الشاشات المنفذة:
  - `CreateVaultView`, `UnlockView`, `DashboardView`, `NavigationSidebarView`
  - `WebsitesView`, `WebsiteDetailView`
  - `AppsView`, `AppDetailView`, `LicensesView`
  - `SecureNotesView`, `SecureNoteDetailView`, `DocumentsView`
  - `FavoritesView`, `TrashView`, `SearchView`, `QuickAddView`, `QuickLauncherWindow`
  - `SecurityCenterView`, `PasswordGeneratorView`, `BackupCenterView`, `VaultCleanupView`, `SettingsView`
  - `ImportCenterView`, `CsvImportView`

### ج. الاستيراد والتصدير (`ImportExport` — 35 ملفًا)
- محولات استيراد: `ChromeCsvAdapter`, `EdgeCsvAdapter`, `BitwardenCsvAdapter`, `BitwardenJsonAdapter`, `OnePasswordCsvAdapter`, `KeePassCsvAdapter`, `CanonicalCsvAdapter`, `SoftwareKeyListIniAdapter`, `StructuredWebsiteTxtAdapter`, `ArchiveImportProcessor`.
- كشف التكرارات والتعارضات (`DuplicateConflictEngine`, `DuplicateDetector`) والتصنيف الدلالي والتصدير (`VaultExportService`).

### د. الخدمات المتقدمة وإضافة المتصفح
- خدمات التطبيق (`src/InsightKeyHaven.App.Wpf/Services/`): `VaultService`, `VaultCoordinator`, `SearchService`, `ClipboardService`, `GlobalHotkeyService`, `TrayService`, `EmergencyKitService`, `VaultDeduplicationAnalyzer`, `VaultIpcServer`, `NativeMessagingHostRunner`.
- إضافة المتصفح في `src/InsightKeyHaven.BrowserExtension/` وملف التهيئة `InsightKeyHaven_App_Executable/com.insight.keyhaven.json`.
- نسخة تنفيذية مجمعة مبدئيًا في `InsightKeyHaven_App_Executable/InsightKeyHaven.exe` (بتاريخ 2026-09-27).
- لقطات الفحص البصري لجميع الشاشات (100% / 125% / 150%) في `visual_qa/` و`docs/screenshots/`.

---

## 3. ما تبقى لإكمال البرنامج بشكله النهائي

1. **التحقق من البناء والاختبارات**:
   - تشغيل `dotnet build InsightKeyHaven.sln -c Release` و`dotnet test InsightKeyHaven.sln -c Release` من بيئة Windows محليًا للتأكد من نجاح البناء وجميع الاختبارات بعد دمج `InsightLicenseClient.cs` (ملاحظة: تعذر إتمام البناء في جلسة الفحص عن بُعد بسبب انتهاء مهلة 90 ثانية على القرص).
2. **ربط نظام التراخيص (`InsightLicenseClient`)**:
   - ربط `InsightLicenseClient` بواجهة `App.Wpf` (شاشة التفعيل/الإعدادات والتحقق عند التشغيل).
   - تغيير `productId` الافتراضي في `InsightLicenseClient` من `"INSIGHT_FILE_COMPRESS_PRO"` إلى معرف `Insight KeyHaven` الخاص بك.
3. **الاختبار النهائي لإضافة المتصفح (Browser Extension)**:
   - تسجيل Native Messaging Host (`com.insight.keyhaven.json`) واختبار الربط الفعلي مع Chrome/Edge.
4. **التغليف والإصدار النهائي (Release & Installer)**:
   - إعادة نشر النسخة التنفيذية النهائية في `InsightKeyHaven_App_Executable` أو مجلد `Release`.
   - إنشاء المثبت (Installer / Portable Package) وتجربة التثبيت والتشغيل النظيف على Windows.
