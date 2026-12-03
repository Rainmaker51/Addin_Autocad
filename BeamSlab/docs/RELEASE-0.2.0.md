# BeamSlab 0.2.0

- Khi vẽ dầm trên preview, chọn điểm đầu, đưa chuột theo hướng rồi nhập chiều dài mm và Enter. Backspace sửa số, Esc thoát vẽ. Chọn grip đầu/cuối rồi đưa hướng và nhập khoảng kéo thêm. Bắt điểm bổ sung giao trục và sửa cách chiếu điểm lên cung.
- Nhãn dầm chứa mã, tiết diện các đoạn và tổng chiều dài theo tim. Nhãn sàn chứa mã, cốt mặt trên và chiều dày. Preview và CAD dùng cùng cách ghi.
- Bố trí tự động có hộp chọn loại dầm biên và giữa, khoảng cách từ trục đến mép cột theo X/Y, cốt và chiều dày sàn mặc định, lựa chọn bố trí lại dầm đã chỉnh riêng và nút lấy biên CAD.
- Biên sàn tự sinh cập nhật theo đường bao dầm tự động khi chỉnh dầm. Ô chờ được trừ khỏi phần tô sàn và nhãn sàn được đặt trong vùng còn lại.

Khoảng cách mép cột mặc định của dữ liệu mới là 0 mm theo quy tắc đã chốt trước, có thể nhập 110 mm hoặc giá trị thực trong hộp bố trí. Gói ứng viên cần kiểm tra thao tác chuột trong AutoCAD với các tình huống công trình. Các đề xuất menu Thể hiện, ký hiệu/dim trục và hộp chọn loại đầy đủ ở SPEC vẫn đang chờ triển khai.

Kiểm chứng bản ứng viên đạt 32 điều kiện trong Core Console, gồm phép nhập chiều dài, nhãn, loại dầm biên/giữa và biên sàn cập nhật khi dời dầm bao. Biên tự động dùng bao lồi của nhóm dầm trên lưới. Mặt bằng lõm hoặc các đoạn biên đã xóa cần đường bao riêng và kiểm tra lại trước khi áp dụng.
