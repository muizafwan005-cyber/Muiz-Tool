# RF Private

Semua kode khusus workspace RF Private disimpan di folder ini. Jangan menaruh implementasi fitur RF Private baru di file RF Origin atau Tab 1–7.

## Struktur

- `UI/` — tampilan workspace RF Private dan penghubung UI.
- `Core/` — konteks proses, lifecycle, dan helper internal RF Private.
- `Addresses/` — seluruh alamat/root pointer dan offset RF Private.
- `Character/` — pembacaan data karakter.
- `Monster/` — pemindaian daftar monster/object.
- `Features/` — fitur mandiri seperti Auto Buff, Auto Loot, dan fitur tambahan berikutnya.

## Aturan integrasi

1. RF Private memakai proses yang sudah di-attach melalui alur utama Muiz Tool.
2. Jangan menambahkan auto-attach Kentuyuk.
3. Jangan mengubah RF Origin atau kode Tab 1–7 saat menambahkan fitur RF Private.
4. Setiap fitur baru dibuat sebagai file terpisah di subfolder yang sesuai.
5. Alamat `RF_Online.bin+01F3B5F8` adalah base karakter yang diminta untuk RF Private; validitas pointer dan offset tetap harus diuji di client game yang digunakan.
6. Root daftar objek/monster adalah alamat terpisah dan tidak boleh digeser hanya karena base karakter berubah.

## Catatan project

Project menggunakan SDK-style `.csproj` dengan default compile glob. File `.cs` di subfolder `RFPrivate` akan ikut dikompilasi otomatis selama tidak dikecualikan di project file.
