# BeamSlab 0.12.0

Dùng cùng StructuralDetails 0.8.1. Bao gồm các sửa lỗi của 0.11.0; không cần nạp lại bộ mẫu kho.

## Trục và phạm vi bố trí

- Nhận các đoạn trục hữu hạn từ CAD, kể cả trục cục bộ chỉ cắt một trục khác và các đoạn cùng tuyến có khoảng ngắt. Chỉ nối các đoạn chạm nhau trong dung sai hình học; không nối qua khoảng trống. Lưới kéo dài chỉ dùng nội bộ để sắp thứ tự/tính tọa độ, không thay cho nét nguồn.
- Preview đặt đầu trục ngay đầu–cuối đoạn đã nhận, không kéo xuyên nhà. Dim trục vẫn có đường dóng riêng phục vụ trình bày.
- Bố trí tự động theo đúng từng đoạn trục. Điểm cụt không tự kéo dài; tại giao thực vẫn vươn đến mép cột/dầm nối theo quy tắc hiện có. Khoảng ngắt không tạo nhịp dầm; các phần tự động rời được tách nhóm tuyến.
- Khi có bao sàn đã khai báo, chỉ giữ phần tự động có toàn bộ bề rộng dầm nằm trong vùng bao. Không dựng bao lồi thay vùng lõm. Phần tự động chưa chỉnh ngoài vùng bị bỏ khi bố trí lại. Dầm thủ công và dầm đã chỉnh riêng giữ nguyên; dầm chỉnh riêng ngoài bao có cảnh báo. Không tự dịch chuyển tim dầm để ép vừa đường bao.

## Tên trục và cột

- Nguồn CAD → Quản lý / sửa tên trục: bảng tên và đầu–cuối từng đoạn, chọn dòng tô sáng đoạn tương ứng. Sửa một đoạn áp dụng cùng tên cho các đoạn cùng tuyến. Lưu theo mặt bằng, cập nhật mô tả trục của dầm và tên trục xuất chi tiết.
- Nguồn CAD → Nhận tên trục từ ATT: quét block có ATT, chọn tag chứa tên, đặt dung sai ghép từ điểm chèn block tới đầu trục. Hỗ trợ block lồng, tên có dấu nháy và chữ/số; nhớ tag đã chọn. Hai đầu khác tên/nhiều trục gần như nhau được báo và đánh dấu cần đối chiếu trên preview/bảng, không đoán.
- Giữ tên sửa tay theo tuyến hình học khi đọc lại; nếu tên CAD khác thì bảng đối chiếu cho chọn giữ tên hoặc lấy tên CAD từng tuyến. Trục mới/chuyển tuyến không khớp cần xác nhận lại. Không tự đổi tên nền CAD.
- Nguồn CAD → Quét bổ sung cột: giữ cột đã nhận, cập nhật nguồn quét lại và thêm nguồn mới. Ghi nhận nguồn theo handle và nhóm nét bao; giữ kích thước/góc xoay qua hình học thực. Đối tượng khác nhưng cùng biên không nhân đôi, chồng biên khác thì báo và chưa thêm. Không bố trí lại hoặc di chuyển dầm.
- Dữ liệu cột cũ chưa có nguồn riêng từng tiết diện được đọc lại các nguồn đã lưu một lần để lập bản đồ nguồn. Nguồn cũ mất cần chọn lại, không tự xóa cột im lặng.

## Thể hiện và xuất chi tiết

- Hai lựa chọn độc lập: **Mã và tiết diện dầm chính**, **Mã và tiết diện dầm phụ**. Lưu theo mặt bằng, áp dụng nhãn preview/CAD và nhãn lặp. Mặt bằng cũ từng tắt toàn bộ nhãn giữ trạng thái tắt cả hai.
- Chi tiết dầm **chỉ dùng block trục của mẫu kho**. Bỏ bước thay bằng block CAD và bỏ nút chọn block thay thế của 0.11.0. Tên điền từ preview tại các đoạn trục thực; không tự tạo tên ở giao kéo dài ảo. Mốc tính hình học gối/cột giữ cơ chế hiện tại để không thay đổi loại dầm tương đương.
- Sửa phạm vi WorkingDatabase cho toàn bộ xuất DWG riêng và khôi phục trước khi đóng database tạm, cả khi lỗi. Kiểm tra xung đột mọi chi tiết trước khi clone vào bản vẽ chính. Xuất riêng không ghi cả metadata mặt bằng vào DWG chính; lựa chọn xuất giữ trong bản nháp phiên làm việc.
- Kiểm tra trước–sau layer (màu/khóa/ẩn/đóng băng/nét/in), TextStyle, DimStyle, layer/style hiện hành và các đối tượng Model trên fixture làm bản vẽ chính. Bao gồm xung đột trước khi chèn, xuất riêng, xuất có khung và lỗi xuất. Giữ FIELD, bố cục và cơ chế file đích an toàn của 0.11.0.

Kết quả kiểm thử và ảnh nằm trong validation/manifest của gói. Chưa nghiệm thu thao tác chuột toàn luồng trên DWG công trình; candidate chưa tự kích hoạt trong Manager. Với mặt bằng cũ đã bị nhận trục kéo dài, chạy **Cập nhật trục** hoặc quét nhận lại rồi đối chiếu tên. Bấm **Bố trí tự động** để cập nhật các dầm tự động chưa chỉnh; dầm đã chỉnh không tự bị thay.
