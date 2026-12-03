# BeamSlab 0.4.0

Tổng hợp đợt triển khai các yêu cầu đã ghi nhận sau 0.3.2.

## Giao diện và preview

- Các menu lệnh có hàng gọn, chữ căn trái và một viền chung như Móng băng. Nền tối Axis, có trạng thái trỏ/chọn, đóng khi chọn lệnh, bấm ngoài hoặc Esc.
- **Vẽ Dầm** và **Lấy tuyến CAD** mở hộp tìm loại theo tên/kích thước, danh sách loại, mặt cắt B×H, chọn tim/mép và hình hướng tuyến. Có **Tạo loại mới**. Vẽ dầm cho chọn vẽ trên preview hoặc chọn điểm CAD. Lấy tuyến CAD chọn loại trước rồi chọn Line/ARC/polyline.
- Chọn cấu kiện có viền, nhãn và grip vàng, phần tô nhẹ. Khung **Tiết diện đang chọn** ở góc dưới trái thể hiện dầm và sàn tiếp giáp thực tế, chiều dày và cốt hai phía. Khi một dầm đi qua nhiều dạng mặt cắt, hiện các dạng và khoảng chiều dài tương ứng. Các khoảng nằm trong nút giao dầm được bỏ qua khi lấy mặt cắt điển hình.
- Màu tô sàn có độ đục khoảng 25%. Nét nền CAD màu hiện trạng được vẽ phía trên phần tô để nhìn rõ qua sàn.

## Áp dụng vào CAD và Khôi phục

- Áp dụng lại tái sử dụng block và định nghĩa hình học gốc của mặt bằng. Nhãn, nhãn lặp và bảng được ghi riêng trong Model, liên kết theo ID/vai trò. Giữ vị trí, góc xoay và định dạng nhãn khi cập nhật nội dung. Thay tỷ lệ cập nhật chiều cao chữ.
- Bảo toàn ByBlock khi nhóm hình tương ứng đang dùng màu ByBlock. Kiểm tra revision dữ liệu, nguồn trục/nền và cấu hình tài nguyên trước khi ghi. Giao dịch lỗi trả lại cả dữ liệu và đầu ra cũ.
- **Kết nối lại mặt bằng** chọn đúng block gốc sau MOVE, phân biệt COPY, kiểm tra xoay/tỷ lệ và sự đồng bộ của nguồn trục/nền.
- **Chọn điểm chèn block** bù vị trí đối tượng trong định nghĩa và các reference để hình giữ nguyên tọa độ.
- **Nhãn / ghi chú về mặc định**, **Bảng về mặc định**, **Tất cả nhãn / bảng** đưa phần còn liên kết về vị trí mặc định và tạo lại phần bị mất.
- **Khôi phục hình** dựng lại từ dữ liệu mặt bằng sau xác nhận. **Xóa toàn bộ để làm lại** xóa cấu kiện và đầu ra của mặt bằng đang mở, giữ trục, nền, loại và tài nguyên.
- **Di chuyển mặt bằng** có điểm gốc, quét chọn thêm và điểm đích. Hình, nhãn, bảng và liên kết cập nhật trong một giao dịch.

## Trục và dữ liệu cũ

- Quét trục trong block nội bộ và block lồng, nhận tên ATT. Lưu layer đã quét và chữ ký nguồn. **Cập nhật trục** đọc lại các nét/tên hiện hành trong block, phát hiện nguồn bị sửa/xóa trước khi áp dụng.
- **Chọn lưới trục** đọc ID và dữ liệu lưới Axis. Kiểm tra phiên bản dữ liệu và các nét nguồn thực. Hộp quét có **Kiểm tra nhận trục**.
- Khi áp dụng dữ liệu 0.3.x còn nhãn trong block, chuyển nhãn/bảng sang Model theo thứ tự phát sinh đã lưu của cấu kiện, giữ block hình học. Nếu số lượng nhãn trong block cũ đã bị sửa, báo để dùng Khôi phục hình.
- Với bản vẽ cũ chưa có chữ ký nguồn, quét/cập nhật lại trục và chọn lại nền một lần để thiết lập kiểm tra nguồn mới.

## Kiểm chứng

Build AutoCAD 2021 x64/net48. Kiểm tra Core Console dùng DWG fixture tự tạo, gồm nhiều dạng mặt cắt dầm–sàn, hộp chọn loại, nguồn block/ATT và lưới Axis, giữ block gốc, định dạng nhãn, khôi phục nhãn/bảng, đổi điểm chèn, MOVE, từ chối COPY, rollback và lưu/mở lại DWG. Có render Palette, hộp Thể hiện và hộp Lấy tuyến CAD.

Chưa nghiệm thu toàn luồng chuột/Ribbon qua Manager và nguồn kho thật trên DWG công trình. Manifest trong gói ghi kết quả và hash của bằng chứng. Gói là ứng viên trong khu phát triển.
