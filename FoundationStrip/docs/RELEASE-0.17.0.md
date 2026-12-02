# FoundationStrip 0.17.0

## Điều chỉnh đã chốt

- Gộp/bỏ gộp móng gạch dùng chung quy tắc mã cấu kiện. Các nhánh khác chiều dài không bị giữ trùng mã sau khi bỏ gộp. Tách tại điểm hoặc theo khoảng cách trên một nhánh đã gộp sẽ bỏ gộp nhóm rồi tách nhánh được chọn; giữ nguyên tổng chiều dài và có thể hoàn tác.
- Móng gạch có tim. Các bậc móng gạch ở cao độ cao hơn che nét móng băng bên dưới trong phạm vi thực giao nhau, gồm nét dầm, đế, lót và vát.
- Sửa phép hợp/cắt nét khi tọa độ bản vẽ lớn: tính hình học tại hệ tọa độ cục bộ rồi trả về vị trí gốc. Không thay tọa độ cấu kiện hay số liệu thống kê.
- Áp dụng mặt bằng chỉ tạo hình cấu kiện và nhãn theo thiết lập; không tạo dim móng đơn hoặc sao chép trục/dim. Dim chi tiết trong mẫu vẫn giữ. Dim CAD do người dùng tạo không bị xóa.
- **Nền CAD → Chọn nền / Bỏ nền**: bỏ nền chỉ bỏ dữ liệu nền trong bản nháp, không xóa đối tượng CAD gốc, trục hoặc cấu kiện.
- Preview không phát sinh lỗi khi lưới trục rỗng hoặc chưa đủ hai trục mỗi phương.

## Xuất block ATT trình bày

Trong **Tài nguyên CAD**, mở **Block ATT trình bày**, chọn kho kết cấu và mẫu nhãn cho từng nhóm. Hai lựa chọn layer là **Layer xuất block ATT** (layer của block reference) và **Layer nét chỉ Polyline (rộng 30 mm)**. Layer chữ ATT đã nằm trong mẫu, không cấu hình thêm.

Sau khi **Áp dụng vào CAD**, chọn **Xuất → Xuất block ATT trình bày** và phạm vi toàn bộ hoặc các cấu kiện đang chọn. Addin xuất thêm block tại đúng vị trí text CAD đang có, giữ nguyên text. Đây là xuất một chiều: sửa mặt bằng không cập nhật block đã xuất; xuất lần nữa sẽ thêm một bộ mới.

Giữ nguyên tên block `GC_MBKC`, layer/kiểu chữ bên trong và FIELD trình bày. Chỉ điền:

| ATT | Dữ liệu |
| --- | --- |
| `TCK` | Mã cấu kiện hiện tại |
| `TD` | Móng băng/gạch: rộng đế mm; móng đơn: BxL mm; dầm/chân thang: BxH cm |
| `CD` | Chiều dài thống kê làm tròn gần nhất 10 mm; cấu kiện gộp dùng tổng L |

Dầm hiển thị mã kèm tiết diện theo mẫu; chân thang chỉ hiển thị `DM-CT`. Móng băng, móng gạch, móng đơn và chân thang có nét chỉ Polyline rộng 30 mm theo hướng mẫu. Dầm dùng cách trình bày trong mẫu.

**Tiện ích → Thêm nhãn lặp**: chọn một cấu kiện/nhóm rồi đặt nhãn trên preview. Có thể kéo nhãn trực tiếp hoặc xóa nhãn lặp; không tăng số lượng hay chiều dài. Khi xuất ATT, mỗi text nhãn lặp đang có trong CAD cũng được xuất tại vị trí đó.

Mẫu nhãn do **StructuralDetails 0.3.0 → Nhãn mặt bằng** quản lý trong kho `KHO-CHI-TIET-KET-CAU`, tách riêng danh mục mẫu chi tiết và kho QA. Nếu tài nguyên cùng tên khác định nghĩa, xuất sẽ báo xung đột thay vì đổi tên hoặc ghi đè.

## Kiểm chứng

Kết quả kiểm thử, DWG đầu ra, ảnh giao diện và mã băm được giữ trong thư mục validation của gói candidate. Kiểm thử chỉ dùng bản sao thuộc thư mục test, không dùng DWG công trình để thử ghi. Xem manifest của gói để biết chính xác các lượt đã chạy. Chưa xác nhận thao tác cài/cập nhật qua Manager trên máy thứ hai.
