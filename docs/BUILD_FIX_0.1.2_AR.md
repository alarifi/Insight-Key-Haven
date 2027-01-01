# إصلاحات Build — v0.1.2

## الدليل الذي كشف المشكلة
أول Build فعلي على Windows باستخدام .NET SDK 10.0.401 وصل إلى مرحلة compilation، ثم فشل لأن `TreatWarningsAsErrors=true` جعل قواعد Code Analysis التالية أخطاء بناء:

1. `CA1822` على عمليات التشفير والـKDF عديمة الحالة. هذه الخدمات مسجلة كـinstances في Dependency Injection ويُقصد الاحتفاظ بهذا seam لتبديل التنفيذ/الاختبار لاحقًا، لذلك تم Suppress للقاعدة على **الطرق الثلاث فقط** مع Justification صريح، بدل تعطيل CA1822 للمشروع كله.
2. `CA1707` على أسماء اختبارات MSTest التي تحتوي underscores. تم إعادة تسمية كل أسماء الاختبارات إلى PascalCase بدون underscores، بدل تعطيل القاعدة.
3. فاحص عدم وجود Network APIs كان يمسح `src/**/obj/**/*.g.cs` بعد البناء؛ الـSDK يولد `System.Net.Http` ضمن GlobalUsings حتى عندما لا يستخدم التطبيق الشبكة. تم حصر الفحص في **authored source فقط** واستثناء `bin/obj`.
4. Windows PowerShell 5 لا يجعل `$ErrorActionPreference = Stop` كافيًا لإيقاف السكربت عند فشل native executable. تمت إضافة فحص `$LASTEXITCODE` بعد كل `dotnet` وPython command.

## المطلوب على Windows

```powershell
.\scripts\Build-And-Test.ps1 -NoLaunch
```

إذا نجح بالكامل، بعدها:

```powershell
dotnet run --project .\src\InsightKeyHaven.App.Wpf\InsightKeyHaven.App.Wpf.csproj -c Release
```
