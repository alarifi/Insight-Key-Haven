using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace InsightKeyHaven.App.Wpf.Services;

public static class EmergencyKitService
{
    public static async Task<string> GenerateEmergencyKitHtmlAsync(string destinationPath, string vaultLocation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

        var dateStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture);
        var machineName = Environment.MachineName;
        var userName = Environment.UserName;

        var html = $@"<!DOCTYPE html>
<html lang=""ar"" dir=""rtl"">
<head>
    <meta charset=""UTF-8"">
    <title>وثيقة استعادة الطوارئ — Insight KeyHaven Emergency Kit</title>
    <style>
        body {{
            font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif;
            background-color: #f8fafc;
            color: #0f172a;
            margin: 0;
            padding: 30px;
            direction: rtl;
        }}
        .sheet {{
            max-width: 800px;
            margin: 0 auto;
            background: #ffffff;
            border: 2px solid #0f172a;
            border-radius: 10px;
            padding: 40px;
            box-shadow: 0 4px 12px rgba(0,0,0,0.08);
        }}
        .header {{
            display: flex;
            justify-content: space-between;
            align-items: center;
            border-bottom: 2px solid #e2e8f0;
            padding-bottom: 20px;
            margin-bottom: 25px;
        }}
        .brand-title {{
            font-size: 24px;
            font-weight: bold;
            color: #0284c7;
            margin: 0;
        }}
        .brand-subtitle {{
            font-size: 13px;
            color: #64748b;
            margin-top: 4px;
        }}
        .badge {{
            display: inline-block;
            background: #fef2f2;
            color: #dc2626;
            border: 1px solid #f87171;
            padding: 6px 14px;
            border-radius: 20px;
            font-weight: bold;
            font-size: 12px;
        }}
        .warning-box {{
            background: #fffbeb;
            border-right: 4px solid #f59e0b;
            padding: 14px 18px;
            margin-bottom: 25px;
            font-size: 13px;
            line-height: 1.6;
            color: #78350f;
        }}
        .section-title {{
            font-size: 16px;
            font-weight: bold;
            margin: 24px 0 10px;
            color: #1e293b;
            border-bottom: 1px solid #e2e8f0;
            padding-bottom: 6px;
        }}
        .info-table {{
            width: 100%;
            border-collapse: collapse;
            margin-bottom: 20px;
        }}
        .info-table td {{
            padding: 10px 14px;
            border: 1px solid #e2e8f0;
            font-size: 14px;
        }}
        .info-label {{
            background: #f1f5f9;
            font-weight: bold;
            width: 35%;
            color: #334155;
        }}
        .field-box {{
            border: 1.5px dashed #94a3b8;
            border-radius: 6px;
            padding: 14px;
            background: #fafafa;
            min-height: 48px;
            margin-top: 8px;
            font-family: monospace;
            font-size: 16px;
            letter-spacing: 1px;
        }}
        .footer {{
            margin-top: 40px;
            padding-top: 20px;
            border-top: 1px solid #e2e8f0;
            font-size: 11px;
            color: #94a3b8;
            text-align: center;
        }}
        @media print {{
            body {{
                background: #ffffff;
                padding: 0;
            }}
            .sheet {{
                border: 1px solid #000;
                box-shadow: none;
                padding: 25px;
            }}
            .no-print {{
                display: none;
            }}
        }}
    </style>
</head>
<body>
    <div class=""sheet"">
        <div class=""header"">
            <div>
                <h1 class=""brand-title"">Insight KeyHaven</h1>
                <div class=""brand-subtitle"">وثيقة استعادة الطوارئ الرسمية — Emergency Recovery Kit</div>
            </div>
            <div class=""badge"">سري وشخصي للغاية</div>
        </div>

        <div class=""warning-box"">
            <strong>إرشادات الأمان القصوى:</strong> هذه الوثيقة تحتوي على معلومات الطوارئ الأساسية للوصول إلى خزنتك المشفرة دون اتصال بالإنترنت.
            احفظ هذه النسخة الورقية المطبوعة في مكان مادي آمن ومغلق (مثل خزنة حديدية أو صندوق أمانات)، ولا تشاركها رقمياً عبر البريد أو السحابة.
        </div>

        <div class=""section-title"">معلومات الخزنة والنظام</div>
        <table class=""info-table"">
            <tr>
                <td class=""info-label"">تاريخ ووقت التوليد</td>
                <td dir=""ltr"" style=""text-align: right;"">{dateStr}</td>
            </tr>
            <tr>
                <td class=""info-label"">الجهاز والمستخدم</td>
                <td dir=""ltr"" style=""text-align: right;"">{machineName} / {userName}</td>
            </tr>
            <tr>
                <td class=""info-label"">مسار الخزنة المشفرة</td>
                <td dir=""ltr"" style=""text-align: right; word-break: break-all; font-family: monospace;"">{vaultLocation}</td>
            </tr>
            <tr>
                <td class=""info-label"">معايير التشفير المطبقة</td>
                <td dir=""ltr"" style=""text-align: right;"">Argon2id (64MB/4T) + AES-256-GCM (Hardware-Accelerated)</td>
            </tr>
        </table>

        <div class=""section-title"">كلمة المرور الرئيسية (Master Password)</div>
        <p style=""font-size: 13px; color: #475569;"">اكتب كلمة المرور الرئيسية يدويًا بالقلم في المربع أدناه بعد الطباعة مباشرة:</p>
        <div class=""field-box"">
            &nbsp;
        </div>

        <div class=""section-title"">تلميح كلمة المرور / ملاحظات الطوارئ الشخصية</div>
        <div class=""field-box"" style=""min-height: 80px;"">
            &nbsp;
        </div>

        <div class=""section-title"">خطوات الاستعادة عند الطوارئ</div>
        <ol style=""font-size: 13px; line-height: 1.8; color: #334155; padding-right: 20px;"">
            <li>قم بتثبيت تطبيق <strong>Insight KeyHaven</strong> على نظام Windows جديد.</li>
            <li>انسخ ملفات الخزنة أو ملف النسخة الاحتياطية <code>.ikhvault</code>.</li>
            <li>افتح مركز النسخ الاحتياطي واختر ""استعادة من نسخة احتياطية"" أو ضع ملف <code>vault.db</code> في مسار التطبيق.</li>
            <li>أدخل كلمة المرور الرئيسية المدونة أعلاه لفك تشفير الخزنة واستعادة كافة أسرارك وحساباتك ومستنداتك فورًا.</li>
        </ol>

        <div class=""footer"">
            تم التوليد محلياً بالكامل عبر محرك Insight KeyHaven v0.6 • لا يتم إرسال أي بايت عبر الإنترنت إطلاقاً.
        </div>
    </div>
</body>
</html>";

        await File.WriteAllTextAsync(destinationPath, html, Encoding.UTF8);
        return destinationPath;
    }
}
