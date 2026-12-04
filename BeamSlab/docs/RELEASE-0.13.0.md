# BeamSlab 0.13.0 — sửa bố trí tự động theo dữ liệu công trình

- **Dung sai biên sàn mặc định 1 mm**, nhập trực tiếp trong bảng **Bố trí tự động** và lưu riêng từng mặt bằng. Mặt bằng cũ chưa có thông số cũng nhận 1 mm. Cho nhập 0 để kiểm tra biên nghiêm ngặt. Không chấp nhận số âm hoặc không hữu hạn.
- Kiểm tra phần dầm ngoài bao theo khoảng cách hình học; không dùng diện tích sai số cố định thay cho khoảng cách. Giữ dầm biên khi bao lệch nhỏ trong dung sai, vẫn cắt dầm ngoài phạm vi thật, giữ phạm vi lõm. Không sửa đường bao CAD nguồn.
- Khi dò sàn, bỏ đảo hình học có toàn bộ bề rộng trong dung sai. Không sửa cốt/chiều dày hoặc co biên các ô sàn hợp lệ. Khắc phục các dải 0,06–0,12 mm bị tạo mã ngay trên dầm trong dữ liệu đối chiếu.
- Không dùng phần đuôi trình bày của trục để tạo dầm: giới hạn theo các giao hữu hạn/cột trên chính tuyến. Với đoạn cục bộ chỉ có một giao, giữ đầu CAD trong phạm vi hệ kết cấu; không kéo sang trục thứ hai. Giữ nguyên hình học và tên trục nguồn.
- Bỏ các nhóm dầm tự động nằm hoàn toàn trong thân dầm khác; không dùng dầm tường tự động cũ làm lý do xóa dầm theo trục ở lượt mới. Giữ dầm thủ công/đã chỉnh riêng theo cơ chế cũ.
- Đoạn nhận dạng tường ngắn hơn `max(400, 2 × B_dầm)` mm được đánh dấu đoạn ngắn/đoạn hồi để người dùng kiểm tra; không tự kéo thành dầm dài qua các gối xa. Đây là điều kiện nhận dạng, không kết luận thiết kế kết cấu.
- Tường đã nằm hoàn toàn trong bề rộng dầm hiện có không sinh thêm dầm. Tuyến sát/chồng thân dầm nhưng chưa được đỡ đầy đủ được cảnh báo để duyệt; không tự sinh dầm chồng hoặc tự dịch dầm chính.
- Chọn gối gần đúng đầu tuyến thay vì cho tuyến tường khác ghi đè gối đã tìm được vô điều kiện. Giữ trường hợp nối dầm tường với dầm tường và nối qua cửa khi hệ đỡ xác định được.
- Kiểm tra liên kết gối trên hình học cuối sau giới hạn bao; không giữ dầm tường tự động mất gối và các dầm phụ thuộc nó. Cảnh báo phân biệt đoạn hồi, sát/chồng dầm, cắt bởi bao và thiếu gối đầu/cuối; vị trí hiển thị gọn theo mm.
- Giữ mã và nhóm tuyến khi thay đổi cách cắt biên làm đổi khóa đoạn; bố trí lặp lại không sinh thêm dầm hoặc đổi nhóm vô cớ. Bù sai số số thực ở đầu đoạn trục hữu hạn.

## Kiểm tra và sử dụng

Build .NET Framework 4.8 / AutoCAD 2021; kiểm tra domain và AutoCAD Core Console, gồm phát lại JSON chụp từ **Mặt bằng 1 đang mở**. Fixture riêng không ghi vào DWG công trình. Kết quả/ảnh trong `validation` của gói; phiên CAD đang mở vẫn dùng DLL cũ cho đến khi người dùng chuyển bản.

Sau khi chuyển sang 0.13.0, mở mặt bằng, kiểm tra **Dung sai biên sàn = 1**, bấm **Bố trí trên preview**, đối chiếu các tuyến cảnh báo rồi mới **Áp dụng vào CAD**. Các dầm đã chỉnh riêng vẫn được giữ trừ khi chọn bố trí lại chúng. Không cần nhận lại trục nếu dữ liệu nguồn không thay đổi.

Bản này giữ StructuralDetails 0.8.1. Gói candidate không tự đổi catalog hoặc nạp đè DLL đang chạy. Nghiệm thu thao tác chuột trên phiên CAD thật sau chuyển bản còn cần người dùng đối chiếu; không coi cảnh báo nhận dạng là kết luận thiết kế.

Kết quả cuối: **212 kiểm tra đạt**, build không lỗi/cảnh báo. File layout-validation.json trong gói ghi số lượng trước/sau và SHA-256 của dữ liệu phát lại. Di chuột lên dòng trạng thái để xem toàn bộ cảnh báo bố trí.
