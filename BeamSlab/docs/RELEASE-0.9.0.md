# BeamSlab 0.9.0

Bản điều chỉnh theo thống nhất, dùng với StructuralDetails 0.7.0. Dữ liệu mặt bằng và cấu hình được lưu trong DWG hiện tại; cần lưu DWG sau khi cập nhật.

- Gối cột lấy từ layer cột và tiết diện thực. Giữ trục theo lưới, lưu riêng độ lệch tâm cột để tính đúng mép gối, thông thủy, L/4 và thân dầm. Giao dầm phụ không tự tạo gối ở đầu công xôn. Chỉ ghi tên trục có thật; bỏ trục giả ở đầu tự do.
- **Quản lý mặt bằng → Danh sách / thông tin tầng**: nhập số tầng, cao độ và chiều dày mặc định; tên tự tạo `Mặt bằng 1`, `Mặt bằng 2`… Chuyển tầng có lựa chọn lưu, bỏ thay đổi hoặc ở lại. Dầm theo cốt chung được cập nhật; dầm chỉnh cốt riêng được giữ.
- Tuyến dầm giữ Group riêng. Những tuyến tương đương về vai trò, tiết diện, chiều dài, gối cột, công xôn, cốt và cấu hình thép dùng chung mã `D1-1`, `D1-2`… Vị trí dầm phụ giao không tạo loại mới. Xét tương đương khi đảo chiều. Giữ mã đã cấp; **Đánh số lại** chỉ chạy khi được chọn. Có **Tách loại riêng / gộp loại** và sửa mã cho một loại.
- Chi tiết xuất một bản cho mỗi loại và cộng số lượng các tuyến. Cấu hình xuất của loại áp dụng cho các tuyến chung mã. Nhãn đặt ở trung điểm theo chiều dài toàn tuyến, dịch Y +150; giữ vị trí nhãn đã chỉnh.
- **Gộp / Tách → Tách theo dầm giao**: chọn đúng hai đoạn, chọn tách dầm thứ nhất, thứ hai hoặc cả hai. Tách tại giao thực, giữ Group và loại dầm; không tự tạo gối hoặc trục.
- **Xuất → Cấu hình block mặt bằng**: chọn mẫu dầm chính, dầm phụ và ký hiệu sàn từ kho chi tiết. Chọn ba layer tương ứng tại **Tài nguyên CAD**. **Xuất block dầm / ký hiệu sàn** xuất các đối tượng đang chọn, hoặc toàn bộ khi không chọn.
- Tag dầm giữ tên block, kiểu chữ, ATT và FIELD của mẫu. Điền TCK, TD theo cm, CD theo mm và DK mặc định 20 cho dầm chính / 18 cho dầm phụ; có chỉnh DK riêng. Giữ dữ liệu trên layer không in của mẫu. Hai vai trò dùng layer chèn riêng.
- Sàn liền nhau cùng cốt dùng chung một ký hiệu cao độ. Sàn khác cốt hoặc không liền nhau tách riêng. Trong nhóm cùng cốt nhưng khác chiều dày, mỗi chiều dày có ký hiệu riêng và chỉ một ký hiệu hiện cao độ. Dùng vị trí nhãn đã chỉnh hoặc điểm nằm trong ô đại diện. Cốt định dạng `+3.900`. Giữ trạng thái động KH_MBKC và tỷ lệ mẫu.
- **Xuất → Chọn khung / vùng trình bày**: chọn block khung và RECTANG bốn đỉnh trong khung. Bản chụp khung và vùng được lưu trong DWG. Dầm chính 1 cột × 2 hàng; dầm phụ 3 cột × 2 hàng, trái sang phải rồi xuống hàng; hai nhóm dùng khung riêng. Kẻ viền và phân ô bằng layer nét khuất đã chọn.
- **Cấu hình khung / tỷ lệ**: lề, khoảng cách, chiều xếp khung và tỷ lệ chung mỗi nhóm. Sau khi tạo chi tiết có xem trước số khung / ô và kiểm tra kích thước thực. Một bộ chi tiết gồm hình dọc và toàn bộ mặt cắt luôn nằm trong một ô; không tự thu nhỏ từng dầm. Thiếu chỗ phải chỉnh tỷ lệ nhóm hoặc khung.

Xuất tag và chi tiết là một chiều. Nguồn mẫu, các block và FIELD được sao chép; không đọc ngược chỉnh sửa của chi tiết về mặt bằng. Xung đột định nghĩa tài nguyên cùng tên vẫn được báo trước, không tự ghi đè hoặc đổi tên.

Giữ các sửa đã có: đai giữa dim; dấu ngắt thép ở mỗi đầu tự do; nét cắt cột trên/dưới; thép chủ dưới; mặt cắt cách đều; dim mép ngoài và dim H phải; chọn preview cuộn đúng dòng; sàn đáy dầm lấy đáy cao nhất của dầm bao cộng chiều dày; dầm theo tường chạy qua cửa đến dầm chặn; khôi phục hình theo preview; gốc block theo lưới.

Giới hạn hiện tại: dầm chính thẳng b220, H/cốt đồng nhất; H >700 tiếp tục kéo mẫu hiện hành. Bộ tiết diện đổi dọc tuyến và các bố trí 3/2, 2/3, 3/3 chờ mẫu bổ sung, không khai báo đã có cấu tạo mới. Khung trình bày cần RECTANG song song WCS X/Y. Kiểm thử native và render WPF không thay thế nghiệm thu chuột toàn luồng Manager trong AutoCAD đang dùng.
