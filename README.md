# Zed Cursor Preview

Konfigurasi Zed untuk workflow mirip Cursor di Windows.

Fitur yang disertakan:

- layout Agentic untuk chat Codex, editor, preview, dan project tree
- preview dedicated yang tidak menempel/melayang di atas Zed
- palet Solarized Cream untuk Zed dan panel preview
- watermark axolotl pada halaman Tab baru preview
- browser preview lokal dengan tab, alamat URL, localhost, tombol kembali dan maju
- element picker yang menambahkan selector, teks, dan file ke draf chat Codex
- shortcut `Ctrl+Alt+P` untuk membuka atau melipat preview
- tombol `Buka Folder` untuk menambahkan folder ke Zed

## Instalasi

1. Clone repository ini.
2. Buka PowerShell di folder repository.
3. Jalankan:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\install.ps1
```

Installer membutuhkan Zed, .NET SDK 8 atau yang lebih baru, dan WebView2 Runtime.
Setelah selesai, buka shortcut `Zed + Browser Preview` dari Desktop atau Start Menu.
Saat pertama kali dibuka, jalankan `workspace: use agentic layout` dari Command Palette (`Ctrl+Shift+P`) agar panel Codex berada di kiri seperti Cursor.

Untuk memilih elemen, klik `Pilih elemen` di preview lalu klik elemen halaman. Draf Codex akan berisi selector CSS, teks elemen, dan path file. Pesan tidak dikirim otomatis.

## Pintasan

| Pintasan | Fungsi |
| --- | --- |
| `Ctrl+Alt+P` | Buka atau lipat preview |
| `Ctrl+T` | Tab preview baru |
| `Ctrl+W` | Tutup tab preview |
| `Ctrl+Shift+T` | Buka kembali tab terakhir |
| `Ctrl+O` | Pilih folder proyek |

Preview dibuka sebagai window dedicated yang bisa dipindah, di-resize, minimize, dan ditutup sendiri. Preview disimpan di `%LOCALAPPDATA%\\ZedLocalPreview`. Konfigurasi Zed tetap berada di `%APPDATA%\\Zed`.
