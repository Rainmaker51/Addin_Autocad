# Đặt hàng loạt chi tiết vào DWG đang mở — 0.6.0

Trong bảng Móng băng, chọn **Xuất chi tiết**. Nguồn là bảng hiện tại sau khi kết thúc ô đang sửa, kể cả bản nháp chưa áp dụng. Chọn các cấu kiện cần xuất, nhập cao độ chung/riêng, số chi tiết mỗi hàng và khoảng trống giữa các chi tiết. Addin tạo và kiểm tra các chi tiết, sau đó yêu cầu chọn **góc trên bên trái trong Model của DWG đang mở**. Các chi tiết xếp sang phải rồi xuống hàng, có khoảng trống theo khung lớn nhất để không chồng nhau.

Mỗi móng/dầm là một block chi tiết riêng trong DWG hiện hành, tỷ lệ chèn 1 theo đúng mẫu. Block chứa hình học, kích thước, hatch, các block thép động, ATT và FIELD. Không có bước chọn thư mục xuất cho người dùng. Lưu DWG để giữ toàn bộ kết quả. Undo CAD hoàn tác đợt đặt. Xuất thêm tạo một đợt mới, không thay chi tiết đã có.

Chọn file `Mau Ket cau mong.dwg` đã duyệt. Hai mẫu cân/lệch được hiệu chuẩn theo SHA256 `D52AA60407A0F2CFA9E1B65A368DB05785DDC2DD3537AA61096D5BE686B8414C`. File khác cần hiệu chuẩn lại để tránh dùng sai handle của mẫu.

Mã, B, H, dày mép, dày chân và L lấy trực tiếp từ từng dòng, L đo đầu–cuối dầm bằng mm. Mỗi chi tiết có số lượng 1; không tự gộp các móng cùng loại. Móng lệch dùng cùng hướng thể hiện của mẫu gốc cho cả hai phía trên mặt bằng.

Nhập chung khoảng sân lên ±0.00, sân xuống **mặt trên dầm móng** và bước thép của mẫu. Ô riêng ở từng dòng để trống sẽ kế thừa chung. Ví dụ 450/450 cho cốt sân −0.450 và mặt dầm −0.900 m. Cốt gốc dùng `%%p0.00` trong CAD. Cao độ chi tiết không ghi đè cột cao độ mặt bằng.

Dầm móng DM rộng **300 (B30)** hoặc **220 (B22)** dùng mẫu dầm gốc tương ứng; H và L lấy từ từng dòng. Chọn vị trí giữa dùng mẫu lót hai bên, vị trí biên dùng mẫu lót một bên theo hướng thể hiện của mẫu. Dày lót và nhô lót lấy từ tiết diện dầm. Mặt trên DM mặc định cùng cốt mặt dầm móng: với 450/450 là −0.900 m. Giữ số thanh dọc và đường kính gốc của từng mẫu, bước đai kế thừa chung 150 hoặc ghi đè riêng. H tối thiểu 150 mm để giữ vùng bảo vệ/móc đai của mẫu.

Dầm chân thang DT dùng mẫu gốc rộng **220 mm**, mặt trên mặc định **±0.00** theo xác nhận của người dùng. Co kéo H và cập nhật L; giữ nguyên bệ gạch **330 × 140 mm** và lót **530 × 100 mm** theo mẫu đã chọn, kể cả khi thông số lót mặt bằng khác. Đai mặc định **A200**, thép chờ bản thang giữ theo mẫu. Dùng cột **Cốt mặt trên riêng (mm)** nếu cần đổi riêng từng cấu kiện, ví dụ −450 là cốt −0.450 m. Ô này ghi đè cốt tính từ hai khoảng sân; bỏ trống trở lại kế thừa. Bước riêng của từng dòng ghi đè bước đai, không thay ghi chú thép chờ bản thang.
Cấu hình ghi vào metadata `FOUNDATION_STRIP_V1` khi bắt đầu tạo chi tiết, có kiểm tra revision. Chỉ cấu hình chi tiết được ghi, không áp dụng hình học bản nháp. Hoàn tác bản nháp giữ cấu hình chi tiết vừa lưu. Mỗi block chi tiết lưu ID móng và snapshot thông số trong Xrecord `FOUNDATION_STRIP_DETAIL`. Các chi tiết độc lập với hình mặt bằng, không bị thay khi áp dụng lại mặt bằng. Nút Xóa toàn bộ của bảng mặt bằng vẫn xử lý dữ liệu/hình mặt bằng; chọn block chi tiết trong CAD để xóa các chi tiết đã đặt.

Phạm vi hai mẫu hiện tại là móng băng đế vát, dầm 300, lót 100, nhô lót 100 mm, H > dày chân > dày mép. Sân lên cốt gốc phải lớn hơn 100 mm do mẫu giằng cao 100 mm. Dòng khác có lý do trong cột kiểm tra và không được chọn mặc định. Móng đơn MD cần mẫu riêng. Thép dọc, đường kính, giằng và cọc giữ cấu tạo mẫu, không tự thiết kế cốt thép.

Addin dựng trong bản tạm bằng Core Console AutoCAD 2021, lưu/mở hai vòng để cập nhật và kiểm tra FIELD, tag thép, chấm thép và hatch. Sau đó clone toàn bộ đồ thị từng chi tiết vào DWG hiện hành với ánh xạ ObjectId, kiểm tra lại ATT và FIELD rồi đặt tất cả block trong một giao dịch. Khi tên block/layer/style trùng trong DWG đích, AutoCAD tạo tên nội bộ riêng cho bản sao để giữ cấu tạo mẫu, các tag ATT và tham số động được giữ nguyên. Hủy chọn điểm không chèn hình; lỗi đặt hủy cả đợt và dọn các block vừa chuẩn bị.

Bản tạm nằm trong `%LOCALAPPDATA%\FoundationStrip\detail-runs\<id>`, tự dọn sau khi đặt thành công hoặc hủy điểm đặt. Nếu lỗi, giữ nhật ký để chẩn đoán. Gói DLL chứa worker/kịch bản, máy sử dụng không cần SDK/csc. Lệnh mở bảng và điều phối vẫn là FSMOPEN/FSMACTION.

Kiểm thử sau Build: `tools/Test-Details.ps1 -TemplateFile <mẫu DWG> -RunId <foundation-id-mới>`. Tạo chín chi tiết móng/B30/B22/chân thang từ bảng fixture rồi kiểm tra chèn chung một DWG, xung đột tên block, ATT/FIELD sau lưu/mở, bố trí không chồng và rollback. Fixture thuộc phiên trong `.tools/test-runs`; không chạy trên DWG công trình.