# Threat Model — Insight KeyHaven v0.1

## ما نحميه
- Vault Data Key (VDK)
- كلمات المرور والسيريالات وTOTP والأسرار المستقبلية
- Payloads المخزنة في SQLite

## التهديدات داخل نطاق v0.1
- قراءة ملفات الخزنة بعد نسخ القرص أو المجلد.
- تخمين Master Password خارج التطبيق.
- العبث بـ ciphertext أو authentication tag.
- بقاء مفتاح الخزنة في الذاكرة بعد القفل.
- تسرب الأسرار إلى Logs أو schema واضح.

## الضوابط
- Master Password لا يُخزن.
- Argon2id يشتق KEK مع salt عشوائي.
- VDK عشوائي 256-bit ويُلف بـ AES-256-GCM.
- كل item payload له nonce فريد وAAD مرتبط بمعرف العنصر ونوعه.
- VaultSession يمسح نسخة المفتاح عند Lock/Dispose.
- SQLite لا يحتوي أعمدة Password/Serial/Secret plaintext.
- لا Network API أو telemetry في المصدر الحالي.

## خارج نطاق v0.1
- Malware أو keylogger يعمل بصلاحيات المستخدم.
- Memory dump أثناء كون الخزنة مفتوحة.
- حماية ضد مسؤول النظام/Kernel compromise.
- Browser extension وAndroid وCloud sync.

## ملاحظة Recovery
Recovery Key لم يُنفذ في v0.1. لا يوجد Backdoor لاستعادة Master Password. فقدان كلمة المرور في هذه المرحلة يعني عدم إمكانية فتح الخزنة.
