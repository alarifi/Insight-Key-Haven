# مواصفات المرحلة الأولى — Insight KeyHaven Windows MVP Foundation v0.1

## الهدف
إنشاء أساس تطبيق Windows حقيقي يعمل محليًا وخارج الإنترنت، مبني بـ C# و.NET 10 وWPF وMVVM، ويؤسس بصورة صحيحة للأمان والتشفير والتخزين قبل إدخال بيانات المستخدم الحقيقية.

## النطاق المنفذ في v0.1
1. Solution متعدد المشاريع بفصل UI/Core/Security/Storage/ImportExport والاختبارات.
2. First Run لإنشاء خزنة جديدة باستخدام Master Password دون حفظ كلمة المرور نفسها.
3. اشتقاق KEK باستخدام Argon2id ومِلْح عشوائي.
4. إنشاء Vault Data Key عشوائي 256-bit ولفّه بـ AES-256-GCM.
5. Unlock باستخدام Master Password مع رفض كلمة المرور الخاطئة واكتشاف العبث.
6. VaultSession في الذاكرة مع تصفير المفتاح عند القفل/الإغلاق قدر الإمكان.
7. SQLite لهيكل البيانات مع EncryptedPayload/Nonce/Tag دون أعمدة أسرار Plaintext.
8. Repository عام لتخزين Payload مشفر في SQLite.
9. واجهة WPF عربية RTL: Create Vault، Unlock، Dashboard Shell أولي مطابق لنظام التصميم.
10. Manual Lock + Auto-lock بعد الخمول.
11. Canonical Import Model وتعريف رؤوس CSV القياسية كأساس للمراحل التالية.
12. وثائق بناء وتشغيل واختبارات وThreat Model.

## غير داخل نطاق v0.1
- Windows Hello quick unlock.
- Browser Extension.
- Android.
- CRUD الكامل للمواقع والتطبيقات والسيريالات.
- Import adapters الفعلية لبرامج الطرف الثالث.
- المستندات المشفرة والنسخ الاحتياطي الكامل.

هذه العناصر تأتي في مراحل لاحقة بعد التحقق من الأساس الأمني.

## متطلبات الأمان
- Master Password لا يكتب على القرص ولا في Logs.
- لا توجد Telemetry أو Network calls في النسخة الحالية.
- AES-GCM Nonce فريد لكل عملية تشفير.
- Salt عشوائي لكل خزنة.
- كل Payload حساس يخزن مشفرًا.
- أي فشل Authentication Tag يعامل كفشل فك تشفير/كلمة مرور أو عبث.
- الملفات المؤقتة للكتابة Metadata تستخدم كتابة ذرية ثم Replace/Move.

## معايير القبول
- هيكل المشاريع والمراجع صحيح.
- XAML صالح XML ولا يحتوي أسرارًا.
- كود التشفير يملك اختبارات لـ round-trip، wrong key/password، tamper detection، nonce uniqueness.
- كود SQLite يملك اختبارات لتهيئة schema وتخزين payload مشفر دون plaintext.
- UI يملك Create/Unlock/Dashboard states وقفل يدوي.
- المشروع يستهدف `net10.0-windows` ويستخدم WPF.
