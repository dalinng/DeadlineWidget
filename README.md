# DeadlineWidget

> Widget nhắc deadline tối giản, siêu nhẹ cho **Windows** (C# WPF native trên .NET Framework 4.x có sẵn — **không cần cài thêm SDK/runtime**, biên dịch chỉ bằng 1 lệnh PowerShell), giao diện sáng/tối gọn gàng, kết hợp **Desktop Pet** (hỗ trợ ảnh động GIF 4 mức độ) và **Pomodoro mini**.

---

## Tính năng nổi bật

### 1. Giao diện gọn gàng & Bảng màu tự pha
- **Light Mode & Dark Mode** đồng bộ toàn diện, tích hợp sẵn bộ font **Google Sans** hỗ trợ đầy đủ tiếng Việt.
- **Tab liền khối, thẻ trắng trên nền xám nhạt**, icon trên thanh tiêu đề có màu riêng cho từng chức năng.
- **Thu phóng cửa sổ (`80% – 130%`)** sắc nét theo vector; danh sách tự co lại để cửa sổ luôn nằm trọn phía trên thanh taskbar (kể cả trên màn hình High-DPI 125% / 150%).
- **Bảng kéo màu nhãn môn**: kéo thanh màu và thanh sắc độ (nhạt → đậm), hoặc gõ mã `#RRGGBB`; chữ trên nhãn tự đổi đen/trắng cho dễ đọc.
- **Thẻ deadline bố cục 4 phần rõ ràng**:
  1. **Nhãn môn học dạng mũi tên** (tự động lưu tên môn & màu để chọn nhanh 1 chạm lần sau).
  2. **Tiêu đề in hoa đậm** dễ quét nhanh.
  3. **Thẻ ngày đến hạn (Date Pill)** đổi màu tự động theo 6 mốc (`≥ 1 tuần` → `≥ 3 ngày` → `≥ 1 ngày` → `Hôm nay` → `Quá hạn` → `Đã xong`).
  4. **Ô đếm ngược hình tròn (Countdown Circle)** hiện `7 days` / `9 hours` / `39 mins`, chuyển dải màu mượt từ mát sang nóng theo 12 mốc chi tiết (`≥ 1 tuần` → `≥ 3 ngày` → `≥ 1 ngày` → `≥ 5g` → `≥ 3g` → `≥ 2g` → `≥ 1g` → `≥ 30p` → `≥ 15p` → `< 15p` → `Quá hạn` → `Đã xong`).

### 2. Tìm kiếm nhanh, Lọc theo môn & Checklist việc nhỏ (Sub-tasks)
- **Tìm kiếm thời gian thực** (icon kính lúp trên thanh tiêu đề): hỗ trợ tiếng Việt có/không dấu trên cả **tiêu đề, môn học và ghi chú**.
- **Lọc theo nhãn/môn học**: bấm trực tiếp vào nhãn môn trên thẻ deadline hoặc bấm nút **Môn** cạnh các tab rồi tích một hay nhiều môn cần xem; tự động reset khi chuyển tab (`Đang làm` / `Hôm nay` / `Đã xong`).
- **Ngày hạn riêng cho việc nhỏ**: bấm biểu tượng lịch cạnh việc nhỏ để đặt ngày, giờ bắt đầu và giờ kết thúc; thẻ hiện sẵn việc nào đến hạn tiếp theo và tab `Hôm nay` gồm cả việc nhỏ đến hạn. Nhắc 2 lần (8:00 sáng ngày đến hạn và 15 phút trước giờ bắt đầu, hoặc 1 tiếng trước hạn nếu không có giờ bắt đầu), đủ mốc như deadline, hoặc tắt; nhiều việc cùng lúc được gộp thành một thông báo, tích xong được ngay trên đó.
- **Lịch tuần**: bấm biểu tượng lịch trên thanh tiêu đề để xem deadline và việc nhỏ của mọi môn theo thứ và buổi (sáng, chiều, tối); mỗi ô có nút tích xong và nút dời sang ngày giờ khác, có hoàn tác. Ngày ghi trong tên việc nhỏ được đổi theo khi dời.
- **Tự điền ngày từ tên việc nhỏ**: tên như `06/01 tối: Làm đề` hay `14/01 chiều (16g-17g): Ôn` được đọc thành ngày giờ; xem trước, bỏ tích việc không muốn rồi mới lưu, có hoàn tác.
- **Sửa nhãn môn**: trong bảng **Môn**, bấm biểu tượng bút chì để đổi tên, đổi màu hoặc xóa nhãn cho mọi deadline đang dùng (có hoàn tác).
- **Checklist việc nhỏ (`subTasks`)**: thêm danh sách bước nhỏ ngay trong form, xem huy hiệu tiến độ (`1/3`) + thanh tiến độ `3px` trên thẻ, bấm mở rộng và tick hoàn thành trực tiếp ngay trên thẻ.
- **Hoàn tác an toàn (`Undo` 30 giây & `Ctrl + Z`)**: khi lỡ xóa deadline, xóa mục đã xong, xóa việc nhỏ, xóa nhãn đã lưu hoặc xóa Pet GIF, thanh hoàn tác tự hiện trong 30 giây kèm nút **Hoàn tác** và **Không hoàn tác**.

### 3. Desktop Pet & Chế độ Tập trung Pomodoro mini
- **Thu gọn thành Pet nổi trên màn hình**: chọn Pet vector (`Mèo` / `Cú` / `Tối giản`) hoặc **nhập ảnh GIF tùy ý theo 4 mức độ thời gian** (`> 1 tiếng`, `≤ 1 tiếng`, `≤ 30 phút`, `≤ 15 phút`).
- **Phóng to / thu nhỏ riêng cho từng khung giờ** (`50% – 200%`): mỗi Pet có bộ tỉ lệ riêng cho `> 1 tiếng`, `≤ 1 tiếng`, `≤ 30 phút`, `≤ 15 phút / Quá hạn` và `Hoàn thành`.
- **Kéo thả 1:1 mượt tuyệt đối** bằng Win32 physical-pixel (`GetCursorPos` + `SetWindowPos`), không trễ, không nhảy vị trí trên màn hình DPI cao.
- **Mở đúng tại vị trí Pet**: bấm vào Pet sẽ mở cửa sổ ngay chỗ Pet và tự kẹp gọn không tràn khỏi màn hình.
- **Pomodoro mini gắn với Pet**: di chuột lên thẻ deadline → bấm icon đồng hồ bấm giờ để tập trung **`25p` / `50p`** (nghỉ `5p`). Thanh Focus Bar hiện trực tiếp trên footer, đồng bộ đếm ngược xuống viên thuốc dưới Pet, tự phát âm báo nhẹ và bật popup khi hết giờ.

### 4. Thông báo chính xác & Tối ưu tài nguyên tối đa
- **Không giới hạn số lượng thông báo cùng lúc**: các mốc nhắc mặc định (`1 tiếng`, `45p`, `30p`, `15p`, `5p`, `Đúng giờ`) + tùy chọn **nhắc lại định kỳ `5p / 10p / 15p`** khi sắp hết hạn hoặc quá hạn + nút **Snooze thông minh** tự căn giữa các mốc.
- **Điều chỉnh âm lượng trực quan (`0% – 100%`)** với âm báo tổng hợp trong bộ nhớ (không cần file âm thanh ngoài).
- **Siêu tiết kiệm RAM & CPU**:
  - Parser/writer JSON thuần C# (không nạp `System.Web.Extensions.dll`), ghi an toàn bằng cơ chế atomic write.
  - Giải mã GIF ở luồng nền nên thu thành Pet hay mở Cài đặt không bị khựng.
  - Timer chính thích ứng (`2s` khi gấp / `10s` khi rảnh), tự dừng animation Pet khi khóa màn hình Windows (`SessionLock`), tự giải phóng cache GIF & nén bộ nhớ lúc nhàn rỗi.
  - Giới hạn **1 cửa sổ duy nhất (Single Instance)** qua Mutex + Wake Signal và ẩn gọn xuống System Tray.

### 5. An toàn dữ liệu
- **Tự sao lưu**: giữ bản lưu liền trước (`data/*.bak`) và mỗi ngày một bản trong `data/backups/` (14 ngày gần nhất).
- **Tự khôi phục** khi file dữ liệu bị hỏng, bị cụt hoặc biến mất; file gốc bị hỏng được cất lại trong `data/backups/`, không bị ghi đè.
- **Dữ liệu chỉ nằm trên máy**: deadline, cài đặt, bản sao lưu và GIF cá nhân đều nằm trong `.gitignore`.

---

## Yêu cầu hệ thống & Cách build

- **Hệ điều hành**: Windows 10 / Windows 11 (đã có sẵn `.NET Framework 4.x` và trình biên dịch `csc.exe`).
- **Không cần cài đặt** Visual Studio, .NET SDK hay thư viện ngoài.

### Biên dịch từ mã nguồn

Mở PowerShell tại thư mục gốc của repo và chạy:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

Lệnh trên sẽ biên dịch toàn bộ `23` file C# trong `src/` cùng icon `assets/app.ico` thành file thực thi duy nhất `DeadlineWidget.exe` (~250 KB). Nếu app đang chạy, script không tắt app; hãy thoát rồi mở lại để dùng bản mới.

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
├── data/                           # Dữ liệu JSON & bản sao lưu của người dùng (git-ignored)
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
│   │   ├── DataStore.cs            # JSON parser/writer thuần C#, ghi atomic, sao lưu & khôi phục
│   │   ├── GifPetService.cs        # Giải mã & cache GIF đa khung tối ưu RAM
│   │   ├── NotificationService.cs  # Nhắc không giới hạn, nhắc định kỳ 5p, Smart Snooze
│   │   ├── PomodoroService.cs      # Bộ đếm tập trung 25p/50p & nghỉ 5p (0% CPU khi nghỉ)
│   │   ├── SoundService.cs         # Tổng hợp âm báo WAV trong bộ nhớ có chỉnh âm lượng
│   │   ├── SubTaskDateParser.cs    # Đọc ngày giờ ghi trong tên việc nhỏ
│   │   └── Win32Service.cs         # High-DPI, kéo pixel 1:1, kẹp màn hình, nén RAM
│   └── UI/
│       ├── Theme/
│       │   ├── ThemePalette.cs     # Bảng màu Sáng/Tối, màu nhãn, dải màu đếm ngược
│       │   ├── TagColorPicker.cs       # Bảng kéo màu / sắc độ cho nhãn môn
│       │   └── UiControls.cs       # Controls, Vector SVG icons, Arrow Tag, Switch
│       ├── Pet/
│       │   ├── PetCanvas.cs        # Render Pet vector & GIF 4 mức độ
│       │   └── PetWindow.cs        # Cửa sổ Pet nổi, kéo 1:1, Tooltip lịch hôm nay
│       └── Windows/
│           ├── WidgetWindow.cs     # Cửa sổ chính: Tìm kiếm, Lọc, Sub-tasks, Focus Bar, Undo
│           ├── SettingsPanel.cs    # Màn hình Cài đặt & quản lý GIF Pet 4 mức
│           ├── CalendarWindow.cs       # Lịch tuần theo buổi, tích xong và dời việc
│           ├── SubTaskAutoDatePopup.cs # Xem trước ngày đọc từ tên việc nhỏ
│           ├── SubTaskDatePopup.cs     # Lịch chọn ngày giờ cho việc nhỏ
│           └── ToastWindow.cs      # Popup thông báo xếp chồng không giới hạn
├── .gitignore
├── .gitattributes
├── LICENSE
└── README.md
```

---

## Giấy phép

Phát hành theo giấy phép [MIT License](LICENSE).
