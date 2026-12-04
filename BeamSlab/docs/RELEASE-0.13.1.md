# BeamSlab 0.13.1 — giữ tên tài nguyên chi tiết và khung tên

- Xuất chi tiết dầm sang một DWG riêng giữ nguyên tên layer, block gốc, TextStyle, DimStyle và Linetype; không thêm tiền tố `$0$`, `$1$` do clone. Áp dụng cả khung tên, các trang khung và chi tiết đặt trong khung.
- Khởi tạo tài nguyên mặc định của database xuất mới từ nguồn mẫu trước khi ghép. Việc này chỉ thực hiện trên database xuất tạm trống, không ghi đè tài nguyên của bản vẽ công trình.
- Block trục, block ATT, block động và FIELD gốc được clone theo ánh xạ đối tượng. Block bao quản lý cụm do addin tạo (`BS_DETAIL_…`, `BS_FRAMED_DETAIL_…`) vẫn tồn tại để bố trí/cập nhật; đây không phải đổi tên block của kho.
- Hoàn tất clone tài nguyên trước khi mở các đối tượng đích để dịch chuyển và cập nhật FIELD, tránh `eWasOpenForWrite` khi nhiều chi tiết dùng chung tên block.
- Nếu **chính hai mẫu dầm/khung có cùng tên nhưng định nghĩa khác nhau**, dừng và báo đúng tài nguyên xung đột. Không âm thầm đổi tên, chọn một định nghĩa khác, hoặc ghi đè file đích đã có. Muốn ghép chúng vào cùng DWG và giữ tên gốc cần thống nhất mẫu nguồn trong kho.
- Giữ bố cục nhiều chi tiết trong một file, liên kết FIELD, bảo vệ file đích và khôi phục WorkingDatabase khi thành công hoặc lỗi. Không đổi layer/style/block của DWG chính.

## Kiểm tra và chuyển bản

Kiểm tra AutoCAD Core Console gồm nguồn tổng hợp có block trục/khung ATT, FIELD tham chiếu ATT, xuất không khung/có khung, xung đột thật và bản vẽ chính trước–sau; thêm xuất hai dầm từ mẫu kho hiện hành và hồi quy bố trí 0.13.0. Dữ liệu nhịp cũ chỉ dùng làm fixture riêng, với tỷ lệ 1 theo quy tắc hiện tại; không cập nhật dữ liệu thật hoặc mẫu kho.

Gói candidate chưa tự nạp đè phiên CAD đang mở và không sửa catalog Manager. Sau chuyển bản, xuất lại chi tiết/khung từ mẫu kho; file đã xuất bằng bản cũ không được tự động đổi ngược tên.

Kết quả: **343 kiểm tra đạt**. Build không lỗi/cảnh báo. File names-validation.json trong gói ghi các DWG bằng chứng và SHA-256.
