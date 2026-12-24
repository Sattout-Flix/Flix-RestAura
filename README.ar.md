[English](README.md) · **العربية**

<div dir="rtl">

<p align="center"><img src="docs/readme/ar/home.png" alt="الصفحة الأولى في RestAura" width="860"></p>

<h1 align="center">RestAura</h1>
<p align="center"><b>جهازك كما كان بعد الفورمات.</b><br>قبل الفورمات يعرض ما على جهازك ويحفظه، وبعده يعيد ما تختاره. وبينهما يحذف البرامج من جذورها وينظّف الجهاز.</p>

<div align="center">

[![Version](https://img.shields.io/github/v/release/Sattout-Flix/Flix-RestAura?style=for-the-badge&label=Version&color=ff7a00&labelColor=11141c)](https://github.com/Sattout-Flix/Flix-RestAura/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/Sattout-Flix/Flix-RestAura/total?style=for-the-badge&label=Downloads&color=ff7a00&labelColor=11141c)](https://github.com/Sattout-Flix/Flix-RestAura/releases)
![Windows](https://img.shields.io/badge/Windows-10%20%7C%2011-ff7a00?style=for-the-badge&labelColor=11141c)
[![License](https://img.shields.io/badge/License-GPL--3.0-ff7a00?style=for-the-badge&labelColor=11141c)](LICENSE)

### [⬇ نزّل Flix-RestAura-Setup.exe](https://github.com/Sattout-Flix/Flix-RestAura/releases/latest/download/Flix-RestAura-Setup.exe)

</div>

> **مهم:** نزّل RestAura من صفحة [الإصدارات](https://github.com/Sattout-Flix/Flix-RestAura/releases) هنا فقط. ملف التثبيت غير موقّع بشهادة مدفوعة، فقد يقول SmartScreen إنه لا يعرفه: اضغط *More info* ثم *Run anyway*. كل إصدار يُبنى على GitHub من الكود نفسه الذي أمامك، و[يمكنك التأكد بنفسك](#هل-هو-فعلا-من-هذا-الكود).

> **تنبيه:** لم تُجرَّب بعد دورة كاملة فيها فورمات حقيقي. احتفظ بنسخة ثانية مما لا تستطيع خسارته، وافتح النسخة على جهاز آخر قبل الفورمات.

## ماذا يفعل

### قبل الفورمات

يجد برامجك وألعابك وتعريفاتك وإعدادات ويندوز والبرامج وملفات حفظ الألعاب وشبكات الواي فاي والمتصفحات ومجلداتك. لكل منها زر وحجمه والقرص الموجود عليه. تُفحص النسخة بعد حفظها، ويمكن قفلها بكلمة سر.

<p align="center"><img src="docs/readme/ar/programs.png" alt="قائمة البرامج" width="860"></p>

### بعده

افتح RestAura من النسخة وحدد ما تريد إعادته. البرامج التي يعرفها مدير حزم ويندوز تنزل وتُثبَّت وحدها، والباقي تجد له رابطًا أو ملف التثبيت الذي حفظته.

### المتصفحات

المفضلة والإعدادات وأذونات المواقع والإضافات من Brave وChrome وEdge وVivaldi وOpera وFirefox، وكل واحدة منها باختيارك. كلمات السر وتسجيلات الدخول لا تُحفظ. والصفحة الرئيسية ومحرك البحث في Chrome وما يشبهه يحميهما المتصفح فلا يمكن نقلهما.

<p align="center"><img src="docs/readme/ar/browser.png" alt="اختيار ما يُحفظ من كل متصفح" width="860"></p>

### حذف من الجذور

سلة المهملات بجانب البرنامج تشغّل برنامج إزالته الأصلي، ثم تعرض ما تركه من مجلدات ومفاتيح ريجستري واختصارات لتختار ما يُمسح. و*بقايا برامج وألعاب محذوفة سابقًا* تبحث عما تركته الأشياء القديمة. تنتقل المجلدات إلى سلة المحذوفات، وتُحفظ نسخة من المفاتيح.

### التنظيف

الملفات المؤقتة وتقارير الأعطال وتحديثات ويندوز القديمة وكاش المتصفحات والبرامج. يفحص أولًا ويعرض حجم كل نوع، ولا يُمسح شيء قبل أن تختار.

<p align="center"><img src="docs/readme/ar/clean.png" alt="صفحة التنظيف" width="860"></p>

## التثبيت

1. نزّل [Flix-RestAura-Setup.exe](https://github.com/Sattout-Flix/Flix-RestAura/releases/latest/download/Flix-RestAura-Setup.exe) وافتحه.
2. اختر المجلد والاختصارات ثم اضغط *تثبيت*.

تحتاج إلى ويندوز 10 أو 11 (64 بت) وصلاحيات المسؤول. RestAura بالعربية والإنجليزية.

## التحديثات

عند وجود نسخة جديدة يظهر شريط أعلى النافذة ويمتلئ أثناء التنزيل. لا ينزل شيء قبل أن تضغط.

<p align="center"><img src="docs/readme/ar/update.png" alt="شريط التحديث أعلى النافذة" width="860"></p>

- **إعداداتك لا تُمس.** مكانها `%LOCALAPPDATA%\RestAura` بعيدًا عن البرنامج، وتُحفظ نسخة منها في `backup` قبل كل تحديث (آخر خمس).
- **لا يُستخدم إلا ملف كامل.** يجب أن يطابق حجمه وSHA-256 ما هو مكتوب في الإصدار.
- **يوجد طريق للعودة.** إذا لم تعمل النسخة الجديدة خلال دقيقة، تعود القديمة مع إعداداتك وتخبرك بذلك.

يمكنك إيقاف البحث عن التحديثات من الإعدادات.

## الخصوصية

لا حساب ولا إعلانات ولا يُجمع عنك شيء. النسخ الاحتياطية تبقى حيث تضعها. النسخة بدون كلمة سر فيها كلمات سر الواي فاي مكشوفة، فاقفلها. يتصل RestAura بالإنترنت للنسخ الجديدة (github.com) ولما تطلب تثبيته أو فتحه: مدير حزم ويندوز وSteam وEpic وصفحات البرامج نفسها، وبحث Bing عن البرامج التي لا رابط لها.

## هل هو فعلا من هذا الكود؟

مع كل إصدار ملف `SHA256SUMS.txt` وسجل موقّع لعملية البناء على GitHub. باستخدام [GitHub CLI](https://cli.github.com):

```
gh attestation verify Flix-RestAura-Setup.exe -R Sattout-Flix/Flix-RestAura
```

## ابنه بنفسك

يكفي المترجم الموجود مع ويندوز، ولهذا الكود C# 5.

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
powershell -ExecutionPolicy Bypass -File .github\test.ps1
```

شرح المجلدات في [الصفحة الإنجليزية](README.md#build-it-yourself)، ودليل المطوّر في [HANDOFF.md](HANDOFF.md).

## شكر

| لمن | على ماذا |
|---|---|
| [Omnibus-Type](https://github.com/Omnibus-Type/Archivo) | خط Archivo ‏(OFL-1.1) |
| [Flix Desk](https://github.com/Sattout-Flix/Flix-Desk) | الشكل والتثبيت والتحديثات |
| Revo Uninstaller وCCleaner | فكرة الحذف مع البقايا وفكرة التنظيف. لا يوجد هنا شيء من كودهما أو صورهما |

## الرخصة

[GPL-3.0](LICENSE). لا علاقة لـ RestAura بمايكروسوفت أو Valve أو Epic أو أي شركة مذكورة هنا.

</div>
