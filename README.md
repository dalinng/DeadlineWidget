# DeadlineWidget

> Widget nhắc deadline tối giản, siêu nhẹ cho **Windows** (C# WPF native trên .NET Framework 4.x có sẵn — **không cần cài thêm SDK/runtime**, biên dịch chỉ bằng 1 lệnh PowerShell), thiết kế theo phong cách **Google Material 3** kết hợp **Desktop Pet** (hỗ trợ ảnh động GIF 4 mức độ) và **Pomodoro mini**.

---

## Tính năng nổi bật

### 1. Giao diện Google Material 3 & Bảng màu thông minh
- **Light Mode & Dark Mode** đồng bộ toàn diện, tích hợp sẵn bộ font **Google Sans** hỗ trợ đầy đủ tiếng Việt.
- **Thu phóng cửa sổ (`80% – 130%`)** sắc nét theo vector, tự động kẹp gọn trong màn hình (kể cả trên màn hình High-DPI 125% / 150%).
- **Thẻ deadline bố cục 4 phần rõ ràng**:
  1. **Nhãn môn học dạng mũi tên** theo bảng màu **ColorME Pastel** (tự động lưu tên môn & màu để chọn nhanh 1 chạm lần sau).
  2. **Tiêu đề in hoa đậm** dễ quét nhanh.
  3. **Thẻ ngày đến hạn (Date Pill)** đổi màu tự động theo 6 mốc (`≥ 1 tuần` → `≥ 3 ngày` → `≥ 1 ngày` → `Hôm nay` → `Quá hạn` → `Đã xong`).
  4. **Ô đếm ngược hình tròn (Countdown Circle)** chuyển dải màu mượt từ mát sang nóng theo 12 mốc chi tiết (`≥ 1 tuần` → `≥ 3 ngày` → `≥ 1 ngày` → `≥ 5g` → `≥ 3g` → `≥ 2g` → `≥ 1g` → `≥ 30p` → `≥ 15p` → `< 15p` → `Quá hạn` → `Đã xong`).

### 2. Tìm kiếm nhanh, Lọc theo môn & Checklist việc nhỏ (Sub-tasks)
- **Tìm kiếm thời gian thực** (icon kính lúp trên thanh tiêu đề): hỗ trợ tiếng Việt có/không dấu trên cả **tiêu đề, môn học và ghi chú**.
- **Lọc theo nhãn/môn học**: bấm trực tiếp vào nhãn môn trên thẻ deadline hoặc hàng chip lọc màu pastel phía trên; tự động reset khi chuyển tab (`Đang làm` / `Hôm nay` / `Đã xong`).
- **Checklist việc nhỏ (`subTasks`)**: thêm danh sách bước nhỏ ngay trong form, xem huy hiệu tiến độ (`1/3`) + thanh tiến độ `3px` trên thẻ, bấm mở rộng và tick hoàn thành trực tiếp ngay trên thẻ.
- **Hoàn tác an toàn (`Undo` 30 giây & `Ctrl + Z`)**: khi lỡ xóa deadline, xóa mục đã xong, xóa việc nhỏ, xóa nhãn đã lưu hoặc xóa Pet GIF, thanh hoàn tác tự hiện trong 30 giây kèm nút **Hoàn tác** và **Không hoàn tác**.

### 3. Desktop Pet & Chế độ Tập trung Pomodoro mini
- **Thu gọn thành Pet nổi trên màn hình**: chọn Pet vector (`Mèo` / `Cú` / `Tối giản`) hoặc **nhập ảnh GIF tùy ý theo 4 mức độ thời gian** (`> 1 tiếng`, `≤ 1 tiếng`, `≤ 30 phút`, `≤ 15 phút`).
- **Kéo thả 1:1 mượt tuyệt đối** bằng Win32 physical-pixel (`GetCursorPos` + `SetWindowPos`), không trễ, không nhảy vị trí trên màn hình DPI cao.
- **Mở đúng tại vị trí Pet**: bấm vào Pet sẽ mở cửa sổ ngay chỗ Pet và tự kẹp gọn không tràn khỏi màn hình.
- **Pomodoro mini gắn với Pet**: di chuột lên thẻ deadline → bấm icon đồng hồ bấm giờ để tập trung **`25p` / `50p`** (nghỉ `5p`). Thanh Focus Bar hiện trực tiếp trên footer, đồng bộ đếm ngược xuống viên thuốc dưới Pet, tự phát âm báo nhẹ và bật popup khi hết giờ.

### 4. Thông báo chính xác & Tối ưu tài nguyên tối đa
- **Không giới hạn số lượng thông báo cùng lúc**: các mốc nhắc mặc định (`1 tiếng`, `45p`, `30p`, `15p`, `5p`, `Đúng giờ`) + tùy chọn **nhắc lại định kỳ `5p / 10p / 15p`** khi sắp hết hạn hoặc quá hạn + nút **Snooze thông minh** tự căn giữa các mốc.
- **Điều chỉnh âm lượng trực quan (`0% – 100%`)** với âm báo tổng hợp trong bộ nhớ (không cần file âm thanh ngoài).
- **Siêu tiết kiệm RAM & CPU**:
  - Parser/writer JSON thuần C# (không nạp `System.Web.Extensions.dll`), ghi an toàn bằng cơ chế atomic write.
  - Timer chính thích ứng (`2s` khi gấp / `10s` khi rảnh), tự dừng animation Pet khi khóa màn hình Windows (`SessionLock`), tự giải phóng cache GIF & nén bộ nhớ lúc nhàn rỗi.
  - Giới hạn **1 cửa sổ duy nhất (Single Instance)** qua Mutex + Wake Signal và ẩn gọn xuống System Tray.

---

## Yêu cầu hệ thống & Cách build

- **Hệ điều hành**: Windows 10 / Windows 11 (đã có sẵn `.NET Framework 4.x` và trình biên dịch `csc.exe`).
- **Không cần cài đặt** Visual Studio, .NET SDK hay thư viện ngoài.

### Biên dịch từ mã nguồn

Mở PowerShell tại thư mục gốc của repo và chạy:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

Lệnh trên sẽ biên dịch toàn bộ `18` file C# trong `src/` cùng icon `assets/app.ico` thành file thực thi duy nhất `DeadlineWidget.exe` (~220 KB).

### Khởi chạy & Tự khởi động cùng Windows
- Chạy trực tiếp `DeadlineWidget.exe` (hoặc chạy ẩn qua `scripts\run.vbs`).
- Bật **Tự khởi động cùng Windows** ngay trong màn hình **Cài đặt** của ứng dụng (hoặc chạy `scripts\autostart.bat`).

---

## Phím tắt & Thao tác nhanh

| Thao tác / Phím tắt | Chức năng |
|---|---|
| `Enter` (trong ô tên việc) | Lưu deadline nhanh |
| `Enter` (trong ô việc nhỏ) | Thêm ngay một mục vào checklist |
| `Esc` | Đóng form nhập hoặc đóng/xóa thanh tìm kiếm |
| `Ctrl + Z` | Hoàn tác mục vừa xóa (trong vòng 30 giây) |
| **Bấm nhãn môn trên thẻ** | Lọc nhanh danh sách theo môn đó (bấm lại để bỏ lọc) |
| **Chuột phải chip môn đã lưu** | Xóa môn học khỏi danh sách gợi ý |
| **Kéo thanh tiêu đề / Pet** | Di chuyển vị trí (tự hút cạnh và không tràn màn hình) |
| **Nhấp trái / phải icon Tray** | Mở nhanh bảng / Menu khay hệ thống |

---

## Cấu trúc thư mục

```text
DeadlineWidget/
├── assets/
│   ├── app.ico                     # Icon ứng dụng đa kích thước (16–256px)
│   ├── fonts/                      # Bộ font Google Sans & Roboto (tiếng Việt)
│   └── pets/                       # Thư mục lưu GIF Pet tùy chỉnh (git-ignored)
├── data/                           # Dữ liệu JSON người dùng (git-ignored)
├── scripts/
│   ├── build.ps1                   # Biên dịch C# -> DeadlineWidget.exe bằng csc.exe
│   ├── generate_icon.ps1           # Script tạo assets/app.ico
│   ├── run.vbs                     # Khởi chạy không hiện cửa sổ console
│   └── autostart.bat               # Đăng ký tự khởi động cùng Windows
├── src/
│   ├── App/
│   │   ├── Program.cs              # Entry point, Single-Instance Mutex, Multicore JIT
│   │   └── AppController.cs        # Điều phối cửa sổ, Tray, Undo, Pomodoro, dữ liệu
│   ├── Models/
│   │   ├── DeadlineItem.cs         # Model DeadlineItem, SubTaskItem, định dạng đếm ngược
│   │   ├── AppConfig.cs            # Cấu hình, CustomPetProfile, SavedSubjectTag
│   │   └── PetMood.cs              # Trạng thái Pet & 4 cấp độ gấp cho GIF
│   ├── Services/
│   │   ├── DataStore.cs            # JSON parser/writer thuần C# & ghi atomic an toàn
│   │   ├── GifPetService.cs        # Giải mã & cache GIF đa khung tối ưu RAM
│   │   ├── NotificationService.cs  # Nhắc không giới hạn, nhắc định kỳ 5p, Smart Snooze
│   │   ├── PomodoroService.cs      # Bộ đếm tập trung 25p/50p & nghỉ 5p (0% CPU khi nghỉ)
│   │   ├── SoundService.cs         # Tổng hợp âm báo WAV trong bộ nhớ có chỉnh âm lượng
│   │   └── Win32Service.cs         # High-DPI, kéo pixel 1:1, kẹp màn hình, nén RAM
│   └── UI/
│       ├── Theme/
│       │   ├── ThemePalette.cs     # Material 3 Light/Dark, ColorME Pastel, bảng màu 12 mốc
│       │   └── UiControls.cs       # Controls, Vector SVG icons, Arrow Tag, Switch
│       ├── Pet/
│       │   ├── PetCanvas.cs        # Render Pet vector & GIF 4 mức độ
│       │   └── PetWindow.cs        # Cửa sổ Pet nổi, kéo 1:1, Tooltip lịch hôm nay
│       └── Windows/
│           ├── WidgetWindow.cs     # Cửa sổ chính: Tìm kiếm, Lọc, Sub-tasks, Focus Bar, Undo
│           ├── SettingsPanel.cs    # Màn hình Cài đặt & quản lý GIF Pet 4 mức
│           └── ToastWindow.cs      # Popup thông báo xếp chồng không giới hạn
├── .gitignore
├── .gitattributes
├── LICENSE
└── README.md
```

---

## Giấy phép

Phát hành theo giấy phép [MIT License](LICENSE).
