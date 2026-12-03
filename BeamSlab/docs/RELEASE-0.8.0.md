# BeamSlab 0.8.0

Sửa chi tiết dầm theo mẫu DWG: giữ nét ngắt gia cường, nét cắt cột hai phía, thép chủ dưới, dim tim gối đến đầu dầm và bố trí mặt cắt đều, gọn. Căn giữa cụm ghi đai theo chiều rộng hiển thị sau khi FIELD cập nhật. Khởi tạo instance động mới cho ký hiệu vị trí cắt để tránh giữ đồ thị grip của instance nguồn đã xóa. Cốt mặt cắt dầm phụ dùng FIELD từ ghi chú dầm và hiển thị ba chữ số thập phân.

Sàn đáy dầm lấy max(cốt trên − H) của các dầm tiếp giáp biên rồi cộng chiều dày sàn. Tự tính lại; thiếu dầm tiếp giáp thì giữ cốt và báo kiểm tra. Nhập cốt riêng chuyển về chế độ thủ công.

Chọn nhiều layer hai mép tường từ nền CAD, chọn loại dầm trước bố trí. Ghép tim tường thẳng, liên tục qua cửa đến dầm chặn; tránh trùng dầm trục. Tuyến thiếu gối/không tiếp giáp dầm chặn được tô đỏ đứt trên preview và báo kiểm tra. Hiện nhận tường thẳng có hai mép cách 60–400 mm; đầu tường cần tiếp giáp dầm chặn trong 400 mm. Chưa nhận tường cong/một nét.

Chọn dầm trên preview đồng bộ và cuộn tới dòng tương ứng. Sửa tính chiều dài khi đầu dầm nằm trong dầm song song. Điểm chèn là giao điểm góc dưới trái theo hệ phương lưới trục.

Áp dụng CAD kiểm tra hình học cốt lõi và block gốc. Cho phép sửa hatch, thêm đối tượng trình bày trong block, chỉnh vị trí/kiểu ghi chú mà vẫn áp dụng lại. Hatch giữ nếu hình học ô không đổi. Khôi phục dựng lại từ preview hiện tại và bỏ chỉnh sửa/bổ sung bên trong block đầu ra; đối tượng độc lập ngoài block giữ nguyên.

Hiện b=220, H/cốt đồng nhất; H>700 tiếp tục kéo mẫu hiện tại. Mẫu thép riêng cho dầm cao, dầm đổi tiết diện và các bố trí thanh mới chờ người dùng bổ sung. Dùng cùng StructuralDetails 0.6.0 và hai mẫu dầm geometry 6 đã nạp vào kho.

Gói phát triển phải cập nhật qua CAD Manager vào đúng mục add-in hiện có. Phiên AutoCAD đã nạp DLL cũ cần khởi động lại. Không tự sửa catalog Manager hoặc _Installed.
