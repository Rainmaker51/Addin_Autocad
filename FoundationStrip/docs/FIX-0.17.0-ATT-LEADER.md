# Sửa nét chỉ ATT — giữ phiên bản 0.17.0

Sửa nét chỉ xuất kèm block ATT và cho phép đổi màu nét trong block mặt bằng sang ByBlock theo yêu cầu bổ sung. Không thêm chế độ chọn nhiều nhãn, không sửa text style hoặc kho mẫu.

Nét chỉ cũ lấy từ đoạn ngắn trong block mẫu, dẫn đến sai hướng và chiều dài. Nay nét chỉ chạy song song với chữ, nằm cạnh chữ với khoảng cách theo chiều cao chữ. Một đầu phủ hết chiều dài chữ thực, đầu còn lại kéo vào giữa phạm vi đế cấu kiện tại vị trí nét đi qua. Áp dụng với móng băng, móng gạch, móng đơn và dầm chân thang; dầm móng giữ cách trình bày cũ.

Giữ Polyline rộng 30 mm và layer nét chỉ đã chọn. Giữ nguyên tên block, các layer/định dạng chữ, FIELD và ATT ngoài TCK/TD/CD. Xuất thêm một chiều tại vị trí text CAD; không đổi nhãn preview hoặc text CAD gốc. Những block ATT đã xuất trước đó không tự sửa theo bản cập nhật; cần xóa bộ ATT/nét chỉ cũ rồi xuất lại nếu muốn dùng nét mới.

Theo yêu cầu, version assembly vẫn là **0.17.0**. Gói mới có fingerprint riêng, không ghi đè gói 0.17.0 trước. Chọn đúng DLL trong gói mới khi cập nhật qua Manager, sau đó khởi động lại AutoCAD.

## Đổi màu ByBlock trong block mặt bằng

Đổi màu nét do addin quản lý sang ByBlock được coi là định dạng, không coi là sửa hình học. Addin vẫn kiểm tra tọa độ, loại nét và các thuộc tính còn lại. Khi áp dụng lại, từng nét cùng vị trí giữ ByBlock; nếu cả nhóm nét cùng vai trò đã chuyển sang ByBlock thì các nét dựng lại trong nhóm đó cũng dùng ByBlock. Màu của nền CAD không nằm trong ngoại lệ này.

Dữ liệu mới lưu thêm chữ ký hình học với màu chuẩn hóa. Bản 0.17.0 trước có các nét ByLayer vẫn nhận được khi chuyển sang ByBlock. Ngoại lệ này không đọc ngược hình móng đã chỉnh tay hoặc bỏ qua trường hợp mất/xóa nét.
