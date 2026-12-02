# FoundationStrip 0.14.0

Dùng cùng StructuralDetails 0.2.0. Hai gói được bàn giao dưới dạng candidate; cập nhật đúng hai mục có sẵn trong Manager, rồi khởi động lại AutoCAD. Lệnh FSMOPEN/FSMACTION và định danh bảng giữ nguyên.

## Mặt bằng và thao tác

- Giao diện thu gọn theo nhóm Nguồn CAD, Vẽ, Gộp / Tách, Khung nhìn, Thể hiện và Xuất. **Gộp / Tách** chứa gộp, tách tại điểm, tách theo khoảng cách và bỏ gộp. **Đảo phía móng gạch** là nút riêng; chi tiết vẫn dùng hướng mẫu chuẩn.
- Chấm giữa cấu kiện dùng để chọn và kéo cả cấu kiện; nhóm đã gộp di chuyển cùng nhau. Tách giữ tổng chiều dài, thông số riêng và hỗ trợ Hoàn tác/Làm lại.
- **Thể hiện → Xuất bảng thống kê ra CAD** mặc định tắt. Dim trục và chọn tỉ lệ vẫn giữ; dim chiều dài cấu kiện đã bỏ. Tên cấu kiện có chiều dài mm.
- Sửa hợp nét lót tại giao dầm cùng cốt: giữ biên ngoài, bỏ nét chia trong nút giao; không đổi chiều dài tuyến thống kê.

## Block mặt bằng

Mỗi mặt bằng có một định nghĩa block hình học riêng. COPY block bình thường trong cùng DWG cùng dùng định nghĩa này: lần Áp dụng/Khôi phục tiếp theo cập nhật hình ở mọi bản sao, giữ vị trí/góc/tỉ lệ mỗi bản sao. COPY không thêm cấu kiện hoặc số lượng vào bảng addin.

Nhãn, dim và bảng nằm ngoài block, chỉ được quản lý tại mặt bằng gốc. Bản sao nhãn/dim người dùng tạo không được addin cập nhật. Có thể sửa nét lót/nét vát bằng BEDIT/REFEDIT: Áp dụng giữ chỉnh sửa trong vùng có dữ liệu nguồn không đổi; vùng cấu kiện đổi kích thước/cao độ sẽ được dựng lại. Sửa hình cốt lõi thuộc phạm vi được bảo vệ vẫn được báo khi áp dụng. Nội dung bảng addin là nguồn dữ liệu để dựng hình.

Khôi phục hình dựng lại toàn bộ phần addin quản lý từ preview, bỏ chỉnh sửa thủ công trong block; đối tượng CAD ngoài phạm vi quản lý được giữ. Đổi tỉ lệ chủ động cập nhật chiều cao chữ theo tỉ lệ mới; khi không đổi tỉ lệ, định dạng nhãn/dim đã chỉnh được giữ trong giới hạn thuộc tính hỗ trợ.

## Móng đơn

- Mã **MC-01, MC-02…**; cột đúng tâm, mép hoặc góc; đế vát hoặc không vát. Nhập riêng B, L, H, kích thước cột và hướng đặt mặt bằng. Điểm đặt là tâm cột.
- Chi tiết dùng sáu mẫu gốc hiệu chuẩn từ `Chi tiet Mong Don.dwg`; đế không vát dựng theo cùng bố cục mẫu đã duyệt. Chi tiết mép/góc dùng hướng chuẩn, không mirror theo mặt bằng.
- Cốt sân → ±0.00 và sân → mặt trên dầm dùng thông số chung, có thể sửa riêng từng mã. Giữ tag ATT/FIELD và ghi chú thép gốc; DK cột nguồn 18, đai A100 và lưới đế A150 là hai vai trò độc lập.
- Số thanh lưới lấy theo hai chiều B/L và FIELD gốc, đồng bộ hình với ghi chú. Thử cả kích thước lẻ và trường hợp làm tròn nửa bước.
- Nguồn xuất là kho mẫu kết cấu. Mẫu đúng kích thước người dùng thêm được ưu tiên, sau đó mẫu gốc tương thích; không dùng fallback DWG cũ cho MC.

## Kiểm tra và tương thích

Đã kiểm tra domain, tương tác WPF, AutoCAD Core 2021 và lưu/mở lại DWG thử riêng. Có thử batch MC từ bảng thật của addin và chèn chung 15 chi tiết MC/móng băng/dầm/móng gạch vào cùng DWG; giữ ATT/FIELD và hatch. Bằng chứng cùng manifest và source.patch nằm trong gói bàn giao.

Schema dữ liệu mới **9**, đọc được schema 1–8. Bản cũ không mở được dữ liệu mới đã lưu schema 9; cần giữ bản sao DWG trước khi chuyển phiên bản. Chưa kiểm tra tương tác trực tiếp qua Manager/Ribbon và máy thứ hai. Các mẫu triển khai là bản vẽ theo dữ liệu nhập, không thực hiện tính toán thiết kế kết cấu.
