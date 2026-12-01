# Đặt hàng loạt chi tiết vào DWG đang mở — 0.6.0

Trong bảng Móng băng, chọn **Xuất chi tiết**. Nguồn là bảng hiện tại sau khi kết thúc ô đang sửa, kể cả bản nháp chưa áp dụng. Chọn các cấu kiện cần xuất, nhập cao độ chung/riêng, số chi tiết mỗi hàng và khoảng trống giữa các chi tiết. Addin tạo và kiểm tra các chi tiết, sau đó yêu cầu chọn **góc trên bên trái trong Model của DWG đang mở**. Các chi tiết xếp sang phải rồi xuống hàng, có khoảng trống theo khung lớn nhất để không chồng nhau.

**0.11.0 — Nguồn thống nhất:** mở **Thiết lập nguồn mẫu**, bật ưu tiên kho và DWG dự phòng, chọn thư mục/file một lần. Dòng **Nguồn mẫu / kiểm tra** báo mẫu sẵn, mẫu gốc tự điều chỉnh hoặc DWG dự phòng. **Chọn mẫu** chỉ liệt kê lựa chọn tương thích. Giữ ID kho/mẫu/revision, kiểm tra SHA-256, chặn mẫu ngừng dùng. Chọn lại mẫu để chuyển revision, không âm thầm đổi revision đã lưu. Không dùng dự phòng để bỏ qua hash lỗi, kho khác ID hoặc mẫu chỉ định không hợp lệ.

Bảng gộp theo mã, SL là số tuyến thành viên; thông số riêng áp dụng cho cả nhóm. DK tự điền từ mẫu, có thể nhập riêng; xóa ô để tự động lại. Cột SL chỉ đọc. Nút Chọn tất cả hợp lệ chọn theo trạng thái hợp lệ thực tế. Bốn thông số riêng được chuyển vào hộp **Thông số riêng**, để trống dùng giá trị chung.

Tài nguyên mẫu giữ nguyên tên gốc trong bản chụp và khi chèn. Trạng thái layer ở DWG đích (viewport mặc định, bật/tắt, đóng băng, khóa) được giữ nguyên và không gây xung đột. Khác định nghĩa ảnh hưởng hình/bản in như IsPlottable, màu, kiểu nét hoặc cấu tạo block vẫn bị chặn; không tự đổi tên hoặc ghi đè công trình. Hộp báo rõ tên tài nguyên cần đồng nhất. Các đợt xuất cũ giữ nguyên cho tới khi người dùng chủ động xóa/xuất lại.

Mỗi batch chụp riêng các DWG mẫu và kiểm tra hash của bytes thực dùng; Core không mở/sửa gói mẫu đã xuất làm bản vẽ làm việc. Worker dùng recipe/knot của mẫu; dải H cao/thấp không lấy lẫn nhau. B/H/L, DK, bộ thép và cao độ lấy từ bảng xuất. Mẫu lệch giữ hướng nguồn. Tham khảo [quản lý mẫu](../../StructuralDetails/README.md) để thêm mẫu mà không sửa mã chương trình.

**Nguồn cũ:** bỏ tích kho riêng để chọn DWG hiệu chuẩn như các bản trước; các yêu cầu hiệu chuẩn bên dưới áp dụng cho chế độ này.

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
## Cập nhật 0.7.0

Cửa sổ xuất có bộ lọc theo nhóm và quản lý bộ thép. Các dòng đã tích vẫn được giữ khi lọc. Tự chọn bộ theo nhóm và Min ≤ H < Max, ưu tiên Min cao nhất. Chọn lại bộ hoặc Ø chủ riêng từng dòng; tên dầm dùng ATT DK, các tag và chấm thép chủ được đồng bộ. Bước riêng ưu tiên hơn chung; khi chung vẫn mặc định 150 thì dùng bước bộ thép (DT mặc định 200). Các bộ dựa trên cấu tạo của mẫu, chưa hỗ trợ thêm lớp hông hay tự thiết kế thép.

L xuất làm tròn gần nhất 10 mm (nửa bước làm tròn lên), không sửa tọa độ nguồn. Tag 4 bám chấm thép sau chia lại. Ghi chú cọc tre có thể bật/tắt và sửa nội dung Unicode.

Ba họ mẫu gạch nằm trong hàng cuối đã được hiệu chuẩn theo các title B4F9, B835, B68D. Lưu cấu hình từ một họ; nhập số bậc bất kỳ 1–12 với rộng/cao từ trên xuống. Khi xuất tạo lại bậc, hatch lót/gạch và dim; các dim gốc được giữ ẩn nếu cần giữ liên kết FIELD. Đây là các cấu hình tham số dựa trên ba họ đã duyệt; thêm DWG có cấu tạo khác cần hiệu chuẩn riêng. Mẫu cân trong file có kích thước hình học đo được theo tổng các đoạn, nhập lại chiều cao từng bậc nếu muốn khác số đo gốc.

Mặt bằng có tên lưu trong FOUNDATION_STRIP_PLANS, tham chiếu PlanId tại graph đang mở. Đầu ra mỗi mặt bằng độc lập; copy không chia sẻ handles. Lưu/mở/đổi tên/xóa ghi trong một transaction và kiểm tra Revision. Xóa mặt bằng không xóa chi tiết đã xuất độc lập. Nên lưu các phương án ở vị trí CAD riêng nếu cần cùng hiển thị trên bản vẽ.

Lưu mặt bằng lưu được cả bản nháp; cờ chờ Áp dụng được giữ khi mở lại. Lưu/đổi tên không tự vẽ lại CAD. Excel vẫn yêu cầu áp dụng để khớp bản vẽ. Lưu bản mới tách quyền sở hữu hình và giữ ở trạng thái chờ áp dụng. Khi mở một bản đã lưu, bản hiện tại chưa đặt tên nhưng có cấu kiện được giữ thành một bản tạm có tên thời gian.

## Bổ sung 0.9.0

DK: bảng mặt bằng có cột Ø chủ / DK cạnh H/L; giá trị được lưu trong cấu hình riêng của tuyến. Hộp xuất có cột DK cạnh H/L, trống để dùng loại/bộ thép. ATT DK trong block tên là nguồn FIELD cho các tag thép chủ số1/2.

Giữ nguyên ghi chú cọc tre gốc: nội dung, font/style, định dạng, bề rộng và chiều cao chữ; chỉ dịch chuyển cùng hình. Không dựng lại bằng chữ Unicode mới.

Bấm Đánh số lại để áp dụng mã chung cho bản vẽ cũ. Ngang trên xuống trước, dọc trái sang phải sau; xét L làm tròn10mm, cùng cấu tạo/thép. Hai phía lệch đối xứng cùng mã và xuất một hướng mẫu sẵn có, không đảo hướng. Mỗi mã được xuất một lần với SL bằng số tuyến tích chọn, lưu các ID tuyến trong dữ liệu chi tiết. Khác DK/bộ thép/cấu tạo sẽ tách mã; thay tham số xuất làm đổi nhóm mã cần cập nhật trên mặt bằng trước để tên khớp.
