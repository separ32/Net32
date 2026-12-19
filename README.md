<div align="center">

# 🌐 Net32 — Smart Local Network Troubleshooting & Sharing Assistant

**A lightweight, single-file native Windows utility to diagnose, auto-fix, and manage local area networks (LAN + LAN, LAN + Wi-Fi, Wi-Fi + Wi-Fi), SMB file sharing, and Internet Connection Sharing (ICS).**

[![Release](https://img.shields.io/github/v/release/separ32/Net32?style=for-the-badge&color=0ea5e9)](https://github.com/separ32/Net32/releases/latest)
[![Platform](https://img.shields.io/badge/Platform-Windows%20Desktop-4f46e5?style=for-the-badge)](https://github.com/separ32/Net32/releases/latest)
[![License](https://img.shields.io/badge/License-MIT-10b981?style=for-the-badge)](LICENSE)

</div>

---

## 🇬🇧 English Overview

**Net32** automates local network troubleshooting, file sharing, and internet sharing across Windows PCs — including cross-version environments (such as Windows 7 with Windows 10/11 & 24H2) — with a streamlined 5-tab interface and one-click auto-healing.

### ✨ Key Features
- **3-Step Minimal Smart Assistant:** Ask 2 quick questions (goal, LAN/Wi-Fi topology, Auto DHCP vs Static IP & Workgroup) and Net32 automatically backs up, diagnoses, and repairs everything — keeping manual selective checkboxes tucked away unless needed.
- **Multi-PC Topology Planner & Profile Importer (`.net32.json` + `.bat`):** Define your entire network topology on one PC (2 to 50 computers, Server + Clients or Peer LAN, IP range & Workgroup), generate individual profile files + standalone scripts for every computer (e.g., `PC-04_Client.net32.json`), and import each file on the target PC for one-click automatic alignment and live Server verification.
- **Zero-Click Auto-Pair & Auto-Heal Peer Discovery:** When Net32 is open on two or more PCs on LAN or Wi-Fi, instances automatically discover each other, test Ping / Internet / SMB (port 445) / Workgroup alignment, and auto-fix detected issues.
- **One-Click Simple Mode Auto-Fix:** Automatically creates a safety backup, applies firewall/SMB/registry fixes, starts essential Windows network services, flushes DNS & NetBIOS caches, and clearly highlights only the items that need manual user attention.
- **LAN+LAN, LAN+Wi-Fi & Wi-Fi+Wi-Fi Support:** Built-in IP presets (Auto DHCP/Workgroup or Static IP range), Internet Connection Sharing (ICS) wizard with smart adapter selection, Wi-Fi Hotspot / Hosted Network manager, and router AP Isolation guidance.
- **Cross-Version SMB & Windows 11 24H2 Fixes:** Automatically configures Private network profile, ICMP Ping & SMB 445 firewall rules, `SMBv2`, `AllowInsecureGuestAuth`, Windows 11 24H2 **SMB Signing (`RequireSecuritySignature`)**, `NTLMv2`, and NetBIOS over TCP/IP.
- **14 Windows Network Services Manager:** Live monitoring and one-click recovery for `LanmanServer`, `LanmanWorkstation`, `FDResPub`, `fdPHost`, `SSDPSRV`, `upnphost`, `lmhosts`, `Dnscache`, `Dhcp`, `NlaSvc`, `netprofm`, `SharedAccess`, `WlanSvc`, and `Browser`.
- **Direct P2P File Transfer & LAN Speed Test:** Send files directly between Net32 instances with progress & MB/s speed even before SMB is configured, plus an 8 MB real-throughput LAN speed test.
- **Quick Folder Share & Drive Mapper:** Automatically configures both SMB share permissions and universal NTFS (`*S-1-1-0`) permissions, copies `\\IP\Share`, and maps network drives.
- **Live Embedded Network Terminal & Full Reset Suite:** Real-time log of every command executed plus interactive `ping`, `ipconfig /all /flushdns /registerdns /release /renew`, `nbtstat -R / -RR`, `arp`, `Winsock`, and `TCP/IP v4/v6` reset tools.
- **GitHub Auto-Updater:** Built-in TLS 1.2 auto-updater that downloads and installs the latest GitHub Release automatically.

### 📥 Download & Build
- Download the latest portable `Net32.exe` from **[Releases](https://github.com/separ32/Net32/releases/latest)**.
- To build from source on Windows (no extra SDK required):
  ```powershell
  .\build.ps1
  ```

---

<div dir="rtl">

## 🇮🇷 معرفی فارسی

**Net32** یک نرم‌افزار سبک، تک‌فایل و بومی برای ویندوز است که مشکلات رایج شبکه‌های محلی — شامل **اشتراک‌گذاری فایل (SMB)**، **اشتراک‌گذاری اینترنت (ICS)**، **ترکیب‌های لن+لن، لن+وایرلس و وایرلس+وایرلس** و **ارتباط بین نسخه‌های مختلف ویندوز (از جمله ویندوز 7 با 10/11 و 24H2)** — را به صورت خودکار و با رابط کاربری جمع‌وجور ۵ تبی برطرف می‌کند.

### ✨ امکانات کلیدی
- **دستیار هوشمند ۳ مرحله‌ای (کم‌گزینه و تمام‌خودکار):** با ۲ سوال ساده (هدف، لن/وایرلس، آی‌پی خودکار یا ثابت و Workgroup)، تمام مشکلات شبکه از جمله رنج آی‌پی به‌هم‌ریخته، Workgroup، فایروال، SMB و سرویس‌ها را خودکار اصلاح می‌کند (انتخاب دستی موارد هم در صورت نیاز در دسترس است).
- **طراحی توپولوژی چندسیستمی و ایمپورت فایل هر کامپیوتر (`.net32.json` و `.bat`):** روی سیستم اصلی شبکه ۲ تا ۵۰ کامپیوتر را تعریف کنید تا فایل اختصاصی هر سیستم (مثلاً `PC-04_Client.net32.json`) ساخته شود؛ سپس روی هر کامپیوتر فایل خودش را ایمپورت کنید تا آی‌پی، Gateway، DNS، Workgroup، فایروال و سرویس‌ها خودکار با سرور هماهنگ شوند.
- **جفت‌سازی و فیکس خودکار سیستم‌ها (بدون نیاز به اسکن دستی):** وقتی Net32 روی دو یا چند سیستم باز باشد، خودکار همدیگر را روی لن و وایرلس پیدا می‌کنند، پینگ، اینترنت، پورت ۴۴۵ و Workgroup را بررسی کرده و در صورت وجود مشکل خودکار اصلاح می‌کنند.
- **حالت ساده و رفع خودکار یک‌کلیکی:** ابتدا بکاپ امن می‌گیرد، سپس تمام موارد چک‌لیست، ۱۱ سرویس ضروری شبکه و پاک‌سازی کش DNS/NetBIOS را یکجا انجام می‌دهد و فقط مواردی که نیاز به اقدام دستی شما دارد را اعلام می‌کند.
- **پشتیبانی از ترکیب لن+لن، لن+وایرلس و وایرلس+وایرلس:** انتخاب حالت آی‌پی خودکار (DHCP/Workgroup) یا رنج آی‌پی ثابت، ویزارد اشتراک اینترنت (ICS) با انتخاب خودکار کارت شبکه، هات‌اسپات وایرلس و راهنمای AP Isolation مودم.
- **حل کامل مشکلات SMB و باگ ویندوز 11 نسخه 24H2:** تنظیم خودکار پروفایل Private، باز کردن فایروال پینگ و SMB 445، فعال‌سازی `SMBv2`، `AllowInsecureGuestAuth`، رفع الزام **SMB Signing (`RequireSecuritySignature`)**، تنظیم `NTLMv2` و NetBIOS over TCP/IP.
- **مدیریت ۱۴ سرویس حیاتی شبکه ویندوز:** مانیتور زنده و فعال‌سازی یک‌کلیکی سرویس‌هایی مانند `FDResPub`، `fdPHost`، `LanmanServer`، `LanmanWorkstation`، `lmhosts`، `SSDPSRV`، `upnphost`، `Dnscache`، `Dhcp`، `SharedAccess` و `WlanSvc`.
- **ارسال مستقیم فایل (P2P) و تست سرعت شبکه:** ارسال فایل با نوار پیشرفت و نمایش سرعت (MB/s) + تست سرعت واقعی شبکه محلی.
- **مدیریت سریع اشتراک پوشه:** تنظیم هم‌زمان مجوز شبکه (`net share`) و مجوز امنیتی پوشه (`icacls`) + اتصال به عنوان درایو شبکه (Map Network Drive).
- **ترمینال زنده داخلی و مجموعه کامل ریست شبکه:** نمایش لحظه‌ای دستورات اجراشده، اجرای مستقیم `ping` و تمام دستورات `ipconfig`، `nbtstat`، `arp`، `Winsock` و `TCP/IP`.
- **بروزرسانی خودکار از گیت‌هاب:** بررسی و نصب خودکار آخرین نسخه از GitHub Releases با پشتیبانی TLS 1.2.

### 📥 دانلود و ساخت از سورس
- آخرین نسخه فایل اجرایی `Net32.exe` را از بخش **[Releases](https://github.com/separ32/Net32/releases/latest)** دانلود و اجرا کنید.
- برای ساخت مستقیم از سورس در PowerShell:
  ```powershell
  .\build.ps1
  ```

</div>
