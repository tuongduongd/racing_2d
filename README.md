# Road Rash 2D: Đại Chiến Shipper

**Road Rash 2D: Đại Chiến Shipper** là tựa game đua xe mô tô 2D góc nhìn từ sau xe (phong cách Pseudo-3D kinh điển của *Road Rash*), được phát triển trên nền tảng **Unity 6 (`6000.6.9f1`)**.

---

## 1. Tải về & Chơi ngay (Bản Windows đóng gói sẵn)

Không cần cài đặt Unity — toàn bộ game (kèm scene, map JSON, font tiếng Việt và file hướng dẫn `HUONG_DAN_CHOI.txt`) đã được đóng gói thành một tệp `.zip` duy nhất cho Windows 64-bit:

* **Tải bản mới nhất tại mục Releases:** [**Tải DaiChienShipper_Win64.zip (Releases)**](https://github.com/tuongduongd/racing_2d/releases/latest)
* **Link tải trực tiếp (v1.0.0):** [`DaiChienShipper_Win64.zip`](https://github.com/tuongduongd/racing_2d/releases/download/v1.0.0/DaiChienShipper_Win64.zip)

### Cách mở game sau khi tải
1. Chuột phải vào tệp **`DaiChienShipper_Win64.zip`** → chọn **Extract All...** để giải nén **toàn bộ thư mục** ra máy *(không chạy trực tiếp bên trong cửa sổ xem trước `.zip`)*.
2. Mở thư mục vừa giải nén và chạy tệp **`DaiChienShipper.exe`**.
3. Nếu Windows hiện cảnh báo SmartScreen (*"Windows protected your PC"*), bấm **More info** → **Run anyway**.

---

## 2. Giới thiệu về Game

Trong game, bạn sẽ hóa thân thành các tài xế giao hàng công nghệ quen thuộc để tranh tài tốc độ và so tài kỹ năng trên đường phố:
* **4 thương hiệu Shipper:** Xanh SM, Shopee Food, Grab, Ahamove.
* **4 bản đồ đa dạng:** *Phố Sáng Ban Mai*, *Đại Lộ Ven Biển*, *Cao Tốc Đêm Neon*, và *Thành Phố Đêm Neon*.
* **Tính năng nổi bật:**
  * Giao diện 100% tiếng Việt sắc nét, nâng cấp chỉ số xe tại **Xưởng nâng cấp (Garage)**.
  * Tùy chỉnh linh hoạt chế độ chơi (*Đua truyền thống / Truy nã đêm*), độ khó AI (`Dễ / Vừa / Khó`), số vòng đua (`1V / 2V / 3V / 5V`) và hiệu ứng màn hình cổ điển **CRT**.
  * Hỗ trợ **lưu và tiếp tục ván đua** ngay giữa chặng từ menu tạm dừng.

---

## 3. Cách chơi & Điều khiển

Tại **Sảnh chờ (`LobbyScene`)**, hãy chọn hãng xe yêu thích, bản đồ, số vòng đua và nâng cấp xe trước khi bấm **`► VÀO ĐUA`** (hoặc **`► TIẾP TỤC`** nếu có dữ liệu lưu trước đó). Trên đường đua, hãy làm chủ tốc độ, né chướng ngại vật và tung cú đá để hạ gục các đối thủ cạnh tranh.

| Phím / Nút | Chức năng |
| :--- | :--- |
| `W` hoặc `↑` | Tăng ga |
| `S` hoặc `↓` | Phanh / Giảm tốc |
| `A` / `←` và `D` / `→` | Lái sang trái / phải |
| `Space` | Đá đối thủ |
| `Esc` hoặc `P` | Tạm dừng / Tiếp tục / Đóng cửa sổ |
| `R` | Đua lại nhanh |
| `M` | Bật / Tắt toàn bộ âm thanh (Nhạc nền & Hiệu ứng) |
| `Alt + Enter` | Chuyển đổi Toàn màn hình / Cửa sổ |

---

## 4. Hướng dẫn mở & chạy mã nguồn trên Unity

1. **Yêu cầu phiên bản:** Cài đặt đúng phiên bản **Unity `6000.6.9f1`** thông qua Unity Hub.
2. **Mở dự án:**
   * Mở **Unity Hub** → chọn **Add → Add project from disk**.
   * Trỏ đường dẫn tới thư mục gốc của dự án (`newbie/`).
   * Chọn phiên bản **Unity `6000.6.9f1`** để mở project.
3. **Chạy game:**
   * Trong cửa sổ *Project*, mở Scene **`Assets/Scenes/LobbyScene.unity`** *(trong Build Settings, Index `0` là `LobbyScene.unity` và Index `1` là `SampleScene.unity`)*.
   * Nhấn nút **Play (▶)** ở phía trên thanh công cụ Editor để bắt đầu chơi.
4. **Menu tiện ích hỗ trợ trong Unity (tùy chọn):**
   * `Tools > RoadRash2D > Build Windows Release (x64)`: Tự động đóng gói bản Windows phát hành sạch và nén thành `Builds/DaiChienShipper_Win64.zip`.
   * `RacingGame > Setup All Scenes & Skin Assets`: Tái tạo hoặc đồng bộ lại dữ liệu xe và các Scene nếu cần.

---

## 5. Chạy bộ kiểm thử tự động (Unit & Integration Tests)

Dự án có **23 tệp kiểm thử (131 test cases)** trong `Assets/Tests/EditMode/` (đạt **131/131 PASS**):

* **Trong Unity Editor:** Mở **Window → General → Test Runner** → chọn tab **EditMode** → nhấn **Run All**.
* **Qua dòng lệnh (PowerShell / Clean-room):**
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.9f1\Editor\Unity.exe" `
  -runTests -batchmode -nographics `
  -projectPath "." `
  -testPlatform EditMode `
  -testResults ".\Logs\EditModeResults.xml"
```
