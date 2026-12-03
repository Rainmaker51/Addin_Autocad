# BeamSlab 0.3.2

Sửa danh sách Quản lý loại tích lũy nhiều dòng **Dầm 220×450** sau các lần chỉnh sửa, sao chép bản nháp và mở DWG. Nguyên nhân là danh sách có sẵn một phần tử mặc định từ constructor và bộ đọc JSON thêm phần tử đã lưu vào danh sách đó.

- Đọc danh sách loại bằng chế độ thay thế danh sách đã khởi tạo. Tạo bản sao dữ liệu nhiều lần giữ nguyên số loại và ID.
- Khi đọc dữ liệu cũ, các định nghĩa trùng đúng tên mặc định **Dầm 220×450**, B=220 và H=450 được hợp về một loại. Ưu tiên ID đang được dầm sử dụng, chuyển các liên kết còn lại về loại đó. Loại người dùng đặt tên khác tiếp tục giữ ID dù có cùng tiết diện.
- Nếu dữ liệu chưa có danh sách loại hoặc danh sách rỗng, tạo một loại mặc định để có thể tiếp tục vẽ.

Đạt 46 điều kiện kiểm tra trong Core Console/WPF. Bổ sung kiểm tra sao chép liên tiếp 20 lần, đọc dữ liệu cũ có loại mặc định trùng và liên kết dầm, giữ loại người dùng đặt tên riêng và đọc dữ liệu thiếu danh sách loại.

Bản sửa áp dụng khi đọc hoặc chỉnh bản nháp. Lưu mặt bằng và lưu DWG để ghi danh sách đã được sửa. Chưa nghiệm thu thao tác cập nhật qua Manager trên DWG của người dùng.
