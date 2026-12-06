<div dir="rtl">

<div align="center">

# FO-PID

**بفهمید چرا آن پورت مسدود است.** برنامه و ابزار خط فرمان تشخیص پورت برای ویندوز که نشان می‌دهد چه کسی (یا چه چیزی) پورت را نگه داشته است.

[English](README.md) · **فارسی**

![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D4?logo=windows&logoColor=white)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)
![UI](https://img.shields.io/badge/UI-WinUI%203-0067C0)
[![Latest release](https://img.shields.io/github/v/release/AliHaydari/FO-PID?label=release)](https://github.com/AliHaydari/FO-PID/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

<img src="docs/screenshots/port-check-fa-dark.png" alt="FO-PID بررسی پورت" width="860">

[راهنمای کامل](docs/guide-fa.md) · [دریافت](https://github.com/AliHaydari/FO-PID/releases/latest)

</div>

---

## فهرست مطالب

- [FO-PID چیست و چرا](#fo-pid-چیست-و-چرا)
- [پیش‌نیازها](#پیشنیازها)
- [نصب](#نصب)
- [شروع سریع](#شروع-سریع)
- [امکانات به‌تفصیل](#امکانات-بهتفصیل)
  - [بررسی پورت](#بررسی-پورت)
  - [همه پورت‌ها](#همه-پورتها)
  - [اسکن بازه](#اسکن-بازه)
  - [تنظیمات](#تنظیمات)
  - [سینی سیستم، کلید میان‌بر، تک‌نمونه، به‌روزرسانی](#سینی-سیستم-کلید-میانبر-تکنمونه-بهروزرسانی)
  - [خط فرمان (fopid-cli)](#خط-فرمان-fopid-cli)
- [میان‌برهای صفحه‌کلید](#میانبرهای-صفحهکلید)
- [گالری تصاویر](#گالری-تصاویر)
- [پرسش‌های متداول و رفع اشکال](#پرسشهای-متداول-و-رفع-اشکال)
- [فهرست دستورات netsh](#فهرست-دستورات-netsh)
- [ساخت از سورس](#ساخت-از-سورس)
- [ساختار پروژه](#ساختار-پروژه)
- [انتشار](#انتشار)
- [مشارکت](#مشارکت)
- [مستندات](#مستندات)
- [مجوز](#مجوز)

> نام دکمه‌ها مطابق رابط فارسی برنامه است؛ رابط انگلیسی همان‌ها را با نام انگلیسی نشان می‌دهد.

---

## FO-PID چیست و چرا

در ویندوز ممکن است خطای **«port already in use»** یا **«access denied»** بگیرید در حالی که `netstat` و Task Manager چیزی نشان نمی‌دهند. دلایل رایج: **بازه‌های مستثنی (excluded port ranges)** که Hyper-V، WSL، Docker یا VPN از طریق سرویس NAT ویندوز (`winnat`) رزرو می‌کنند، ثبت‌های HTTP.SYS (PID 4)، URL ACL، قوانین portproxy، پورت‌های رزروشده در رجیستری، یا فایروالی که اتصال ورودی را مسدود می‌کند.

- **بازه‌های غیرمدیریت‌شده** (بدون `*` در خروجی `netsh`) خودکار ساخته می‌شوند و مستقیم حذف نمی‌شوند؛ معمولاً راه‌اندازی مجدد winnat یا رزرو دائمی پورت راه‌حل است.
- **بازه‌های مدیریت‌شده** (با `*` در انتها) را کاربر یا سیاست ساخته و با `netsh ... delete excludedportrange` حذف می‌شوند.

FO-PID سوکت‌های زنده، هر چهار جدول استثنا (TCP/UDP در IPv4/IPv6)، آزمایش واقعی bind، وضعیت HTTP.SYS، URL ACL، portproxy، رزروهای رجیستری، بازه پورت پویا و فایروال ویندوز را در **یک حکم** ترکیب می‌کند؛ همراه با شواهد، اصلاح‌های امن، پورت‌های آزاد نزدیک و گزارش قابل‌خروجی.

## پیش‌نیازها

- Windows 10 نسخه 1809 یا بالاتر، یا Windows 11 (x64)
- برای اجرای نسخه منتشرشده چیز دیگری لازم نیست (self-contained است و runtime همراه دارد)
- ساخت از سورس: .NET 10 SDK (پروژه به Windows App SDK 1.8 ارجاع دارد؛ Inno Setup 6.3+ فقط برای نصب‌کننده)
- دسترسی مدیر اختیاری است: تشخیص بدون آن کار می‌کند، اما برخی جزئیات (فرآیند مالک، سرویس‌ها، http.sys، فایروال) و همه اصلاح‌های تغییردهنده سیستم به ارتقا نیاز دارند

## نصب

از صفحه [Releases](https://github.com/AliHaydari/FO-PID/releases) دریافت کنید:

| فایل | کاربرد |
|------|--------|
| `FO-PID-Setup-<version>.exe` | نصب‌کننده برای کاربر جاری (بدون نیاز به مدیر). گزینه‌های اختیاری: آیکون دسکتاپ و **Add fopid-cli to PATH**. |
| `FO-PID-<version>-win-x64.zip` | قابل‌حمل: در هر مسیری استخراج و `FoPid.exe` را اجرا کنید. `fopid-cli.exe` کنار آن است. |

داده‌های کاربر (`settings.json`، `favorites.json`، `profiles.json`، `logs`) در `%LocalAppData%\FO-PID` است.

## شروع سریع

1. FO-PID را اجرا کنید؛ وارد **بررسی پورت** می‌شوید.
2. یک پورت (مثلاً `8080`) بنویسید، **TCP** یا **UDP** را انتخاب کنید و **بررسی** (یا `Enter`) را بزنید.
3. **حکم** را بخوانید، بخش‌های **شواهد** را باز کنید و در صورت تناسب از یک کارت اقدام اصلاحی استفاده کنید.
4. پورت آزاد نیست؟ روی یکی از **نزدیک‌ترین پورت‌های آزاد** کلیک کنید تا کپی شود.
5. با **خروجی گزارش**، نتیجه را به‌صورت متن، Markdown یا JSON کپی یا ذخیره کنید.

ترمینال را ترجیح می‌دهید؟ `fopid-cli check 8080`.

## امکانات به‌تفصیل

### بررسی پورت

![بررسی پورت](docs/screenshots/port-check-fa-dark.png)

پورت و پروتکل را وارد کنید تا FO-PID تشخیص کامل انجام دهد (بودجه حدود ۱۰ ثانیه؛ شکست یک منبع داده هرگز کل تشخیص را متوقف نمی‌کند).

**احکام.** یکی از هشت حالت:

| حکم | معنی |
|-----|------|
| آزاد | آزمایش bind موفق بود. |
| در حال استفاده توسط پروسس | یک سوکت واقعی bind شده؛ نام و PID مالک نشان داده می‌شود. |
| در اختیار HTTP.SYS | HTTP.SYS (PID 4) آن را نگه داشته؛ مالک واقعی در شواهد است. |
| مسدود با استثنا | داخل بازه مستثنی ویندوز است؛ فرآیندی مالک نیست. |
| رزرو شده | در رجیستری (`ReservedPorts`) به‌طور دائم رزرو شده است؛ اصلاح فقط همین پورت را از بازه‌ها حذف می‌کند. |
| هدایت‌شده با portproxy | یک قانون portproxy از `netsh` آن را استفاده می‌کند. |
| مسدود توسط سیستم | دسترسی رد شد (`10013`) بدون دلیل روشن‌تر؛ راه‌اندازی مجدد WinNAT (و در صورت نبودن دسترسی مدیر، راه‌اندازی مجدد با دسترسی مدیر) پیشنهاد می‌شود. |
| نامشخص | داده کافی نیست؛ شواهد را بررسی کنید. |

**نکته‌های مالک.** زیر حکم: **کانتینر Docker** (با `docker ps` وقتی Docker در PATH است)، **WSL** (توزیع‌های در حال اجرا، وقتی مالک یک فرآیند کمکی WSL مثل `wslrelay` یا `vmmem` است) یا **Application Pool در IIS** (وقتی HTTP.SYS پورت را دارد و صف درخواست نام دارد).

**نزدیک‌ترین پورت‌های آزاد.** وقتی پورت آزاد نیست، تا پنج پورت آزاد نزدیک نشان داده می‌شود (با کلیک کپی می‌شود)؛ **یافتن پورت آزاد** همین را در هر زمان انجام می‌دهد. پورت‌های دارای سوکت، داخل بازه مستثنی، رزرو رجیستری، پورت گوش‌دهنده portproxy یا داخل بازه پویا کنار گذاشته می‌شوند.

**کارت‌های اقدام اصلاحی.** هر اصلاح توضیح، نشان ریسک (کم / متوسط / بالا) و نشان‌های **نیازمند دسترسی مدیر** / **نیازمند راه‌اندازی مجدد** دارد، به‌علاوه دکمه **اجرا** که پنجره تأیید همراه با دستور را باز می‌کند. امن‌ترین اصلاح پیشنهادی نشان **پیشنهادی** دارد. پایان فرآیند کارت نیست و از ردیف خود فرآیند انجام می‌شود (بخش شواهد را ببینید). کارت‌ها:

توقف سرویس، راه‌اندازی مجدد WinNAT، حذف بازه مستثنی، رزرو دائم پورت، حذف پورت از بازه‌های رزروشده (نیاز به راه‌اندازی مجدد)، بازگردانی بازه پویا پیش‌فرض (نیاز به راه‌اندازی مجدد)، حذف URL ACL، حذف قانون portproxy، اجازه اتصالات ورودی در فایروال، راه‌اندازی مجدد با دسترسی مدیر، کپی دستورات.

فرآیندهای حیاتی سیستم (PID 0/4، `lsass`، `csrss`، ...) هرگز بسته نمی‌شوند؛ فرآیندهای حساس (`svchost`، `explorer`، ...) هشدار اضافه می‌گیرند و پایان کار / پایان درخت فرآیند آن‌ها پشت منوی **…** است.

**هشدارهای سلامت.** TIME_WAIT، پورت داخل بازه پویا، اجرا بدون دسترسی مدیر، *فقط روی localhost گوش می‌دهد* (فقط همین کامپیوتر می‌تواند وصل شود؛ سایر دستگاه‌ها و همچنین کانتینرها یا WSL2 در حالت شبکه‌ی پیش‌فرض NAT نمی‌توانند؛ حالت mirrored در WSL2 می‌تواند) و *فایروال ممکن است اتصالات ورودی را مسدود کند*؛ برخی اصلاح یک‌کلیکی دارند. هشدارهای مربوط به کل سیستم (بازه پویای TCP غیرعادی، مستثنی‌های زیاد Hyper-V) در بخش جمع‌شده **وضعیت سیستم** قرار می‌گیرند.

**بخش‌های شواهد.** فرآیندهای دارای پورت (با پایان کار، پایان درخت فرآیند، باز کردن محل فایل، کپی PID، کپی خط فرمان)، اتصالات سوکت، نتایج آزمایش bind (`10048` در حال استفاده / `10013` رد شد)، بازه‌های مستثنی منطبق (مدیریت‌شده بله/خیر)، ثبت‌های HTTP.SYS، URL ACL / portproxy / رزرو رجیستری، **فایروال** (وضعیت، پروفایل‌های فعال، قوانین منطبق) و جزئیات تشخیصی.

![شواهد](docs/screenshots/port-check-evidence.png)

**علاقه‌مندی‌ها، اخیر، پروفایل‌ها.**
- کلید **علاقه‌مندی** پورت/پروتکل را با برچسب ذخیره می‌کند؛ دکمه‌ها زیر ورودی نمایش داده می‌شوند (شش پیش‌فرض: Cosmos DB Emulator ‏8081، PostgreSQL ‏5432، SQL Server ‏1433، Redis ‏6379، ASP.NET Core ‏5000/7001).
- **اخیر** آخرین ۸ بررسی همان نشست را نگه می‌دارد.
- **پروفایل‌ها** مجموعه‌های نام‌دار پورت برای یک پروژه‌اند (`5432, 6379/udp, 8080`)؛ **بررسی همه** آن‌ها را با هم تشخیص می‌دهد و برای هر پورت یک ردیف خلاصه نشان می‌دهد.

**پایش.** پورت را هر ۳ ثانیه دوباره بررسی می‌کند و هنگام تغییر حکم یا مالک یک اعلان (toast) ویندوز می‌دهد (مثلاً «پورت 8080 اکنون آزاد است»). با تغییر پورت متوقف می‌شود.

**خروجی گزارش.** کپی به‌صورت متن، Markdown یا JSON، یا ذخیره در `.md` / `.json` / `.txt`.

### همه پورت‌ها

![همه پورت‌ها](docs/screenshots/all-ports.png)

جدول زنده و مجازی‌سازی‌شده همه سوکت‌های TCP/UDP: جستجو بر اساس پورت، فرآیند یا PID، فیلتر پروتکل، **فقط در حال گوش دادن**، **بازخوانی خودکار (۵ ثانیه)** و مرتب‌سازی با هر ستون (پورت، پروتکل، آدرس، وضعیت، فرآیند، PID، سرویس‌ها). **گرفتن اسنپ‌شات** و سپس **نمایش تغییرات**، سوکت‌هایی را که از زمان اسنپ‌شات **جدید** یا **حذف‌شده** هستند علامت می‌زند. دوبار کلیک (یا `Enter`) ردیف را در بررسی پورت باز می‌کند؛ راست‌کلیک یا **…** پایان کار، کپی PID و باز کردن محل فایل را می‌دهد. برای دیدن اینکه الان چه چیزی گوش می‌دهد.

### اسکن بازه

![اسکن بازه](docs/screenshots/range-scan-fa-dark.png)

بازه «از–تا» را برای پورت‌های **در حال استفاده** و **مستثنی** اسکن می‌کند و کاشی‌های رنگی و خلاصه نشان می‌دهد. حالت پیش‌فرض سریع است (جدول سوکت + بازه‌های مستثنی) و بقیه را **در جدول نیست** گزارش می‌کند (فقط در جدول سوکت دیده نشده‌اند)؛ **آزمایش عمیق (bind)** هر پورت را لحظه‌ای bind می‌کند، **آزاد** بودن را تأیید می‌کند و حداکثر 2000 پورت است. **فقط مشکلات را نشان بده** (پیش‌فرض روشن) کاشی‌های آزاد / در جدول نیست را پنهان می‌کند. با کلیک روی کاشی، آن پورت در بررسی پورت باز می‌شود (چند پورت مستثنیِ پشت‌سرهم یک کاشی بازه‌ای می‌شوند و کلیک روی آن، اولین پورت بازه را باز می‌کند)؛ `Esc` لغو می‌کند. برای یافتن بلوک پورت آزاد یا تشخیص مسدودی‌های استثنا.

### تنظیمات

![تنظیمات](docs/screenshots/settings.png)

- **ظاهر:** زبان (English / فارسی، با چیدمان راست‌به‌چپ) و پوسته (سیستم / روشن / تیره).
- **رفتار:** همیشه با دسترسی مدیر اجرا شود، قبل از خاتمه فرآیند تأیید شود (پیش‌فرض روشن)، بستن به سینی سیستم، شروع به‌صورت کوچک‌شده در سینی، کلید میان‌بر سراسری Ctrl+Alt+P (پیش‌فرض روشن)، بررسی به‌روزرسانی هنگام شروع (پیش‌فرض روشن) با دکمه **بررسی اکنون**.
- فهرست **میان‌برهای صفحه‌کلید** و **درباره** (نسخه برنامه، Windows App SDK و .NET، سطح دسترسی).

### سینی سیستم، کلید میان‌بر، تک‌نمونه، به‌روزرسانی

- آیکون سینی پنجره را باز می‌کند و مستقیم به بررسی پورت، همه پورت‌ها یا اسکن بازه می‌رود؛ **خروج** برنامه را می‌بندد. با **بستن به سینی سیستم**، بستن پنجره آن را پنهان می‌کند.
- **Ctrl+Alt+P** از هر جا FO-PID را نشان می‌دهد و بررسی پورت را باز می‌کند.
- فقط یک نمونه اجرا می‌شود؛ اجرای دوباره پنجره موجود را فعال می‌کند.
- هنگام شروع، FO-PID آخرین انتشار GitHub مخزن `AliHaydari/FO-PID` را بررسی می‌کند و اگر جدیدتر باشد نواری با دکمه **دریافت** نشان می‌دهد. چیزی خودکار نصب نمی‌شود.

### خط فرمان (fopid-cli)

`fopid-cli.exe` کنار `FoPid.exe` است (ZIP و Setup؛ نصب‌کننده گزینه اختیاری **Add fopid-cli to PATH** دارد). خودش هرگز دسترسی بالا نمی‌گیرد.

<div dir="ltr">

```powershell
fopid-cli check 8080 [--udp] [--json|--md]        # diagnosis report; exit 0 = free, 1 = blocked
fopid-cli free [<near-port>] [--count 5] [--udp] [--allow-dynamic] [--json]   # default near 8080
fopid-cli scan 8000-8100 [--udp] [--all] [--json]  # occupied/excluded ports only; --all adds "unlisted" ports
fopid-cli kill 8080 [--udp] [--tree] [--yes]       # end the process holding the port (--tree: with its children); asks first unless --yes
fopid-cli wait 8080 [--udp] [--until free|listening] [--timeout 60]   # block until the port is free (default) or listening; 0 = no limit
fopid-cli --help | --version
```

</div>

| کد خروج | معنی |
|---------|------|
| 0 | موفق / پورت آزاد |
| 1 | پورت مسدود یا اشغال است (`scan`: پورت اشغال یا مستثنی فهرست شد؛ `free`: پورتی پیدا نشد؛ `wait`: مهلت تمام شد؛ `kill`: چیزی برای بستن نبود یا تأیید داده نشد) |
| 2 | خطای استفاده |
| 3 | خطای غیرمنتظره |

`scan` برای هر پورت یک خط چاپ می‌کند: `port status process/pid`.

`kill` از همان بررسی‌ها و راه‌حل‌های بررسی پورت استفاده می‌کند؛ پس فرایندهای سیستمی محافظت‌شده رد می‌شوند و فقط فرایندی که واقعاً مالک پورت است بسته می‌شود. بدون `--yes` برای هر فرایند تأیید می‌گیرد (و وقتی ورودی ریدایرکت شده باشد، `--yes` الزامی است). `wait` هر ۵۰۰ میلی‌ثانیه بررسی می‌کند، با برقراری شرط با کد 0 و با پایان مهلت با کد 1 خارج می‌شود؛ Ctrl+C آن را با کد 3 متوقف می‌کند.

## میان‌برهای صفحه‌کلید

| کلیدها | اقدام |
|--------|-------|
| `Ctrl+1` / `Ctrl+2` / `Ctrl+3` | بررسی پورت / همه پورت‌ها / اسکن بازه |
| `Ctrl+,` | تنظیمات |
| `Ctrl+Alt+P` | سراسری: نمایش برنامه و باز کردن بررسی پورت |
| `Enter` | اجرای بررسی / شروع اسکن / باز کردن ردیف انتخاب‌شده |
| `F5` | بررسی مجدد (بررسی پورت) / تازه‌سازی (همه پورت‌ها) |
| `Ctrl+F` | رفتن به جستجو (همه پورت‌ها) |
| `Ctrl+Shift+C` | کپی گزارش به‌صورت Markdown (بررسی پورت) |
| `Esc` | لغو اسکن (اسکن بازه) |

## گالری تصاویر

| | | |
|---|---|---|
| <img src="docs/screenshots/port-check-evidence.png" alt="Evidence" width="280"> | <img src="docs/screenshots/all-ports.png" alt="All Ports" width="280"> | <img src="docs/screenshots/range-scan.png" alt="Range Scan" width="280"> |
| شواهد و هشدارها | همه پورت‌ها | اسکن بازه |
| <img src="docs/screenshots/settings.png" alt="Settings" width="280"> | <img src="docs/screenshots/port-check-fa-dark.png" alt="Persian dark Port Check" width="280"> | <img src="docs/screenshots/range-scan-fa-dark.png" alt="Persian dark Range Scan" width="280"> |
| تنظیمات | رابط فارسی، تم تیره | رابط فارسی، تم تیره |

## پرسش‌های متداول و رفع اشکال

**پورت «در حال استفاده» است ولی Task Manager چیزی نشان نمی‌دهد.** احتمالاً *مسدود با استثنا* است. شواهد استثنا را باز کنید: اگر بازه مدیریت‌شده نیست از **راه‌اندازی مجدد WinNAT** یا **رزرو دائم پورت** استفاده کنید؛ اگر مدیریت‌شده است **حذف بازه مستثنی**؛ یا یک پورت آزاد نزدیک انتخاب کنید.

**PID 4 / System پورت را دارد.** HTTP.SYS است. شواهد HTTP.SYS و نکته Application Pool در IIS مالک واقعی را نشان می‌دهند؛ URL ACL منطبق قابل‌حذف است.

**برخی جزئیات نیست یا دکمه‌ها غیرفعال‌اند.** احتمالاً بدون ارتقا اجرا شده‌اید. روی نشان نوار عنوان کلیک کنید (یا **راه‌اندازی مجدد با دسترسی مدیر**).

**محلی کار می‌کند، از دستگاه دیگر نه.** شواهد **فایروال** و هشدار فایروال را ببینید.

**کلید میان‌بر کار نمی‌کند.** ممکن است برنامه دیگری Ctrl+Alt+P را گرفته باشد؛ آن را در تنظیمات خاموش کنید یا ترکیب را آزاد کنید.

**بعد از بستن، پنجره ناپدید شد.** **بستن به سینی سیستم** روشن است؛ از آیکون سینی (باز کردن / خروج) استفاده کنید.

**لاگ‌ها و تنظیمات کجاست؟** `%LocalAppData%\FO-PID` (پوشه `logs` و فایل‌های `settings.json`، `favorites.json`، `profiles.json`).

**آیا چیزی بدون پرسیدن تغییر می‌کند؟** خیر. هر اصلاح یک تأیید با دستور دقیق نشان می‌دهد و **کپی دستورات** اجازه می‌دهد خودتان اجرایش کنید.

سناریوهای بیشتر: [docs/guide-fa.md](docs/guide-fa.md).

## فهرست دستورات netsh

همان داده‌هایی را که FO-PID جمع می‌کند بررسی کنید، یا بدون برنامه کار کنید.

<div dir="ltr">

| What | Command |
|------|---------|
| TCP excluded ranges (IPv4) | `netsh interface ipv4 show excludedportrange protocol=tcp` |
| UDP excluded ranges (IPv4) | `netsh interface ipv4 show excludedportrange protocol=udp` |
| TCP excluded ranges (IPv6) | `netsh interface ipv6 show excludedportrange protocol=tcp` |
| UDP excluded ranges (IPv6) | `netsh interface ipv6 show excludedportrange protocol=udp` |
| TCP dynamic port range | `netsh int ipv4 show dynamicport tcp` |
| UDP dynamic port range | `netsh int ipv4 show dynamicport udp` |
| HTTP.SYS request queues | `netsh http show servicestate view=requestq` |
| URL ACL reservations | `netsh http show urlacl` |
| Port forwarding rules | `netsh interface portproxy show all` |
| Listening sockets + PIDs | `netstat -ano -p tcp` |

</div>

**اصلاح‌های رایج** (نیازمند دسترسی مدیر):

<div dir="ltr">

```powershell
# Restart Windows NAT (may clear automatic exclusions)
net stop winnat
net start winnat

# Reserve a port persistently (administered exclusion)
netsh int ipv4 add excludedportrange protocol=tcp startport=8080 numberofports=1 store=persistent

# Delete an administered exclusion range
netsh int ipv4 delete excludedportrange protocol=tcp startport=8080 numberofports=1

# Restore default TCP dynamic range (reboot required)
netsh int ipv4 set dynamicport tcp start=49152 num=16384
```

</div>

## ساخت از سورس

از ریشه مخزن:

<div dir="ltr">

```powershell
dotnet restore FO-PID.sln
dotnet build FO-PID.sln -c Debug

# Unit tests (exclude live integration tests)
dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "Category!=Integration"

# Integration tests against the live machine
dotnet test tests\FoPid.Core.Tests\FoPid.Core.Tests.csproj --filter "Category=Integration"

# Run the app
dotnet run --project src\FoPid.App\FoPid.App.csproj -c Debug -p:Platform=x64

# Release build
dotnet build FO-PID.sln -c Release -p:Platform=x64

# Portable + installer (self-contained win-x64)
# Requires Inno Setup 6.3 or newer (ISCC on PATH) for Setup.exe, or pass -SkipInstaller
powershell -File scripts\build-release.ps1
# Optional: powershell -File scripts\build-release.ps1 -Version 1.2.3 -SkipInstaller
# PowerShell 7+: pwsh -File scripts\build-release.ps1
```

</div>

## ساختار پروژه

| مسیر | محتوا |
|------|-------|
| `src/FoPid.App` | برنامه دسکتاپ WinUI 3 (View، ViewModel، محلی‌سازی EN/FA، سینی، تنظیمات، بررسی به‌روزرسانی) |
| `src/FoPid.Core` | موتور تشخیص: providerهای سوکت/استثنا/HTTP.SYS/فایروال، اصلاح، تولید گزارش |
| `src/FoPid.Cli` | ابزار خط فرمان `fopid-cli` بر پایه `FoPid.Core` |
| `tests/FoPid.Core.Tests` | تست‌های واحد و یکپارچه هسته |
| `installer` | اسکریپت Inno Setup (`FoPid.iss`) |
| `scripts` | `build-release.ps1` |
| `tools/icons` | آیکون‌ها و ابزار مرتبط |
| `.github/workflows` | workflow انتشار |
| `docs` | راهنماهای کاربر و تصاویر |

## انتشار

خروجی‌ها: `FO-PID-<version>-win-x64.zip` (قابل‌حمل، شامل `fopid-cli.exe`) و `FO-PID-Setup-<version>.exe` (Inno Setup). نسخه پیش‌فرض در `Directory.Build.props` است.

**محلی:** [Inno Setup 6.3 یا جدیدتر](https://jrsoftware.org/isinfo.php) را نصب کنید (ISCC در PATH یا در مسیر پیش‌فرض Program Files)، `powershell -File scripts\build-release.ps1` را اجرا کنید (برای فقط ZIP، `-SkipInstaller` را اضافه کنید) و خروجی‌ها را در `artifacts\` ببینید.

**GitHub Releases** (workflow ‏`.github/workflows/release.yml`؛ تست‌های غیریکپارچه را اجرا می‌کند، برنامه و CLI را self-contained برای win-x64 منتشر می‌کند، ZIP و نصب‌کننده می‌سازد و بارگذاری می‌کند):

1. Actions را در مخزن فعال کنید و در صورت محدودیت سازمان، اجازه ساخت release با `GITHUB_TOKEN` را بدهید.
2. `<Version>` را در `Directory.Build.props` تأیید یا افزایش دهید، commit و push کنید.
3. تگ بزنید و push کنید:

<div dir="ltr">

```powershell
git tag v1.0.0
git push origin v1.0.0
```

</div>

4. منتظر پایان workflow با نام **Release** بمانید؛ سپس تب **Releases** شامل ZIP و Setup.exe است.

برای آزمایش خط لوله بدون انتشار: **Actions > Release > Run workflow** و یک نسخه (مثلاً `1.0.0`) وارد کنید. این اجرا فقط artifactهای workflow را بارگذاری می‌کند.

## مشارکت

issue و pull request در [github.com/AliHaydari/FO-PID](https://github.com/AliHaydari/FO-PID) پذیرفته می‌شود. پیش از ارسال PR تست‌های واحد (`--filter "Category!=Integration"`) را اجرا کنید، متن‌های رابط را در هر دو زبان نگه دارید (`src/FoPid.App/Localization/Strings.cs`) و نسخه ویندوزی که روی آن آزمایش کرده‌اید را ذکر کنید.

## مستندات

- **[راهنمای کاربر (فارسی)](docs/guide-fa.md)**: راهنمای گام‌به‌گام، سناریوها، نکات ایمنی، پشت صحنه
- **[User guide (English)](docs/guide-en.md)**
- [README به انگلیسی](README.md)

## مجوز

FO-PID تحت [مجوز MIT](LICENSE) منتشر شده است.

</div>
