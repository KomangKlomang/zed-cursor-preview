# Zed Cursor Preview

Konfigurasi Zed untuk workflow mirip Cursor di Windows.

Fitur yang disertakan:

- layout Agentic untuk chat Codex, editor, preview, dan project tree
- palet Ubuntu Terminal: aubergine, teks terang, dan aksen oranye
- browser preview lokal dengan tab, alamat URL, localhost, tombol kembali dan maju
- element picker yang menambahkan selector, teks, dan file ke draf chat Codex
- shortcut `Ctrl+Alt+P` untuk membuka atau melipat preview
- Tab baru menampilkan folder di Zed dan lokasi lengkapnya. Klik folder untuk membuka index.html atau memilih file HTML. Centang menunjukkan folder preview aktif.
- Klik nama folder di toolbar untuk kembali ke daftar. Gunakan `Buka proyek lain…` untuk membuka proyek terpisah di jendela Zed yang sama.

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
Launcher memulihkan panel Agent di kiri (400 px), folder di kanan (240 px), serta preview di atas sisi kanan editor. Bagian bawah disisakan untuk notifikasi dan status Zed. Saat Zed sudah terbuka, shortcut yang sama mengatur kembali ukuran panel di jendela Zed terdepan tanpa menambah folder. Saat Zed tertutup, launcher meminta Zed memulihkan workspace terakhir. Membuka `zed.exe` langsung melewati launcher.

Zed memakai agen yang dipilih di workspace tersebut. Pada komputer baru, siapkan Codex dan pilih di panel Agent sekali. Tombol Codex di bawah preview mengembalikan fokus ke panel Agent tanpa membuat percakapan baru.

Untuk memilih elemen, klik `Pilih elemen` di preview lalu klik elemen halaman. Draf Codex akan berisi selector CSS, teks elemen, dan path file. Pesan tidak dikirim otomatis.

## Pintasan

| Pintasan | Fungsi |
| --- | --- |
| `Ctrl+Alt+P` | Buka atau lipat preview |
| `Ctrl+Alt+A` | Tampilkan panel Agent dan fokus ke chat |
| `Ctrl+T` | Tab preview baru |
| `Ctrl+W` | Tutup tab preview |
| `Ctrl+Shift+T` | Buka kembali tab terakhir |
| `Ctrl+O` | Pilih folder proyek |

Preview disimpan di `%LOCALAPPDATA%\\ZedLocalPreview`. Konfigurasi Zed tetap berada di `%APPDATA%\\Zed`.
