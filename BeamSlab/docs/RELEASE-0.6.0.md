# BeamSlab 0.6.0 — build sửa nhận gối và tuyến tường

Giữ số phiên bản 0.6.0 theo yêu cầu người dùng, phân biệt bằng fingerprint build. Cập nhật đồng bộ BeamSlab và StructuralDetails từ hai gói mới trong _Development; không ghi đè gói đã niêm phong.

Nguồn CAD → Chọn layer cột: chọn nét cột, block cột hoặc nền chứa cột rồi chọn layer nét bao. Add-in nhận các tiết diện khép kín, giữ hình thực tế kể cả block xoay và cột tròn. Preview thể hiện nét bao cột màu xanh. Cập nhật cột sau khi nguồn thay đổi. Bề rộng gối đo theo giao cắt của tuyến dầm với tiết diện cột, không dùng mặc định 220 cho mọi cột. Đầu dầm trục tự động lấy mép cột thực tế khi có dữ liệu.

Xuất chi tiết không lấy giao trục hoặc dầm phụ giao vào làm gối cột. Trường hợp D06 có ba cột nhận đúng hai nhịp. Chọn dầm → Chọn dầm đỡ cho tuyến này để khai báo liên kết cần xác định rõ. Gối dầm đỡ không có nét cột hoặc vùng L/4. Chỉ gối cột tạo gia cường/đai L thông thủy/4, làm tròn lên 100; nhịp B dùng a150. Không đủ gối thực tế thì báo chọn nguồn cột/khai báo dầm đỡ, không tự tạo cột.

Dầm theo tường được tạo thành tuyến liên tục qua cửa và qua giao dầm giữa tuyến. Ghép các đoạn hai mép tường theo phần chồng lấn; giải quan hệ tuyến đứng/ngang, gồm dầm tường kê lên dầm tường. Kiểm tra tương ứng đường đỏ: D09 C–A; D08 C–dầm ngang dưới; dầm ngang giữa nối hai tuyến đứng; dầm ngang dưới tới dầm trục bên phải. Tuyến thiếu đỡ hoặc tạo quan hệ đỡ vòng được đánh dấu để kiểm tra. Tường cong/một nét và các hình học không xác định được vẫn cần chỉnh tuyến trên preview.

Sửa ngắt thép: mỗi đầu thanh gia cường không móc có đúng một nét ngắt đúng hướng; không phụ thuộc dùng mẫu móc trái/phải nào. Dịch dim H đầu phải thêm 100 mm, giữ nguyên điểm đo và khoảng cách từ mép dầm của mẫu.

Trùng tên block/thông số CAD khác mẫu vẫn được chặn để bảo vệ bản vẽ. Khi gặp, có lựa chọn lưu các DWG chi tiết đã tạo vào thư mục riêng, giữ nguyên block và FIELD của mẫu, không đổi tên hay ghi đè tài nguyên bản vẽ.

Tiếp tục dùng hai mẫu geometry 6 hiện hành; không cần tạo thêm mẫu hay dọn kho lại. Giữ các chỉnh sửa sàn đáy dầm, hatch/khôi phục và định dạng cao độ từ build trước. B=220, H/cốt đồng nhất toàn tuyến; H>700 vẫn kéo mẫu hiện tại như đã thống nhất.
