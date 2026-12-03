# BeamSlab 0.5.0

## Các điều chỉnh đã triển khai

- Preview tiết diện rộng 240 px, cao tối đa 245 px, mỗi hình cao 135 px, có thu gọn và cuộn. Dầm và sàn dùng chung hệ cao độ; hợp đường bao bê tông để không vẽ lại nét giao nội bộ. Giữ nhiều dạng mặt cắt và phạm vi tương ứng dọc dầm. Nếu sàn thực sự tách khỏi dầm theo dữ liệu, hiện thông báo kiểm tra cốt.
- Giao nét dầm cùng cốt mặt trên dựa trên vật liệu hai phía cạnh. Giao thẳng/cung tính bằng giao điểm giải tích; giữ đường cong khi preview/xuất. Nút cùng cốt bỏ cả nét liền lẫn nét khuất trong nút, giữ đường bao ngoài. Góc L/cong–thẳng có miếng nối theo giao các mép offset để không còn bậc/rãnh ở góc ngoài. Góc nhọn giới hạn tìm giao trong 10 lần bề rộng lớn nhất; trường hợp vượt phạm vi cần xử lý tuyến.
- Sàn tự động dò từ khoang kín thực của dầm, không dùng đa giác lồi nối tắt biên. Biên sàn do người dùng chọn/vẽ vẫn được giữ. Kéo dầm làm hở khoang không được tự tạo cạnh chéo để bù kín.
- Xóa chọn (và phím Delete trên preview) xóa được sàn. Thêm lệnh Xóa ô sàn đang chọn. Xóa sàn không tính lại ngay, không lưu vùng cấm. Nhãn/cách thể hiện không tạo lại sàn; thao tác thay đổi hình học dầm và bố trí lại sẽ dò lại khoang kín, tạo sàn theo hình mới.
- Bỏ dầm ngăn giữa hai ô khác thông số: hợp thành một ô, cốt/chiều dày/loại lấy từ phần chồng lấn lớn nhất của các ô cũ. Nếu bằng diện tích, giữ ô xuất hiện trước trong dữ liệu. Đây là lựa chọn triển khai cho việc thống nhất thông số; không giữ ranh cốt cũ khi đã bỏ dầm ngăn.
- Ô chờ có nội dung riêng tùy sửa. Hatch chỉ nằm trong dải nhỏ cắt theo biên ô, phần rỗng để trống. Cho chọn cạnh và bề rộng. Mặc định cạnh số 1 theo thứ tự biên, bề rộng 150 mm, có thể sửa từng ô. Preview hiển thị hatch chéo trong dải; CAD dùng mẫu hatch đã chọn trong Tài nguyên CAD.
- Quét bổ sung nền CAD giữ đối tượng đã có theo handle, chỉ thêm đối tượng mới. Chọn lại nền thay tập nguồn; Cập nhật nền đọc lại nguồn còn tồn tại. Thay đổi/xóa nền không chặn Áp dụng CAD và không tự thay cấu kiện. Nguồn đồng thời dùng làm trục vẫn chịu kiểm tra trục.
- Bắt dầm mới trong khoảng 12 pixel, theo hướng đang vẽ; Tab đổi ứng viên, tắt Bắt điểm để vẽ tự do. Chỉ nhận dầm đích có phần thân giao nhau theo cao độ. Trên preview có dấu điểm bắt. Không tự đổi mã/gộp dầm khi nối.
- Chiều dài nhãn/bảng tính đến hai mép ngoài dầm đỡ, không cộng lần nữa nếu tuyến đã đến mép. Ví dụ tim–tim 5000, gối 220 hai đầu: L=5220. Giữ tuyến quản lý gốc; chiều dài phát triển tính riêng, các đầu chia nhịp thuộc cùng tuyến không cộng thêm phần nối nội bộ. Đầu tự do không kéo dài. Dầm cong tính phần nối theo cung. Chiều dài nhập chính xác giữ nguyên, lấy từ mép ngoài đầu xuất phát, không ép đổi để tới gối đích; hiện lời nhắc kiểm tra kết nối.
- Nhãn sàn: `S01 +3.9 S=120`. Nhãn dầm: `D02(22x45).L=4000`. Tiết diện dầm cm, chiều dài mm; bỏ hậu tố đơn vị, cốt bỏ số 0 thừa. Preview và CAD dùng cùng hàm tạo nhãn.

## Quản lý loại

Bố cục theo Móng băng: lọc Tất cả/Dầm/Sàn, tìm tên/kích thước, danh sách, mô tả, tạo từ cấu kiện/thông số, sửa, nhân bản, áp dụng cho cấu kiện chọn, cập nhật cùng loại, xóa chưa dùng, xuất loại chọn/toàn bộ JSON, nạp với giữ/thay/copy. Mỗi loại có ID; đổi loại giữ mã, tuyến, vị trí, phía lệch và cốt. Sửa định nghĩa chưa tự cập nhật kích thước đã vẽ. Loại đang dùng không xóa được; giữ ít nhất một loại dầm.

Loại lưu thông tin cấu tạo thép, thép dầm cao và tên/mẫu DWG đính kèm. JSON mang theo các thông tin này. Đây là thông tin cấu tạo gắn loại phục vụ nâng cấp xuất chi tiết; không có phép thiết kế thép hoặc engine xuất chi tiết mới trong đợt này. Chưa hỗ trợ nạp trực tiếp JSON schema của FoundationStrip.

## Kiểm chứng và giới hạn

Build AutoCAD 2021 x64 / net48. Bộ kiểm tra tự động dùng DWG fixture tự tạo: giao T/L/thập/xiên/cong, bảo toàn mép cong, góc L không gãy, nhãn, chiều dài 5220, bắt theo hướng, khác cốt, xóa/tái tạo sàn, hatch cục bộ, thư viện loại và các kiểm tra giữ block/nhãn/khôi phục cũ. Có ảnh `junctions.png`, `sections.png`, `type-manager.png`, `palette.png`, `type-picker.png` và `display.png` trong bằng chứng gói.

Chưa nghiệm thu toàn luồng chuột/Ribbon qua Manager hoặc DWG công trình. Các góc nhọn cực nhỏ, nhiều dầm cong lệch cốt chồng nhau và vùng khép kín rất hẹp cần nghiệm thu thêm. Bản gói là ứng viên trong `_Development`, không tự kích hoạt catalog hoặc sửa bản đang cài.
