// Everything about this app. For another app: copy index.html and page/, rewrite this file, and change the
// title, description, link preview (og:, canonical) and GitHub link in index.html and en/index.html, and take new preview
// pictures with page/card.html (page/share-ar.jpg, page/share-en.jpg).
// Every text is [Arabic, English]. {lang} in a picture path becomes ar or en.
window.APP = {
  name: "RestAura",
  repo: "Sattout-Flix/Flix-RestAura",
  setup: "Flix-RestAura-Setup.exe",
  version: "1.1.8",                       // shown until GitHub answers with the newest one
  accent: "#FF7A00",
  headline: ["ستعمل فورمات؟ احفظ جهازك أولًا", "Formatting your PC? Save your setup first"],
  early: ["مهم: شغّله قبل الفورمات", "Important: run it before you format"],
  trust: ["مجاني ومفتوح المصدر · بلا حساب ولا إعلانات", "Free and open source · No account, no ads"],
  warn: ["قد يظهر تحذير SmartScreen لأن الملف غير موقّع. اقرأ السبب", "SmartScreen may warn you because the setup is unsigned. See why"],
  closing: ["قبل الفورمات القادم، جهّز نسختك", "Before your next format, make your backup"],
  needs: ["ويندوز 10 و11 (64 بت) · حوالي 1 ميغابايت", "Windows 10 and 11 (64-bit) · about 1 MB"],
  tagline: ["جهازك كما كان بعد الفورمات", "Your computer as it was, after a format"],
  intro: [
    "يجد RestAura ما على جهازك ويحفظ ما تختاره على فلاشة أو قرص آخر، وبعد الفورمات يساعدك على إرجاعه.",
    "RestAura finds what is on your computer and saves what you choose to a USB stick or another drive. After the format it helps you bring it back."
  ],
  shot: "readme/{lang}/programs.png",
  facts: [                                // [number, title, one line, chips: [[Arabic, English], color]]
    ["11", ["قسمًا في نسخة واحدة", "sections in one backup"], ["لكل قسم مفتاح، فتختار ما تريد حفظه.", "Everything has its own switch."], [
      [["البرامج", "Programs"], "#4DA3FF"], [["الألعاب", "Games"], "#B57BFF"], [["التعريفات", "Drivers"], "#3DDC84"],
      [["إعدادات ويندوز", "Windows settings"], "#38D5E8"], [["إعدادات البرامج", "Program settings"], "#FF9F45"], [["حفظ الألعاب", "Game saves"], "#FF5C8A"],
      [["ملفاتي", "My files"], "#FFC83D"], [["الواي فاي", "Wi-Fi"], "#5EE6C5"], [["المتصفح", "Browser"], "#7C9CFF"],
      [["أشياء أخرى", "Other things"], "#C7CEDB"], [["تذكير بحساباتك", "Account reminders"], "#FF8A73"]]],
    ["8", ["متصفحات", "browsers"], ["المفضلة والإعدادات والأذونات باختيارك.", "Bookmarks, settings and permissions, by choice."],
      ["Chrome", "Edge", "Brave", "Firefox", "Opera", "Opera GX", "Vivaldi", "Chromium"].map(function (n) { return [[n, n]]; })],
    ["ع En", ["بالعربية والإنجليزية", "Arabic and English"], ["بالغامق والفاتح.", "In dark and in light."], []],
    ["0", ["إعلانات، ولا حاجة لحساب", "ads, and no account needed"], ["لا يُجمع عنك شيء، ونسختك تبقى حيث تضعها.", "Nothing about you is collected; your backup stays where you put it."], []]
  ],
  factsTitle: ["باختصار", "At a glance"],
  flow: {
    title: ["ثلاث خطوات", "Three steps"],
    steps: [
      [["قبل الفورمات", "Before the format"], ["حدد ما تريد واضغط «ابدأ النسخ». ينسخه إلى فلاشة أو قرص آخر ثم يفحص كل ملف.", "Tick what you want and press Make the backup. It copies to a USB stick or another drive, then checks every file."]],
      [["الفورمات", "The format"], ["ثبّت ويندوز كالعادة. نسختك تنتظر على القرص الآخر.", "Install Windows as usual. Your backup waits on the other drive."]],
      [["بعد الفورمات", "After the format"], ["اضغط «بعد الفورمات» واختر النسخة. البرامج «التلقائية» تُثبَّت وحدها، واليدوية تجد لها زر بحث أو ملف التثبيت الذي حفظته.", "Press After the format and choose the backup. Automatic programs install by themselves; for manual ones you get a search button or the installer you saved."]]
    ]
  },
  tour: {
    title: ["جولة في البرنامج", "A look inside"],
    items: [
      [["البرامج", "Programs"], ["اسم كل برنامج ونسخته وحجمه، ومعه ملف تثبيته إن أردت.", "Each program with its version and size, and its installer if you want."], "readme/{lang}/programs.png"],
      [["الإرجاع", "Restore"], ["البرامج «التلقائية» تنزل وتُثبَّت وحدها، وما يفشل يُعاد بضغطة.", "Automatic programs download and install by themselves; what fails can be retried."], "readme/{lang}/restore.png"],
      [["المتصفحات", "Browsers"], ["المفضلة والإعدادات وأذونات المواقع والإضافات، من كل متصفح على حدة.", "Bookmarks, settings, site permissions and extensions, browser by browser."], "readme/{lang}/browser.png"],
      [["حذف من الجذور", "Remove completely"], ["يشغّل برنامج الإزالة ثم يعرض البقايا، ولا يمسح إلا ما تحدده.", "Runs the uninstaller, then shows the leftovers and deletes only what stays ticked."], "readme/{lang}/leftovers.png"],
      [["التنظيف", "Cleaning"], ["يعرض ما يمكن مسحه وحجمه قبل أن يمسح شيئًا.", "Shows what can go, and how big it is, before anything is deleted."], "readme/{lang}/clean.png"],
      [["الأدوات", "Tools"], ["قائمة تحقق، وأكبر الملفات والمكررة، وتجهيز فلاشة الفورمات، وغيرها.", "A checklist, largest and duplicate files, a USB stick for the format and more."], "readme/{lang}/tools.png"]
    ]
  },
  cards: {
    title: ["وأيضًا", "Also in the box"],
    items: [
      [["فحص الحماية", "Protection scan"], ["فحص سريع وكامل ولمجلد عبر Microsoft Defender، ومراجعة ما يبدأ مع ويندوز.", "Quick, full and folder scans with Microsoft Defender, and a review of what starts with Windows."]],
      [["تنظيف الرام", "Clean the RAM"], ["زر واحد يحرر الذاكرة التي تمسكها البرامج.", "One button frees the memory programs are holding."]],
      [["نسخة مقفلة", "Locked backup"], ["شفّر النسخة بكلمة سر من اختيارك.", "Encrypt the backup with a password of your own."]],
      [["تحديث بضغطة", "One-press updates"], ["يتأكد من الملف، ويرجع للنسخة القديمة إذا لم تعمل الجديدة.", "Checks the file, and goes back to the old version if the new one doesn't start."]]
    ]
  },
  honest: {
    title: ["قبل أن تعتمد عليه", "Before you rely on it"],
    items: [
      ["لم تُجرَّب بعد دورة كاملة فيها فورمات حقيقي. احتفظ بنسخة ثانية مما لا تستطيع خسارته.", "A whole round with a real format in the middle has not been tried yet. Keep a second copy of what you can't lose."],
      ["كلمات سر المتصفح وتسجيلات الدخول لا تُحفظ. شغّل المزامنة في متصفحك.", "Browser passwords and sign-ins are not saved. Switch on your browser's sync."],
      ["النسخة بدون كلمة سر تحفظ كلمات سر الواي فاي كنص مقروء. اقفلها أو احفظها في مكان آمن.", "A backup without a password holds your Wi-Fi passwords as plain text. Lock it, or keep it somewhere safe."],
      ["ملف التثبيت غير موقّع بشهادة مدفوعة. إذا ظهر SmartScreen اضغط More info ثم Run anyway.", "The setup is not signed with a paid certificate. If SmartScreen appears: More info, then Run anyway."]
    ]
  },
  faq: {
    title: ["أسئلة", "Questions"],
    items: [
      [["هل أحتاجه قبل الفورمات أم بعده فقط؟", "Before the format, or only after?"], ["قبله. بعد الفورمات لا يبقى شيء ليجده. وبدون نسخة يبقى مفيدًا للحذف والتنظيف.", "Before. After a format there is nothing left to find. Without a backup it can still remove and clean."]],
      [["أين أضع النسخة؟", "Where should the backup go?"], ["على فلاشة أو قرص آخر، وليس على القرص الذي ستمسحه.", "On a USB stick or another drive, never the one you are about to erase."]],
      [["هل تعود ألعابي بكل ما فيها؟", "Do my games come back with everything?"], ["تعود القائمة ويعيد Steam أو Epic تنزيل الألعاب، وتعود ملفات الحفظ من الأماكن المعروفة.", "The list comes back, Steam or Epic downloads the games again, and saves come back from the known places."]],
      [["هل الملف مبني فعلًا من هذا الكود؟", "Is it really this code?"], ["كل إصدار يُبنى على GitHub من الكود المنشور، ومعه SHA256SUMS.txt وسجل موقّع لعملية البناء.", "Every release is built on GitHub from the published code, with SHA256SUMS.txt and a signed build record."]]
    ]
  }
};
