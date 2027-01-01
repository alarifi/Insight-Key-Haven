# المراجعة البصرية — Foundation v0.1.1

## ما تمت مراجعته
تمت مراجعة XAML للشاشات الحالية ومقارنتها بالمراجع المرئية المحفوظة في `docs/visual-reference/`:
- Create Vault.
- Unlock.
- Dashboard shell.

## نقاط ثابتة في XAML
- Dashboard يستخدم شبكة فيزيائية LTR لوضع المحتوى ثم Sidebar في العمود الأيمن صراحة.
- Sidebar نفسه `FlowDirection=RightToLeft`.
- ألوان Navy/Blue/Gold من Design System مستخدمة عبر ResourceDictionaries.
- الصور والأيقونات referenced داخل XAML موجودة فعليًا في `Assets`.
- MainWindow يحدد Minimum size مناسب ويستخدم Resource brushes العامة.

## حدود المراجعة البصرية
لا يوجد Windows Desktop Runtime في بيئة المراجعة، ولذلك لم يتم Render حقيقي لـWPF أو التقاط Screenshot من التطبيق التنفيذي. المراجعة هنا XAML + assets + visual references وليست ادعاءً بأن Runtime rendering تم فحصه.

## Visual Smoke Test المطلوب على Windows
1. افتح التطبيق على 100% scaling.
2. كرر على 125% و150%.
3. تحقق من عدم قص النصوص العربية.
4. تحقق من بقاء Sidebar فعليًا على اليمين.
5. تحقق من Tab navigation وFocus border.
6. تحقق من Create Vault / Unlock / Dashboard.
7. تحقق من أن Caps Lock warning يظهر في Unlock.
