# مود ArabicSupport | دعم اللغة العربية للعبة RimWorld

<a id="languages"></a>

<p align="center">
  🇮🇶 <a href="#arabic">العربية</a> |
  🇬🇧 <a href="#english">English</a>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Language-Arabic-orange?style=flat-square" alt="Arabic">
  <img src="https://img.shields.io/badge/Game-RimWorld-blue?style=flat-square" alt="RimWorld">
  <img src="https://img.shields.io/badge/RimWorld-1.5%20%7C%201.6%20%7C%201.7-green?style=flat-square" alt="RimWorld 1.5, 1.6, 1.7">
  <img src="https://img.shields.io/badge/License-MIT-lightgrey?style=flat-square" alt="MIT License">
</p>

<a id="arabic"></a>

**التعريب:** [مستودع التعريب](https://github.com/MushussuBabylon/RimWorld-ar) | [Nexus Mods](https://www.nexusmods.com/rimworld/mods/757)  
**التنزيل:** [تنزيل أحدث إصدار](https://github.com/MushussuBabylon/RimWorld-ar/releases/tag/latest-release)

مود **ArabicSupport** هو ما يجعل اللغة العربية تعمل بشكل سليم في لعبة **RimWorld**. فاللعبة لا تعرض النصوص العربية وحدها كما ينبغي: يختل ترتيب الأسطر، وتضيع مواضع الحركات، ولا يمكن الكتابة بالعربية. يعالج المود هذه المشكلات، ويأتي مع خطوط عربية جاهزة، ويعمل مع التعريب ليظهر كل شيء داخل اللعبة بشكل صحيح.

---

## ماذا يفعل المود؟

- **التفاف صحيح للأسطر:** يقيس المود عرض النص الفعلي، فتنكسر الأسطر العربية بالترتيب الصحيح. ويبقى الاسم الإنجليزي (مثل اسم أحد المستعمرين) داخل الجملة العربية على سطر واحد.
- **الحركات في مكانها:** الفتحة والتنوين والشدة وغيرها تظهر فوق حروفها.
- **حروف أكثر:** حرف ڤ وألف الوصل ٱ وحروف الأردية والسندية والبشتو والأويغورية والقازاقية التي تحملها الخطوط أصبحت تتصل كبقية الحروف بدل أن تقف منفردة. وتطابق مربعات البحث الأرقام العربية المشرقية (٥) مع الأرقام الغربية (5)، ولم تعد علامات الاتجاه غير المرئية المنسوخة مع اسم تظهر كمربعات.
- **نص عربي من أي مصدر:** إن وصل النص إلى اللعبة بحروف عربية عادية غير مشكّلة، يربطها المود ويرتبها وفق خوارزمية يونيكود للاتجاهين قبل تقسيمها إلى أسطر، فتظهر صحيحة سواء جاءت من ملف ترجمة أو من مود آخر.
- **أسماء وعبارات مولَّدة بالترتيب الصحيح في ترجمة خام:** تضع اللعبة أجزاء القاعدة بجانب بعضها كنصوص جاهزة. في الترجمة المبنية تُكتب قاعدة مثل `[keyDeity] [creed]` بترتيب الرسم. أما في ترجمة خام غير مشكّلة فيكتب المود هذه القواعد بترتيب القراءة عند تحميل اللعبة لها، فيظهر اسم العقيدة «مذهب زوتيني» لا «زوتيني مذهب». لا يفعل شيئا مع ترجمة مبنية. أوقفه من الإعدادات إن كانت قواعد ترجمتك الخام مكتوبة أصلا بترتيب القراءة.
- **الكتابة بالعربية:** اكتب بالعربية في أسماء المستعمرين والحيوانات ومربعات البحث ونوافذ إعادة التسمية. تُربط الحروف وتُرتب أثناء الكتابة، وتعثر مربعات البحث على الكلمات العربية.
- **خطوط عربية جاهزة:** عشرة خطوط عريضة، والخط الافتراضي هو **Cairo Bold**. يمكنك تغييره من إعدادات المود أو إضافة خطوط أخرى.
- **لا تنقطع النقاط والذيول:** لكل خط ارتفاع سطر مضبوط، حتى لا تُقص نقطتا الياء ولا ذيول الراء والواو والقاف.
- **إعدادات بسيطة:** نافذة إعدادات بتبويبات ومعاينة مباشرة، وكل تغيير يظهر أثره فورا.
- **أداء جيد:** يعتمد على Harmony، ويحفظ النصوص التي سبقت معالجتها مؤقتا لتبقى كلفة المعالجة منخفضة.

---

## المتطلبات

- RimWorld **1.5** أو **1.6** أو **1.7** (يختار المود الملفات المناسبة لإصدارك تلقائيا).
- مود **Harmony**.
- التعريب العربي مفعّلا من إعدادات اللغة.

---

## طريقة التثبيت

1. حمّل [أحدث إصدار](https://github.com/MushussuBabylon/RimWorld-ar/releases/tag/latest-release).
2. فك ضغط `ArabicSupport.zip` مباشرة داخل مجلد اللعبة الرئيسي `RimWorld`.
3. فعّل مود `ArabicSupport` من قائمة المودات داخل اللعبة (يتطلب مود `Harmony`). ويمكنك أيضا تفعيل `Arabic Auto Translation` لترجمة المودات الأخرى.
4. اختر اللغة العربية من قائمة اختيار اللغة داخل اللعبة.

### مسارات التثبيت الافتراضية

**Steam:**
`C:\Program Files (x86)\Steam\steamapps\common\RimWorld`

**GOG:**
`C:\GOG Games\RimWorld`

---

## الإعدادات

من *Options ← Mod settings ← Arabic Support*. تعمل الإعدادات الافتراضية جيدا لمعظم اللاعبين، ولا تحتاج إلى تغيير شيء إلا إذا أردت.

يظهر أعلى النافذة، فوق التبويبات، زر **استخدام خط اللعبة (إعادة تعيين)** وخيار **محاذاة النص العربي إلى اليمين**. أما باقي الإعدادات فموزعة على ثلاثة تبويبات:

| التبويب | ما يمكنك تغييره |
|---|---|
| الخط والحجم | اختيار الخط، ووضع الحركات على حروفها، وحجم الخط وموضعه العمودي |
| الأسطر وعلامات الترقيم | التفاف الأسطر، وإبقاء الكلمات الإنجليزية معا، وقص الكلمات الطويلة، ومساحة النقاط والذيول، والشرطات والنقطتان والأقواس التي تضيفها اللعبة |
| الكتابة والمعاينة والأدوات | تشغيل الكتابة بالعربية (مع مربع لتجربتها)، وكتابة قواعد التسمية في ترجمة خام بترتيب القراءة (يسري بعد إعادة التشغيل)، ومعاينة الخط والتفاف النص قبل إغلاق النافذة، ومسح ذاكرة النصوص المؤقتة إذا بقي نص ما يبدو خاطئا |

---

## الخطوط

الخط الافتراضي هو **Cairo Bold**. ويأتي مع المود تسعة خطوط عريضة أخرى يمكن اختيارها من إعدادات المود: Almarai وEl Messiri وIBM Plex Sans Arabic وMada وNoto Kufi Arabic وNoto Sans Arabic وRubik وTajawal وVazirmatn.

لإضافة خط آخر من [مكتبة الخطوط](#font-library) (73 نمطا إضافيا):

1. افتح مجلد [FontLibrary](FontLibrary) ونزّل ملف الخط (`.fontbundle`) الذي تريده. (في RimWorld 1.7 تعمل أيضا ملفات `.ttf` و`.otf` الخاصة بك.)
2. الصقه داخل مجلد `Fonts` الموجود في مجلد المود.
3. شغّل اللعبة واختر الخط من إعدادات المود.

---

## التوافق والإبلاغ عن المشكلات

- إذا واجهت مشكلة، جرّب تحميل هذا المود **بعد** مودات الواجهة أو الترجمة الأخرى.
- إذا استمرت المشكلة، افتح بلاغا (Issue) مع إرفاق: إصدار اللعبة، ولقطة شاشة، وقائمة المودات التي تستخدمها.

---

## الشيفرة المصدرية

شيفرة المود في مجلد `Source`، مقسمة حسب الوظيفة. (انظر أيضا [شيفرة التعريب](#translation-code-for-rimworld-devs).)

```
Source/               المود نفسه (يبني ملف DLL)
  TextInput/          وصل الحروف وترتيب الاتجاهين والكتابة
  Translation/        معالجة نصوص التعريب
  Core/               التفاف الأسطر والمتغيرات وترتيب الكلمات
  Caching/            التخزين المؤقت للنصوص
  Patches/            تصحيحات Harmony على شاشات اللعبة
  Fonts/              تحميل الخطوط والحركات (1.5 و1.6)
  1.7/                كل ما يخص RimWorld 1.7 وحده
  Settings/           نافذة الإعدادات
  Utils/              أدوات مساعدة صغيرة
Tests/                اختبارات محرك النصوص
Tools/                أدوات الخطوط بلغة Python وملف fonts.json
  TranslationBuilder/ أداة بناء التعريب من سطر الأوامر
FontSources/          ملفات الخطوط المصدرية
FontLibrary/          خطوط اختيارية جاهزة
```

الأوامر (من المجلد الرئيسي):

```
dotnet build Source -c Release        # RimWorld 1.5 / 1.6  ->  1.6/Assemblies
dotnet build Source -c Release17      # RimWorld 1.7        ->  1.7/Assemblies
dotnet run --project Tests            # اختبارات محرك النصوص
python Tools/fonts.py check           # فحص الخطوط والإعدادات والمراجع
```

---

## الشكر والترخيص

- **المؤلف:** Mushussu Babylon
- **شكر وتقدير:** لمكتبة Harmony ولمجتمع مطوري مودات RimWorld.
- **الخطوط:** من Google Fonts، بموجب رخصة SIL Open Font License (انظر ملف [LICENSE](LICENSE)).
- **المود:** بموجب [رخصة MIT](LICENSE)، يمكنك استخدامه وتعديله وتوزيعه بحرية مع ذكر المصدر.

---

**صُمّم هذا المود للاعبي RimWorld الناطقين بالعربية.**

<p align="center"><a href="#languages">⬆ العودة إلى اختيار اللغة</a></p>

---

<a id="english"></a>

# 🇬🇧 ArabicSupport: Arabic support for RimWorld

**Translation:** [Translation repository](https://github.com/MushussuBabylon/RimWorld-ar) | [Nexus Mods](https://www.nexusmods.com/rimworld/mods/757)  
**Download:** [Download Latest Release](https://github.com/MushussuBabylon/RimWorld-ar/releases/tag/latest-release)

**ArabicSupport** is what makes Arabic work properly in **RimWorld**. The game does not display Arabic correctly on its own: lines break in the wrong order, harakat lose their place, and you cannot type Arabic. This mod fixes those problems, comes with ready-made Arabic fonts, and works together with the Arabic translation so everything in the game looks right.

---

## What does it do?

- **Correct line wrapping:** the mod measures the real width of the text, so Arabic lines break in the right order. An English name inside an Arabic sentence (such as a colonist's name) stays on one line.
- **More Arabic-script letters:** veh (ڤ, for "v"), alef wasla (ٱ) and the Urdu, Sindhi, Pashto, Uyghur and Kazakh letters the fonts carry now join like the rest of the alphabet, instead of standing alone. Search boxes also match Arabic-Indic digits (٥) against Western ones (5), and invisible direction marks copied in with a name no longer draw as boxes.
- **Arabic from any source:** text that reaches the game as plain Arabic letters is joined and ordered by the Unicode bidirectional algorithm before it is wrapped, so it reads correctly whether it came from a translation file or another mod.
- **Harakat in the right place:** fatha, tanween, shadda and the rest sit on top of their letters.
- **Generated names in the right order for a raw translation:** the game joins the pieces of a rule as finished strings. A built translation writes a rule such as `[keyDeity] [creed]` in drawn order, and a label such as `{0} {1}` the same way. For a raw translation that is not shaped yet, the mod writes such rules and strings in reading order when the game loads them, so an ideology is called "مذهب زوتيني" and not "زوتيني مذهب", and a stuffed item is "سكين بلاستيلي" and not "بلاستيلي سكين". It does nothing for a built translation. Turn it off in the settings if the rules of your raw translation are already written in reading order.
- **Typed names next to plain words:** a name typed into the game is stored joined, and the text around it in a raw translation is plain Arabic ("name, title" in the colonist header). The mod reads the Keyed strings of the language once to learn whether the translation is raw; for a raw one, every line that mixes a joined name with a plain word is read in reading order, whatever the lengths of the two are.
- **Values after a Latin label:** in an Arabic line, a number after a Latin word and a colon ("- تاجر x2: +5") is drawn as a unit of its own, so the line reads from the right: the Arabic text, "x2", ":", "+5". The Unicode rules alone would join the number to "x2" and show "x2: +5" in one block. Translation text is not affected; none of the strings of the Arabic translation has this shape.
- **Typing in Arabic:** type Arabic in colonist and animal names, search boxes and rename windows. Letters are joined and ordered as you type, and search boxes find Arabic words. Arabic that the game puts into a box by itself, such as a random world seed taken from a word list or a generated story, is joined and ordered the same way; the game keeps its own text unless you edit the box. In RimWorld 1.7, Arabic that reaches the engine without passing through the mod (a loading message, for example) is shaped and ordered at the last moment.
- **Ready-made Arabic fonts:** ten bold fonts, with **Cairo Bold** as the default. Change it in the mod settings, or add more fonts.
- **No cut-off dots or tails:** every font has its own line height, so the dots of the yeh and the tails of reh, waw and qaf are not clipped.
- **Simple settings:** a tabbed settings window with a live preview. Every change shows at once.
- **Efficient:** built on Harmony, and processed text is cached so the cost of Arabic handling stays low.

---

## Requirements

- RimWorld **1.5**, **1.6** or **1.7** (the mod picks the right files for your version automatically).
- The **Harmony** mod.
- The Arabic translation turned on in the language settings.

---

## Installation

1. Download the [latest release](https://github.com/MushussuBabylon/RimWorld-ar/releases/tag/latest-release).
2. Extract `ArabicSupport.zip` directly into your main `RimWorld` game directory.
3. Enable `ArabicSupport` from the in-game Mods menu (requires `Harmony`). You can also enable `Arabic Auto Translation` to translate other mods.
4. Select Arabic from the in-game language selection menu.

### Default installation paths

**Steam:**
`C:\Program Files (x86)\Steam\steamapps\common\RimWorld`

**GOG:**
`C:\GOG Games\RimWorld`

---

## Settings

Open *Options → Mod settings → Arabic Support*. The defaults work well for most players, so you only need to change something if you want to.

Above the tabs there is a **Use the game font (reset)** button and a **Right-align Arabic text** option. Everything else is on three tabs:

| Tab | What you can change |
|---|---|
| Font and size | Pick the font, place harakat on their letters, and set the font size and vertical position |
| Lines and punctuation | Line wrapping, keeping English words together, cutting very long words, room for dots and tails, and the dashes, colons and brackets the game adds |
| Typing, preview and tools | Turn Arabic typing on (with a box to try it), write the rules and strings of a raw translation in reading order (takes effect after a restart), see the font and the text wrapping before you close the window, and clear the text cache if some text still looks wrong |

---

## Fonts

The default font is **Cairo Bold**. Nine more bold fonts come with the mod and can be picked in the mod settings: Almarai, El Messiri, IBM Plex Sans Arabic, Mada, Noto Kufi Arabic, Noto Sans Arabic, Rubik, Tajawal and Vazirmatn.

To add another font from the [font library](#font-library) (73 extra styles):

1. Open the [FontLibrary](FontLibrary) folder and download the font file (`.fontbundle`) you want. (On RimWorld 1.7, your own `.ttf` and `.otf` files work too.)
2. Paste it into the `Fonts` folder inside the mod folder.
3. Start the game and pick the font in the mod settings.

---

## Compatibility and bug reports

- If you run into problems, try loading this mod **after** other UI or translation mods.
- If the problem continues, open an Issue and include: your game version, a screenshot, and your mod list.

---

## Source code

The mod's code is in `Source`, split by role. (See also [translation code](#translation-code-for-rimworld-devs).)

```
Source/               the mod itself (builds the DLL)
  TextInput/          shaping, bidirectional order, typing
  Translation/        processing of translation strings
  Core/               line wrapping, placeholders, word order
  Caching/            text caches
  Patches/            Harmony hooks into the game's screens
  Fonts/              font loading and vowel marks (1.5 / 1.6)
  1.7/                everything only RimWorld 1.7 needs
  Settings/           settings window
  Utils/              small helpers
Tests/                tests of the text engine
Tools/                Python font tools and fonts.json
  TranslationBuilder/ command-line translation builder
FontSources/          source fonts
FontLibrary/          ready-built optional fonts
```

Commands (from the repository root):

```
dotnet build Source -c Release        # RimWorld 1.5 / 1.6  ->  1.6/Assemblies
dotnet build Source -c Release17      # RimWorld 1.7        ->  1.7/Assemblies
dotnet run --project Tests            # text engine tests
python Tools/fonts.py check           # checks fonts, configuration and references
```

---

## Credits and license

- **Author:** Mushussu Babylon
- **Acknowledgements:** the Harmony library and the RimWorld modding community.
- **Fonts:** from Google Fonts, under the SIL Open Font License (see [LICENSE](LICENSE)).
- **Mod:** released under the [MIT License](LICENSE). You are free to use, modify and share it, with credit to the source.

---

**Made for Arabic-speaking RimWorld players.**

<p align="center"><a href="#languages">⬆ Back to language selection</a></p>

---

# For developers and extra fonts

## Font library

73 extra Arabic font styles (43 families), ready to use. They are **not** installed with the mod, so the mod stays small.
The mod itself includes ten bold fonts: Cairo Bold (the default), Almarai, El Messiri, IBM Plex Sans Arabic, Mada,
Noto Kufi Arabic, Noto Sans Arabic, Rubik, Tajawal and Vazirmatn.

### How to use a font from this library

1. Open the [FontLibrary](FontLibrary) folder and download the `.fontbundle` file you want.
2. Put it in the mod's `Fonts` folder, next to the ten that come with the mod:
   - Steam: `steamapps/workshop/content/294100/<mod id>/Fonts/`
   - Manual install: `RimWorld/Mods/ArabicSupport/Fonts/`
3. Start the game and pick it in Options > Mod settings > Arabic Support > Font.

Tip: copy only the fonts you want. Each one is small (40 to 240 KB), but the font menu gets long with all of them.

The same `.fontbundle` files work on RimWorld 1.5, 1.6 and 1.7. On 1.7 you can also use your own plain `.ttf` or `.otf` file.

Fonts with unusually tall or deep letters can be cut off at the top or bottom of a line. If that happens, use the size and
vertical-position sliders in the mod settings, or pick another font.

### Available fonts

#### UI / clean (good for menus and long text)

| Font | Files |
|---|---|
| Rubik | `Rubik-Medium.fontbundle` |
| Tajawal | `Tajawal-Medium.fontbundle` |
| Noto Sans Arabic | `NotoSansArabic-Medium.fontbundle`, `NotoSansArabic-SemiBold.fontbundle` |
| Almarai | `Almarai-Regular.fontbundle` |
| IBM Plex Sans Arabic | `IBMPlexSansArabic-Medium.fontbundle`, `IBMPlexSansArabic-SemiBold.fontbundle` |
| Noto Kufi Arabic | `NotoKufiArabic-Medium.fontbundle` |
| Readex Pro | `ReadexPro-Medium.fontbundle`, `ReadexPro-SemiBold.fontbundle` |
| Changa | `Changa-Medium.fontbundle`, `Changa-Bold.fontbundle` |
| Alexandria | `Alexandria-Medium.fontbundle`, `Alexandria-Bold.fontbundle` |
| Vazirmatn | `Vazirmatn-Medium.fontbundle` |
| El Messiri | `ElMessiri-Medium.fontbundle` |
| Fustat | `Fustat-Medium.fontbundle`, `Fustat-Bold.fontbundle` |
| Mada | `Mada-Medium.fontbundle` |
| Cairo Play | `CairoPlay-Medium.fontbundle`, `CairoPlay-Bold.fontbundle` |
| Zain | `Zain-Regular.fontbundle`, `Zain-Bold.fontbundle` |
| Kufam | `Kufam-Medium.fontbundle`, `Kufam-Bold.fontbundle` |
| Harmattan | `Harmattan-Medium.fontbundle`, `Harmattan-Bold.fontbundle` |
| Beiruti | `Beiruti-Medium.fontbundle`, `Beiruti-Bold.fontbundle` |
| Estedad | `Estedad-Medium.fontbundle`, `Estedad-Bold.fontbundle` |
| Alan Sans | `AlanSans-Medium.fontbundle`, `AlanSans-Bold.fontbundle` |
| Cairo | `Cairo-Regular.fontbundle`, `Cairo-Medium.fontbundle`, `Cairo-SemiBold.fontbundle`, `Cairo-ExtraBold.fontbundle`, `Cairo-Black.fontbundle` |

#### Traditional (Naskh, Ruqaa)

| Font | Files |
|---|---|
| Amiri | `Amiri-Regular.fontbundle`, `Amiri-Bold.fontbundle` |
| Noto Naskh Arabic | `NotoNaskhArabic-Medium.fontbundle`, `NotoNaskhArabic-Bold.fontbundle` |
| Lateef | `Lateef-Regular.fontbundle`, `Lateef-Bold.fontbundle` |
| Markazi Text | `MarkaziText-Medium.fontbundle`, `MarkaziText-Bold.fontbundle` |
| Aref Ruqaa | `ArefRuqaa-Regular.fontbundle`, `ArefRuqaa-Bold.fontbundle` |
| Scheherazade New | `ScheherazadeNew-Regular.fontbundle`, `ScheherazadeNew-Bold.fontbundle` |
| Mirza | `Mirza-Medium.fontbundle`, `Mirza-Bold.fontbundle` |
| Alyamama | `Alyamama-Medium.fontbundle`, `Alyamama-Bold.fontbundle` |
| Ruwudu | `Ruwudu-Regular.fontbundle`, `Ruwudu-Bold.fontbundle` |

#### Display / titles (stylised, best for big text)

| Font | Files |
|---|---|
| Lalezar | `Lalezar-Regular.fontbundle` |
| Reem Kufi | `ReemKufi-Medium.fontbundle`, `ReemKufi-Bold.fontbundle` |
| Lemonada | `Lemonada-Medium.fontbundle`, `Lemonada-SemiBold.fontbundle` |
| Rakkas | `Rakkas-Regular.fontbundle` |
| Baloo Bhaijaan 2 | `BalooBhaijaan2-Medium.fontbundle`, `BalooBhaijaan2-Bold.fontbundle` |
| Jomhuria | `Jomhuria-Regular.fontbundle` |
| Marhey | `Marhey-Medium.fontbundle`, `Marhey-Bold.fontbundle` |
| Katibeh | `Katibeh-Regular.fontbundle` |
| Handjet | `Handjet-Medium.fontbundle` |
| Reem Kufi Fun | `ReemKufiFun-Medium.fontbundle` |
| Blaka | `Blaka-Regular.fontbundle` |
| Badeen Display | `BadeenDisplay-Regular.fontbundle` |
| Playpen Sans Arabic | `PlaypenSansArabic-Medium.fontbundle` |

All fonts are from Google Fonts and under the SIL Open Font License 1.1 (see [LICENSE](LICENSE)).

---

## Translation code for RimWorld devs

The `Translation/` files (in `Source/` and `Tools/TranslationBuilder/`) are the C# counterpart of the build scripts of the
[RimWorld-ar](https://github.com/MushussuBabylon/RimWorld-ar) repository (`Scripts/process.ts`,
`Scripts/keywords.ts`, `Scripts/build.ts`). It exists so that a RimWorld dev who wants Arabic in a mod or a
translation can **copy a few C# files** instead of porting the TypeScript.

Nothing here touches Unity, Verse or Harmony. Everything is plain C#, written for `net472` (the mod's target) and later.

### Which problem does it solve?

The game draws text with Unity's legacy renderer, which does **no shaping and no bidi**. A string such as

```
{PAWN_gender ? ذهب : ذهبت} [PAWN_nameDef] إلى <b>المخيم</b> مع {0} من الأصدقاء.
```

has to become *shaped* (joined presentation forms) and *reordered* (right-to-left runs reversed) **while keeping**
`{0}`, `[PAWN_nameDef]`, `<b>..</b>`, `(*Name)..(/Name)`, `rule->` prefixes and `{KEY ? a : b}` switches
working, because the game expands or interprets them later. That is what `TranslationText.ProcessText` does,
exactly like `processText()` of RimWorld-ar.

### What to copy

Each file has its own namespace and `using` lines, so it can be copied on its own. `TranslationXml.cs`,
`TranslationFiles.cs` and `RuleKeywords.cs` are in `Tools/TranslationBuilder/`. The paths in the table below are inside `Source/`.

| You want | Copy these files (all namespaces can be renamed) |
|---|---|
| Shape + reorder a plain string (no placeholders) | `TextInput/BidiData.cs`, `TextInput/UnicodeBidi.cs`, `TextInput/ArabicShaper.cs` |
| The same, **template-aware** (placeholders, tags, rules, switches) | the three above + `Translation/TranslationText.cs`, `Translation/JsCompat.cs` |
| Whole XML / TXT translation files, WordInfo tables, name rules | the five above + `TranslationXml.cs`, `TranslationFiles.cs`, `RuleKeywords.cs` |

```csharp
using ArabicSupport.TextInput;
using ArabicSupport.Translation;

// 1. Plain text (what the game finally draws): shape, then reorder as one right-to-left paragraph.
string shaped = ArabicShaper.Shape("مرحبا بالعالم 123", out _);
string visual = UnicodeBidi.Reorder(shaped, 1);

// 2. A translation string with placeholders, tags and switches: use the template-aware version.
string text = TranslationText.ProcessText("{0} من [PAWN_nameDef] <b>مهم</b>");

// 3. A whole file (XML values are processed, the rest of the file is copied byte for byte).
string xml = TranslationXml.ProcessXml(File.ReadAllText(path));
```

Command-line build of a complete translation written in logical order:

```
dotnet run --project Tools/TranslationBuilder -- <input> <output>
```

`<input>` can be

* **a folder of packs**, laid out like RimWorld-ar: `Core/Keyed`, `Core/DefInjected`, `Royalty/...`. The rules of all
  packs are read first, then every pack is written to `<output>/<pack>`.
* **any other folder**: one language folder (`Keyed/`, `DefInjected/`, `Strings/`, ...) or only a `Strings` folder.
  Every `.xml` and `.txt` file under it is processed and written to `<output>` with the same layout.
* **one `.xml` or `.txt` file**, written to the file name or folder given as `<output>`.

Files without Arabic letters and every other kind of file are copied as they are. A `.txt` line that starts with `//`
is a comment in the game's word lists and stays as written. The tool prints how many xml and txt files it changed.

### The pipeline of `ProcessText`

Each step is a method named like its TypeScript twin:

1. split at line breaks; keep the `rule->` prefix of RulePack entries (`RulePrefixLength`)
2. shape the line (`ArabicShaper.Shape`)
3. protect placeholders: every `{0}`, `{KEY}`, `[rule]`, `<tag>`, `(*Name)`, `->`, switch block becomes **one marker
   character**, so the bidi algorithm sees one unit where the game will later put a name or number
   - a lone placeholder is a *left-to-right* unit (private-use char, bidi class L)
   - a switch block, and the placeholders of a run of placeholders, are *right-to-left* units (Thaana/Syriac
     letters, class AL): they expand into Arabic text that must be arranged like the words around them
4. reorder with the Unicode bidi algorithm (UAX #9), **paragraph direction forced to right-to-left**
   (`UnicodeBidi.VisualOrder(line, 1, out levels, BidiClass.L)`)
5. put the placeholders back
6. re-pair rich-text tags the reordering turned around (`FixInvertedTags`: `</b>x<b>` becomes `<b>x</b>`)

Rule files add four more features, also ported: the `r_logentry` / `damage_source` log rules
(`TranslationOptions.LogRules`), name generators made of Arabic keywords such as `[SylE][place_end]`
(`TranslationOptions.ArabicKeywords`, collected by `RuleKeywords.Collect`), punctuated phrase rules, and
`WordInfo` tables (`key; value`, processed field by field).

### Rules written in drawn order, for a mod that shapes at run time

The game joins the pieces of a rule as plain strings, so the order of the pieces in a rule depends on what the pieces
are. A translation built by `ProcessText` joins **finished visual text**: in `r_ideoName->[keyDeity] [creed]` the deity
ends up on the left and the creed on the right, which reads "creed deity" (`مذهب زوتيني`). `ProcessText` leaves such a
rule as it is, so the source writes it in drawn order. A mod that shapes and reorders **at run time** joins **plain
Arabic**: the same rule shows the deity on the right and reads "deity creed" (`زوتيني مذهب`). Nothing is wrong with
the reordering; the rule has to be `[creed] [keyDeity]` there.

```
dotnet run --project Tools/TranslationBuilder -- <input> <output> --reading-order-rules
```

writes a copy of the packs where every such rule is in reading order and nothing else is shaped or reordered
(`TranslationText.ToReadingOrderRule`, `TranslationXml.ToReadingOrderRules`). It rewrites a rule only when
`ProcessText` leaves it alone and its value is nothing but `[piece]` items separated by blanks. A value with its own
words or punctuation, pieces written against each other (`[Syl][End]`), and the rules of the log files are not
touched. The same rewrite applies to a Keyed string or other phrase that is nothing but spaced placeholders
(`{0} {1}` becomes `{1} {0}`, `TranslationText.ToReadingOrderPhrase`): a label such as `ThingMadeOfStuffLabel` is
drawn "stuff item" by a build and has to be written "item stuff" for plain Arabic. A switch block (`{0_label ? a : b}`)
is not a piece. Run it once on the drawn-order source: run on its own output it turns the rules and phrases around
again.

#### At run time

The mod does the same when the game loads a raw translation (`Patches/RulePackHook.cs`, `Core/RulePackOrder.cs`), so
the raw pack can be used as it is. It patches the methods of the game's `RulePack` that hand out its rules, and the
first time one runs it rewrites the pack's list of rule strings. Three decisions are made per pack:

* **raw or built.** A pack is raw when its rule values hold more Arabic base letters than joined presentation forms;
  a pack without any Arabic letter takes the answer of the packs seen before it. A built pack is never touched.
* **log pack or not.** The build knows a file that defines `r_logentry` or `damage_source`; the run-time hook sees one
  pack at a time, so a pack counts as a log pack when it has such a rule, or rules with conditions on `INITIATOR_` or
  `RECIPIENT_` (the packs the combat rules include), unless it defines `tale_noun`. The rules of a log pack are
  left alone.
* **which rules.** The same as `ToReadingOrderRule`.

On the 987 rule packs of the RimWorld-ar sources this gives the same 412 rewritten rules as the file build, and on the
built pack it changes nothing. The mod cannot tell a raw pack that keeps the drawn-order convention of the RimWorld-ar sources from one whose
author wrote `[creed] [keyDeity]` in reading order, and it assumes the first. The setting "Rules of a raw translation in
reading order" turns it off for the second kind (restart needed).
The hook finds the game classes by name and reports in the log whether it installed.

#### Keyed strings at run time

The same decision is made for the Keyed strings of the active language (`Patches/KeyedHook.cs`,
`Core/KeyedOrder.cs`). Once the language has loaded, the hook reads the `keyedReplacements` of
`LanguageDatabase.activeLanguage`, counts base Arabic letters against presentation forms over all values, and for a raw
language passes each value through `ToReadingOrderPhrase`. It runs once and logs the keys it changed
(`N Keyed strings of a raw translation were written in reading order`). The same setting turns it off.

#### The picture

The picture is the same as the build's (checked on 3000 random rules in the `Tests/TranslationTests.cs` file) with two
conditions:

* the line is a right-to-left paragraph. That is so when it starts with an Arabic letter, or when
  `DisplayText.LogicalParagraphDirection = ParagraphDirection.RightToLeft`. A rewritten rule whose first piece is a
  Latin name is a left-to-right paragraph under the default first-strong rule;
* two neighbouring pieces that both expand into Latin letters or digits are drawn in the opposite order, because Latin
  text runs left to right in any paragraph.

### How it was verified

* **All 51,114 strings** of the RimWorld-ar packs (Core, Anomaly, Biotech, Ideology, Odyssey, Royalty) were run
  through the real `process.ts` and through `TranslationText.ProcessText` (`MirrorAtEveryLevel = true`): identical.
* **All 1,782 processed files** (xml and txt) of the packs: the C# output equals the TypeScript output
  (XML compared as parsed trees, TXT byte for byte). The 1,321 rule keywords of `RuleKeywords.Collect` equal
  the TypeScript set.
* The `Tests/TranslationTests.cs` file ports `Scripts/test-process.ts` and replays 820 strings with the output of the real
  `process.ts` (see [Golden strings](#golden-strings-of-the-translation-pipeline)). Run it with `dotnet run --project Tests`.

### Deliberate differences from the TypeScript

1. **Bracket mirroring.** `process.ts` mirrors *every* bracket after reordering, so a pair inside a left-to-right
   run comes out turned around: `abc (def) ghi` becomes `abc )def( ghi`, `{0} (+1)` becomes `{0} )+1(`. Unicode
   rule L4 mirrors only characters of right-to-left runs, which is the default here.
   `TranslationOptions.MirrorAtEveryLevel = true` reproduces the TypeScript exactly. In the 51,114 strings only 21
   differ, and only in the direction of a bracket (checked by the tests).
2. **Shaper.** `ArabicShaper` is the mod's own shaper, not a port of `arabic-reshaper`. It gives the same result
   on every string of the packs. It differs only on input the packs do not contain: `arabic-reshaper` drops the
   mark of *lam + mark + alef* and duplicates the alef, and does not treat U+0611, U+0616-U+061A and
   U+0659-U+065F as transparent marks. The mod's shaper handles both correctly.
3. **XML output.** `TranslationXml` rewrites only the text of value elements and copies every other byte of the
   file. The TypeScript re-serializes the document with xmldom (`<A></A>` becomes `<A/>`, quotes of attributes
   are normalized). The parsed trees are equal. A file that is not well-formed throws a `FormatException`.
4. **Byte order mark.** 181 of the 234 `Strings/*.txt` files of the packs start with a UTF-8 byte order mark. `process.ts`
   treats it as a character of the first line, so reordering carries it to the **end of the first entry** in 178 of
   them (the released translation has `قطيع` + U+FEFF as the first word of such a list). In 4 of those files the first
   line is a `//` comment, which `process.ts` turns into `Normal outlanders//`: no longer a comment. Here the BOM stays
   at the start of the file. `process.ts` needs the same one-line fix: split off a leading `\uFEFF` before `processText`
   and put it back afterwards. (Not tested in the game: an invisible U+FEFF inside a word may draw as a box in some
   fonts, and makes the first entry differ from the same word elsewhere.)
5. **JavaScript regex semantics.** The TypeScript relies on JavaScript's `\s`, `.`, `$` and `trim()`. In .NET they
   differ, so `JsCompat.cs` holds the JavaScript definitions; that is why it is part of the copy.

### At run time instead of build time

The classes above need no game. For text that reaches the game as plain logical Arabic, the mod already shapes and
reorders at run time (`TextInput/DisplayText.cs`). These things differ from the build, on purpose:

* **Templates never reach the run-time path.** The game expands `{0}`, `[rules]` and switches before it draws, so
  the run-time path only ever sees final text; for such text the two paths agree (verified on the plain strings of
  the golden file).
* **Paragraph direction.** The build forces right-to-left; the run-time path uses the Unicode first-strong rule by
  default, so `ESC: الخروج` (starts with Latin) is a left-to-right paragraph there. If every Arabic string of your
  game comes from an Arabic translation, set `DisplayText.LogicalParagraphDirection = ParagraphDirection.RightToLeft`
  at start-up and such strings are ordered **and aligned** like the visual translation. It is an opt-in because it
  also changes the alignment decision of those strings.
* **Rich-text tags.** The run-time path takes the tags out, shapes and reorders the plain text, and writes each tag
  again around the letters it styled (`TextInput/TaggedReorder.cs`), so a colour or bold stays on its words. The build
  reorders the whole line and then swaps the tags that the reordering turned around (`FixInvertedTags`). A tag that
  is opened or closed in another line of the game's text is not handled by the run-time step; that string is
  ordered as plain text.
* **Zero width non-joiner (U+200C).** The build keeps it in the text. The run-time path removes it after shaping,
  because most fonts, including the default one, have no glyph for it and would draw a missing-character box.

---

## Golden strings of the translation pipeline

`Tests/translation-golden.jsonl` starts with one line `{"keywords": [...]}`, the rule-keyword set of the packs
(`collectArabicKeywords`). Every other line is one JSON object: `t` (the logical string as a translator writes it),
`o` (the output of the **real** `Scripts/process.ts` of the RimWorld-ar repository) and `log` (the file defines log
entries, see `TranslationOptions.LogRules`). The strings come from the RimWorld-ar translation (MIT license, same author).

The tests check that `TranslationText.ProcessText` reproduces every `o` exactly in
`MirrorAtEveryLevel` mode, that the default mode differs only in the direction of brackets, and that
`DisplayText.Normalize` (with `ParagraphDirection.RightToLeft`) gives the same text for the plain strings.

### Renewing the file

In a checkout of RimWorld-ar (after `npm install`), run `processText` of `Scripts/process.ts` over the strings you
want to pin (pass `{ logRules, ... }` as `build.ts` does and the keyword set of `Scripts/keywords.ts`), and write
the keyword line followed by `{"t":..., "o":..., "log":...}` lines in UTF-8 with LF line endings. The file is the output
of `process.ts`, so it must never be edited by hand.
