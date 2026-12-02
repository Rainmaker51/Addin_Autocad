# FoundationStrip 0.13.0

Bổ sung sửa mất nét biên tại đầu dầm giao vào móng cân/lệch: lấy đường bao hợp nhất ở cùng cốt, giữ mép ngoài liên tục và bỏ nét chia bên trong nút giao. Không đổi điểm đầu/cuối hoặc chiều dài dầm. Loại nét trùng trên cùng đường bao; preview và CAD dùng chung hình học.

Bản phát triển từ 0.12.0, AutoCAD 2021/net48/x64. Cập nhật cùng StructuralDetails 0.1.2. Giữ lệnh FSMOPEN/FSMACTION và định danh Palette/Ribbon.

- Bố trí tự động mở thẳng bảng thiết lập. Loại biên/giữa lấy từ Quản lý loại; cấu kiện mới gắn ID loại, bộ thép, mẫu và nhô lót. Chọn đường bao đóng bảng trước khi gửi thao tác CAD. Móng đã sửa riêng được giữ theo lựa chọn cập nhật.
- Chỉ bỏ Dim chiều dài cấu kiện và Kéo dim. Giữ Dim trục, tùy chọn bật/tắt Dim trục và Dim bề rộng móng đơn. Giữ dữ liệu DimOffset cũ để đọc file; kích thước trong chi tiết xuất từ mẫu vẫn thuộc mẫu.
- Nhãn cấu kiện thêm chiều dài thực tế theo mm, ví dụ `MB-01. M1. 5000`; tự cập nhật sau chỉnh hình học. Nhãn dầm giữ thông tin tiết diện và thêm chiều dài. Mã cấu kiện dùng trong dữ liệu/bảng thống kê giữ nguyên.
- Thể hiện có tùy chọn Xuất bảng thống kê vào CAD, mặc định tắt cho mặt bằng mới. Lựa chọn đã lưu của mặt bằng được giữ. Bật tùy chọn mới tạo bảng; Excel vẫn là thao tác riêng.
- Vẽ mới: chọn đầu, chỉ hướng, gõ mm, Enter; sửa: chọn tay nắm đầu, chỉ hướng kéo dài/thu ngắn, gõ khoảng mm, Enter. Đầu còn lại giữ nguyên. Khóa phương, bắt điểm, Backspace và Esc hoạt động trên preview. Đổi chế độ hủy nhập đang chờ. Chiều dài nhập được bảo vệ khỏi tự nối dài khi chuẩn hóa.
- Gộp nhiều móng hoặc dầm cùng nhóm, không cần thẳng hàng. Giữ từng đoạn gấp khúc; dùng một mã, một dòng bảng, L bằng tổng các đoạn và SL=1 khi xuất chi tiết. Các đoạn cần nối/giao nhau, cùng loại/tiết diện/cao độ/thép/mẫu/ghi chú, không chồng chiều dài. Chọn nhóm để chỉnh thông số chung; kéo nút chung cập nhật các đoạn cùng đầu nút. Có Undo/Redo.
- Thư viện có Layer tim dầm. Chọn layer phù hợp và lưu; nét tim dùng ByLayer. Không tự đoán tài nguyên thay thế cho vai trò chưa cấu hình.
- Nút giao cùng cốt hợp nét và bỏ nét chia bên trong, gồm cả nét móng băng ở nút giao. Dầm chân thang dừng đúng đầu/cuối tuyến tại tim đã chọn; lót nhô theo thông số riêng. Lót dầm che nét lót móng trong vùng chồng; móng gạch hợp nét theo từng bậc/cao độ và lót.
- Ghép đường vát theo hai hướng cạnh của góc đế và góc dầm tương ứng, tránh nối nhầm góc gần nhất trong ô hẹp/lệch. Preview và CAD dùng chung thuật toán.
- Sửa xuất một chi tiết từ kho: giữ đúng mảng một phần tử trên PowerShell 5.1; cấu kiện gộp xuất L tổng và SL=1.
- Xuất chi tiết chỉ dùng Kho mẫu chi tiết kết cấu: ưu tiên mẫu đúng B/H, nếu thiếu dùng mẫu gốc tương thích; thiếu mẫu báo rõ. DK tự đọc từ mẫu, kể cả ba họ móng gạch; gõ riêng để ghi đè, xóa ô để về tự động.
- Kho đã được sao lưu danh mục r358 và cập nhật nguyên tử r359: 13 mẫu gốc giữ ID cũ, thêm 3 mẫu gạch CTKC-0090–0092, ngừng dùng 76 mẫu kích thước tạo sẵn. Giữ các DWG/revision cũ trong lịch sử. B22/B30 giới hạn B vẫn là mẫu gốc; chân thang được giữ.
- Chấm thép theo FIELD SL của tag gốc; bước chỉ gán theo vai trò đai/thép ngang. Riêng móng gạch họ 2, tag số 2 là đai, giữ nguyên SH/ATT. Cốt chuẩn ±0.00. Giữ FIELD, tên tài nguyên, ghi chú và biên hatch.

Chi tiết đã xuất trong DWG công trình độc lập với cập nhật kho. Chỉ thao tác xuất/cập nhật chủ động mới tạo hình chi tiết. Việc cập nhật kho không mở/sửa DWG công trình.

Dữ liệu mới lưu schema8 để giữ các đoạn của cấu kiện gộp. Đọc/migrate được schema1–7; bản 0.12.0 không đọc dữ liệu schema8 đã lưu bằng bản mới. Giữ bản sao DWG khi cần quay lại phiên bản cũ.

Gói candidate được bàn giao trong kho phát triển, không ghi trực tiếp _Installed/catalog Manager. Cập nhật đúng mục FoundationStrip và StructuralDetails đang có, sau đó mở lại AutoCAD để dùng DLL mới. Trạng thái nghiệm thu thực tế và giới hạn nằm trong validation/ và manifest; không coi kiểm thử Core là nghiệm thu thao tác Ribbon trên CAD người dùng hay máy thứ hai.
