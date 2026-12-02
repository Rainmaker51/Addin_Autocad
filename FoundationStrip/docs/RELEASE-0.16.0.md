# FoundationStrip 0.16.0

## Phạm vi đã chốt

- Xuất chi tiết: bỏ số chi tiết mỗi hàng; mỗi nhóm (móng băng, dầm, chân thang, móng đơn, móng gạch) một hàng, cùng căn trái, thứ tự mã. Khoảng trống tính theo khung bao gồm chữ/dim, xuống hàng theo chiều cao lớn nhất. Không tạo hàng cho nhóm rỗng.
- Luôn giữ ghi chú có sẵn trong mẫu; bỏ expander/checkbox cọc tre. Không thêm ghi chú vào mẫu vốn không có.
- Không ghi DWG từ sự kiện async của cửa sổ xuất. Chỉ lưu thiết lập sau khi tạo xong, trở lại lệnh CAD; khóa tài liệu tại thao tác ghi/chèn. Lỗi xuất được ghi đầy đủ vào diagnostics.
- Sau khi Core hoàn tất, cập nhật/đóng cửa sổ và xử lý lỗi qua Dispatcher của chính cửa sổ; không phụ thuộc SynchronizationContext của AutoCAD hay luồng tiếp tục của Task.
- Kiểm tra móng đơn vát ngay tại dòng: H > dày chân > dày mép; kiểm tra B/L với cột và lót. MC-01 H=chân=mép=300 bị loại trước worker. Chọn tất cả hợp lệ bỏ qua dòng này.
- Trì hoãn refresh bảng tới khi kết thúc commit ô/dòng để tránh lỗi CollectionView đang EditItem.
- Không tạo thêm trục hoặc dim trục khi Áp dụng; trục đã nhận vẫn dùng cho preview, bắt điểm và bố trí.
- Di chuyển: điểm gốc → chọn thêm đối tượng CAD (Enter bỏ qua) → điểm đích. Hình móng và các ghi chú được quản lý tự đi cùng, không dịch hai lần khi quét trùng. Hủy trước điểm đích không thay đổi DWG. Cập nhật chữ ký nguồn đã đi cùng.
- Block hình giữ ghi chú/dim/bảng bên ngoài. Điểm chèn mới mặc định gần giao trục dưới trái; đổi điểm chèn không thay đổi vị trí hình, kể cả các bản COPY dùng chung định nghĩa.
- Kết nối lại: chọn đúng block gốc sau native MOVE, chỉ tịnh tiến trên WCS XY. Không tự nhận COPY, xoay/scale hoặc bản đã explode.
- Nhãn được đồng bộ theo handle sau lệnh CAD/Undo/Redo khi UI đã kết thúc nhập, kể cả khi chữ được đưa đi xa. Không tự đưa nhãn về mặc định hoặc tự zoom theo nhãn xa.
- Khôi phục riêng nhãn, dim, bảng hoặc tất cả: tạo lại đối tượng mất; đối tượng còn liên kết đưa về vị trí mặc định theo vị trí mặt bằng hiện tại, không dựng lại hình móng. Không suy đoán liên kết từ chữ gần nhau. Với đối tượng đã đổi kiểu, dừng và yêu cầu xử lý liên kết.
- Chấm/grip giữa cấu kiện chỉ vẽ và bắt khi đã chọn. Bổ sung bắt điểm mép, trung điểm, tâm cột/cổ móng và hình chiếu vào cạnh của móng đơn/dầm.
- Lót dầm: giữ phạm vi riêng của dầm ngoài biên; chỉ cắt nhô tại đầu tiếp giáp từ phía trong móng lệch, tránh áp nửa mặt phẳng vô hạn làm mất toàn bộ lớp lót ngoài biên. Nét vát chỉ cắt phần bị che, giữ các đoạn còn thấy.

## Kiểm chứng và giới hạn

Kết quả thực tế được ghi trong manifest/validation của gói bàn giao. Không coi build thành công là nghiệm thu toàn luồng GUI. Native tests chỉ dùng DWG tự tạo, mẫu kho được sao chép và kiểm tra hash. Không sửa kho QA, kho mẫu kết cấu, DWG công trình hoặc dữ liệu khôi phục phiên trước. Manager/catalog không tự cập nhật.

Đối tượng đã mất liên kết mà vẫn còn hình ngoài CAD cần chọn lại thủ công; bản này không dò theo tên/vị trí để đoán. Không hỗ trợ kết nối sau xoay, đổi tỷ lệ, explode hoặc chuyển sang DWG khác.

Khi di chuyển cùng hệ trục nguồn, chọn đủ các đối tượng trục đang liên kết hoặc bỏ chọn toàn bộ trục. Chọn một phần hệ trục bị chặn để tránh lưu tọa độ không đồng bộ. Với block nguồn phức tạp không xác minh được phép tịnh tiến, cần quét/cập nhật lại nguồn, không tự bỏ qua kiểm tra chữ ký.
