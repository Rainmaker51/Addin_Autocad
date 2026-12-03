# BeamSlab 0.6.0

## Mặt bằng

- Dầm lệch cốt chung có màu tô nâu nhẹ, trạng thái cảnh báo và số lượng trong dòng thông báo. Lệnh áp cốt chung chỉ tác động dầm được chọn.
- Cột Chính/Phụ sửa trực tiếp trong bảng, lưu override theo tuyến, giữ khi bố trí lại. Mặc định dầm chạy dọc trục là chính, dầm còn lại là phụ. CSV có cùng cột; không có DK ở bảng mặt bằng.
- Đánh số theo lệnh riêng: chính X trên xuống, chính Y trái sang, phụ B giảm rồi H giảm, theo hàng trên xuống/trái sang. Không tự đổi mã khi chỉnh hình.
- Bấm grip giữa, chọn hướng rồi nhập mm để di chuyển toàn tuyến, giữ kích thước và chiều dài. Kéo trực tiếp vẫn được giữ. Bắt trung điểm và vuông góc có chỉ báo; vuông góc tính theo điểm đầu thao tác.

## Chi tiết qua StructuralDetails

- Xuất → Xuất chi tiết dầm / Cập nhật chi tiết dầm. Phải lưu mặt bằng trước khi xuất. Bảng theo mã, Chính/Phụ, cách xuất, hình mặt cắt nhỏ 60×30 trên nền trong suốt, B/H/L/cốt/DK chung, bước đai gối/giữa, gối mặc định 220 và độ vươn tai.
- Mẫu lấy từ kho riêng theo LibraryId/TemplateId/revision/hash. Hai họ thuộc category beam-slab, tách khỏi dầm móng để FoundationStrip cũ không tự chọn nhầm.
- Phụ xuất một mặt cắt đại diện theo chiều dài chiếm ưu thế, cho chọn dạng khác và đảo trái/phải. Tai lấy cốt/chiều dày sàn thực; chiều dày không ghi dim. Bề rộng tai là quy cách trình bày và cho sửa. Nếu B/H/cốt thay đổi dọc tuyến phải xác nhận dùng một mặt cắt.
- Chính mặc định chi tiết dọc. Nhận các nhịp/gối từ trục và dầm đỡ; cho sửa bảng nhịp/gối. Chưa có kích thước gối thì 220. L toàn dầm tính mép ngoài–mép ngoài. Nhịp là tim–tim. Gia cường tính ceil((L/4)/100)×100, đo từ tim gối. Nhịp dưới 3000 dùng gia cường suốt. Hợp các đoạn gia cường cùng DK/lớp/cốt liên tục qua gối. Vùng đai tăng cường dùng cùng phạm vi; bước đai cho sửa.
- Khung chi tiết có chiều đứng dầm theo từng nhịp, ký hiệu gối/trục, kích thước từng nhịp/tổng, thép liên tục và gia cường, vùng đai, mặt cắt nhịp/gối. Chiều cao, phần neo đầu và lớp bảo vệ đi theo mẫu.
- Worker Core Console chạy nền, có dừng xuất. Chỉ chèn sau khi toàn bộ batch hoàn tất; hủy không chèn một phần. Chèn/cập nhật theo ID mặt bằng+tuyến và giữ vị trí block. Định nghĩa được chuẩn hóa gốc để đổi mẫu không làm chi tiết nhảy vị trí.
- Giữ các FIELD nội bộ của cụm nguồn; các thanh/đai mới có FIELD tới hình học/kích thước và ATT tên, số lượng, DK. Kiểm tra Evaluate và giữ trường sau lưu/mở/chèn; không làm phẳng thành chữ.

## Phạm vi thực tế

Đường bao tai được dựng từ thông số khi xuất/cập nhật; block động gốc vẫn được giữ làm driver. Kéo grip thủ công trong CAD không tự chạy lại toàn bộ bộ dựng tai/thép: dùng tham số xuất/cập nhật để đồng bộ cụm. Chi tiết dọc dầm cong chưa có mẫu chuyên dụng; bảng báo để chuyển sang mặt cắt. Các quy tắc neo/bố trí đang dùng cấu tạo mẫu được cung cấp, không thực hiện thiết kế chịu lực.

Ảnh WPF và dữ liệu fixture không thay nghiệm thu luồng chuột/Ribbon trên bản vẽ công trình. Manifest ghi đúng kiểm thử, source patch và hash. Candidate chưa tự kích hoạt trong Manager.
