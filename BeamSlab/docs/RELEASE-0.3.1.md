# BeamSlab 0.3.1

- Sửa đầu dầm tự động ở biên ngoài còn dừng tại giao trục khi mép cột làm dầm bao nhô ra. Đầu tuyến nay tới mép ngoài của dầm bao giao, theo phương pháp chiếu lên pháp tuyến trục ngang qua. Các dầm góc có phạm vi giao nhau và ô sàn nhỏ do khe ở góc được loại bỏ.
- Mặt bằng mới dùng khoảng cách từ trục đến mép ngoài cột X/Y mặc định 110 mm. Cho nhập giá trị khác trong hộp Bố trí tự động. Mặt bằng đã lưu tiếp tục dùng giá trị đã lưu.
- Khóa tuyến tự động vẫn lấy theo hai giao điểm trục nguồn để giữ ID và mã khi bố trí lại. Dầm chỉnh riêng vẫn được giữ theo lựa chọn hiện tại.

Để cập nhật mặt bằng cũ, mở **Bố trí tự động**, kiểm tra X/Y rồi **Bố trí trên preview** và kiểm tra các góc trước khi **Áp dụng vào CAD**. Nếu các dầm biên đã chỉnh riêng cần tạo lại, chọn **Bố trí lại cả dầm đã chỉnh riêng** để các đoạn tự động đó được tính lại.

Kiểm tra đạt 42 điều kiện trong AutoCAD Core Console và render WPF, bao gồm khoảng mặc định, góc giao dầm bao với mép cột 110 mm và loại biên khác loại giữa, số ô kín và giữ ID khi chạy lại. Chưa kiểm tra thao tác chuột/Ribbon qua Manager trên DWG của người dùng.

Các yêu cầu đổi cơ chế Áp dụng theo Móng băng vẫn được ghi trong SPEC cho đợt triển khai tiếp.
