# إصلاحات Build — v0.1.3

هذا الإصدار مبني على نتيجة التشغيل الثاني الفعلية على Windows/.NET 10.0.401.

## السبب الجذري
1. المشروع يستخدم MSTest 4.4.1 بينما بعض الاختبارات بقيت على API `Assert.ThrowsException<T>` القديم.
2. مرحلة WPF temporary compile لم تجد رموز `System.IO` المستخدمة من ملفات التطبيق المعنية، لذلك أصبحت imports الصريحة مطلوبة.
3. `Encoding.UTF8.GetBytes(ReadOnlySpan<char>)` لا يقدم overload يعيد `byte[]` في الصيغة المستخدمة؛ يلزم تخصيص الوجهة وتمرير `Span<byte>`.
4. مستوى التحليل `latest-recommended` مع `TreatWarningsAsErrors=true` فعّل CA1512 وCA1001.

## ما تم تغييره
- استخدام `Assert.ThrowsExactly<T>` في اختبارات Security.
- imports صريحة لـ`System.IO`.
- ترميز SecureString إلى مصفوفة bytes محسوبة الحجم مع Span destination.
- Guard API لـTimeSpan.
- suppression موضعي ومبرر لـMainWindow بدل تعطيل CA1001 عالميًا.
- regression tests ثابتة للأسباب الخمسة.

## ما لم يتم فعله
- لم يتم تخفيض `TreatWarningsAsErrors`.
- لم يتم تعطيل analyzers عالميًا.
- لم يتم خفض المشروع إلى .NET 9 أو MSTest أقدم.
- لم يتم اعتبار static checks بديلًا عن Build Windows.
