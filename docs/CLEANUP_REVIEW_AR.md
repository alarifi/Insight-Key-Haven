# تقرير تنظيف ومراجعة الحزمة

## ما تم تنظيفه
- حذف `.pytest_cache` و`__pycache__` وملفات Python المولدة.
- حذف Prototype HTML القديم من داخل حزمة Windows لتجنب خلط التصميم بالتطبيق الحقيقي.
- حذف نسخ صور متكررة من الجذر مع إبقاء مصادر التصميم والأصول المستخدمة.
- نقل قالب CSV إلى `templates/`.
- إضافة `.editorconfig`.
- توسيع `.gitignore` ليشمل artifacts الشائعة.
- إضافة `scripts/Clean.ps1`.
- تحسين `Build-And-Test.ps1` وإضافة `-NoLaunch` وفحص .NET 10.

## تحسينات أمنية
- إضافة `VaultMetadataValidator` قبل تشغيل Argon2id على metadata مقروءة من القرص.
- وضع حدود قصوى آمنة لمعلمات KDF المقروءة من metadata.
- قفل الجلسة قبل محاولة Unlock جديدة.
- مسح نسخ password/salt المؤقتة في `Argon2idKeyDeriver`.
- ضمان مسح AAD المؤقت حتى عند فشل عملية SQLite.

## حدود المراجعة
تم فحص المصدر سطرًا سطرًا آليًا وبمراجعة يدوية للملفات الأمنية وWPF الأساسية، وتم تحليل XML/XAML ومراجع المشاريع والأصول. لا يمكن إثبات build/runtime WPF في بيئة Linux الحالية لعدم توفر .NET SDK/Windows Desktop Runtime.
