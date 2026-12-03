# BeamSlab 0.7.0 — triển khai từ cụm CAD mẫu

Dùng cùng StructuralDetails 0.5.0. Dầm phụ chỉ xuất mặt cắt; dầm chính xuất hình dọc và đầy đủ các mặt cắt theo tổ hợp số hiệu gia cường. Cách xuất được khóa theo Chính/Phụ. Chỉ xuất một chiều; thay đổi thì xuất lại, không có lệnh cập nhật chi tiết trong menu.

## Quy tắc đã thống nhất

- Đợt này b=220 mm; dầm chính thẳng, H/cốt đồng nhất. Tai sàn dầm chính giữ hình mẫu.
- Nhịp tim–tim từ mặt bằng. Gối lấy từ dầm đỡ hiện có, thiếu thì 220 và sửa được từng gối. Gối chung giữa hai nhịp phải cùng kích thước.
- Công xôn đo từ tim gối ngoài cùng đến đầu bê tông theo mặt bằng; 0 nghĩa là không có. Tự nhận đầu thừa ngoài mép gối và cho sửa trước khi xuất.
- A: nhịp tim–tim >=3000; q=ceil((L thông thủy/4)/100)*100, từ mép gối. Thông thủy trừ nửa gối trái và nửa gối phải. Vùng q dùng a150, giữa a200. Ví dụ 4500/220/220 cho q=1100.
- B: nhịp tim–tim <3000; gia cường xuyên nhịp, đai a150 suốt phần thông thủy. Các đoạn gia cường tiếp giáp qua gối được hợp thành thanh: ABA/ABBA xuyên chuỗi B, BBB xuyên toàn tuyến.
- C: đai a150; gia cường từ đầu công xôn, qua gối, vào A theo q hoặc xuyên các B tới vùng A tiếp theo/đầu còn lại.
- Thép chủ số 1 và 2 giữ số. Gia cường đánh từ 3 theo trái–phải; cùng DK, dạng neo và kích thước dùng lại số, kể cả đảo đầu thanh một neo. Không đánh số theo tổng chiều dài đơn thuần.
- Giữ 3 thanh dưới, 2 trên, 1 gia cường; DK chủ/gia cường FIELD từ DK block tên dầm. Cốt từ COS; tên/số lượng từ TCK/SL. Đai giữ DK mẫu.
- Mặt cắt phân theo số hiệu gia cường và bước đai; cùng cấu tạo dùng chung mặt cắt, dấu cắt lặp tại các vị trí tương ứng.

## Cơ chế mẫu

StructuralDetails đăng ký các cụm thân, thép chủ, gia cường thẳng/neo, gối/trục, dim nhịp/tổng, đai kèm dim, mặt cắt và dấu cắt. Đầu ra sao chép/co kéo đối tượng nguồn, giữ layer/block/style và sửa tham chiếu FIELD vào đúng cụm mới. Không vẽ lại hình dọc bằng primitive mới. Mẫu gốc và các revision kho cũ không bị ghi đè.

Một bộ nguồn b220 dùng lại cho 1–100 nhịp, thay vì mẫu riêng cho từng chuỗi A/B/C. Đã kiểm tra mọi tổ hợp A/B và bốn dạng đầu công xôn cho 1–8 nhịp; giới hạn 100 bảo vệ kích thước batch, chưa kiểm tra trực quan mọi cấu hình dài.

Dầm phụ giữ block động QA_KH_DAM hiển thị, đổi CAO DAM và trạng thái KH-1…KH-7, giữ b theo mẫu. Tai theo các trạng thái block nguồn; không dựng tai tùy ý từ cốt/dày sàn mặt bằng. Chọn lại mẫu revision mới nếu mặt bằng đang pin mẫu cũ.

## Dùng bản mới

1. Cập nhật đúng hai mục BeamSlab/StructuralDetails hiện có bằng Manager; không sửa catalog hay _Installed.
2. Trong StructuralDetails, chọn kho riêng; nạp mặt cắt từ `Mau dam.dwg`, nạp dầm chính đầy đủ từ `Mau dam co Cong Xon.dwg`. Bản đăng ký có proof CAD/FIELD trước khi xuất kho.
3. BeamSlab: Đọc lại mẫu, chọn mẫu mới nếu còn pin cũ; kiểm tra Nhịp/gối và công xôn, xuất rồi chọn điểm đặt.

Kiểm tra tự động dùng bản sao DWG, có worker, lưu/mở/chèn và đổi DK/COS. Ảnh trích xuất đường/text không thay plot gốc; nghiệm thu chuột qua Manager và AutoCAD GUI được ghi riêng, không suy ra từ Core Console.
