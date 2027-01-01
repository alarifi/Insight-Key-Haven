# إصلاحات Build/Test — v0.1.4

تاريخ الإصلاح: 19 سبتمبر 2026

## الدليل من Windows
تشغيل v0.1.3 على Windows باستخدام .NET SDK 10.0.401 أثبت أن `restore` نجح وأن **Solution بالكامل بنى بنجاح**، بما في ذلك مشروع WPF. بعد ذلك فشل `dotnet test` في 5 اختبارات من أصل 19.

## السبب الأول — اختبارات AES-GCM
.NET 10 أعاد `AuthenticationTagMismatchException` عند استخدام مفتاح خاطئ أو عند العبث بالـciphertext/tag. هذا النوع مشتق من `CryptographicException`. كانت الاختبارات تستخدم `Assert.ThrowsExactly<CryptographicException>`، وهو يفشل عمدًا إذا كان الاستثناء من نوع مشتق.

### الإصلاح
استخدام `Assert.Throws<CryptographicException>` في الاختبارات الثلاثة؛ وهو assertion غير strict ويقبل `CryptographicException` أو أي نوع مشتق منها. لم تتغير طبقة التشفير نفسها لأن السلوك الأمني صحيح: فك التشفير يفشل عند المفتاح الخاطئ أو العبث.

## السبب الثاني — SQLite يحتفظ بملف الاختبار مفتوحًا
`Microsoft.Data.Sqlite` يستخدم connection pooling افتراضيًا. رغم التخلص من `SqliteConnection` بواسطة `await using`، قد يبقى handle للملف داخل pool، ولذلك فشل حذف مجلد الاختبار وقراءة الملف مباشرة على Windows برسالة `file is being used by another process`.

### الإصلاح
جميع اتصالات الخزنة القصيرة أصبحت تستخدم:

```text
Cache=Private;Pooling=False
```

بدل `Cache=Shared` الافتراضي السابق. هذا مناسب لمرحلة Foundation الحالية ويضمن تحرير ملف vault بعد انتهاء العملية، كما يتجنب دلالات القفل الخاصة بـshared cache.

## Regression tests
أضيف `tests/test_runtime_test_regressions.py` للتحقق من:
- عدم العودة إلى `ThrowsExactly<CryptographicException>` في اختبارات AES-GCM.
- وجود `Pooling=False` في تخزين SQLite.
- عدم استخدام `Cache=Shared` في طبقة التخزين الحالية.

## بوابة التحقق التالية على Windows

```powershell
.\scripts\Build-And-Test.ps1 -NoLaunch
```

لا تعتبر v0.1.4 Windows-verified حتى يمر هذا الأمر بالكامل على جهاز Windows دون أخطاء.
