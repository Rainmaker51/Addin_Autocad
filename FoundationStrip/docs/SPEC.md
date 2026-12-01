# FoundationStrip — đặc tả đã duyệt

Tên hiển thị: Móng băng. Bản đầu triển khai theo thông số người dùng nhập, ưu tiên mặt bằng kết cấu móng, mã cấu kiện và thống kê chiều dài. Chưa tính thiết kế chịu lực, chi tiết thép hoặc thể tích bê tông/lót.

## Cấu kiện

- Một tuyến thẳng liên tục, cùng toàn bộ thông số hình học/cấu tạo/cao độ là một móng, xuyên suốt nhiều trục và giao móng khác. Tự gộp các đoạn tương thích cùng đường thẳng. Khoảng hở không gộp.
- Rẽ góc, thay đổi tiết diện, cao độ hoặc cấu tạo: tách mã. Móng ở các vị trí khác nhau vẫn có mã riêng dù dùng cùng loại.
- Chiều dài đo đầu–cuối dầm, không tính phần chân đế hay lót nhô. Tổng các móng có thể chứa phần giao, không dùng trực tiếp làm thể tích.
- Giao T: đầu nhánh đến mép xa dầm chính. Vuông góc bằng tim + nửa bề rộng thực tế; giao xiên lấy giao với đường mép thực tế. Giao L mỗi phương có mã riêng, kéo đến mép ngoài dầm còn lại; chữ thập giữ hai tuyến xuyên suốt.
- Mã mặc định MB01…; loại M1…; giữ mã khi sửa, mã nhỏ hơn khi gộp; phần đầu giữ mã khi tách, đoạn sau nhận mã mới. Đánh lại khi người dùng yêu cầu.

## Tiết diện

- Đế cân/lệch, chữ nhật/vát. Tổng bề rộng đế bao gồm dầm: 1200 = 300 dầm + 900 ngoài dầm.
- Móng lệch: mép ngoài đế thẳng mép ngoài dầm. Dầm có thể bám mép cột. Đảo phía theo hướng tuyến; hướng tuyến đảo thì trái/phải đổi.
- Đế nhô đầu/cuối nhập riêng, mặc định 0.
- Lót dày và độ nhô nhập được, nhô cạnh ngang mặc định 100. Mép lệch không nhô; móng cân nhô cả hai bên. Nhô đầu/cuối lót mặc định 100 từ mép đế, cho đặt 0.
- Cao dầm tổng từ đáy đế đến đỉnh dầm; dày mép đế và dày tại chân dầm nhập riêng. Cao độ đỉnh dầm làm mốc, mặc định chung 0 mm.
- Đơn vị hình học mm, chiều dài bảng m với 3 số lẻ; giữ độ chính xác nội bộ.

## Giao diện và dữ liệu

- Bảng WPF riêng trong PaletteSet, theme Axis. Thông số/danh sách trái và preview phải có splitter, lưu tỷ lệ theo máy.
- Nhận nền trục/cột và tuyến từ CAD; chỉ điểm trong CAD hoặc vẽ/chỉnh trên preview. Tuyến cạnh thẳng, có phương xiên; không nhận cung cong.
- Chọn liên thông hình/danh sách/thống kê; Ctrl nhiều, Window/Crossing, pan chuột giữa, zoom tại con trỏ, bắt điểm, khóa phương, vừa khung.
- Chỉnh đầu/cuối, tọa độ, dịch/xoay, đảo lệch, sửa nhiều móng, dùng lại loại, kéo mã/dim và nhập độ dịch bằng số.
- Preview mặt cắt ngang minh họa, chưa phải chi tiết móng. Undo/Redo bản nháp. Chỉ Áp dụng mới ghi CAD.
- Thống kê: STT, mã, loại, vị trí, dạng, rộng đế, dầm b×h, L, ghi chú; mỗi móng một dòng, tổng L; bảng CAD và Excel.
- Lưu graph nguồn/đầu ra, cấu hình và revision trong DWG. Cập nhật kiểm tra hình bị sửa/xóa, nền thay đổi và revision. Ghi nguyên tử bằng transaction, không xóa hình ngoài quyền sở hữu.
- CAD Model, chọn vị trí đặt, tỷ lệ; thể hiện dầm/đế/lót/vát, mã, dim và bảng. Nền CAD hiện hữu được giữ, không nhân bản thành cấu kiện.
- Kho: Reader V1; ID ổn định SourceId/Kind/Id; lựa chọn hiện hành `Catalog/addin-settings/<ManagerToolId>.json`; không hardcode tài nguyên hoặc sửa nguồn QA. Từ chối nguồn pending, hash lỗi, ID loại, định nghĩa trùng tên khác nội dung.

## Lộ trình

Mặt bằng + bảng chiều dài → thống nhất bảng khối lượng → các mặt bằng khác dùng lại dữ liệu → chi tiết móng/thép. Mọi bổ sung nghiệp vụ phải giữ khả năng mở lại DWG cũ hoặc có migration rõ ràng.

## Điều chỉnh 0.2.0 đã thống nhất

- Các lớp dầm, đế, lót nối liền theo đường bao thực tế; bỏ cạnh bịt đầu nội bộ và phần nhô tại nút. Giữ một đường chéo giao vát ở góc. Không đổi mã/chiều dài chỉ để làm gọn hình. Khác cao độ không hợp đường bao.
- Thông số tiết diện chia hai cột theo cặp: loại/tên, dạng/vị trí, rộng đế/rộng dầm, cao dầm/cao độ, dày mép/dày chân dầm, dày lót/nhô lót. Hẹp chuyển về một cột.
- Tiết diện minh họa là ô nhỏ tại góc preview, có thu gọn; không chiếm hàng ngang của mặt bằng. Chỉ hiện khi có lựa chọn.
- Nhận lưới Axis được quản lý hoặc quét nhận trục cũ; tham chiếu để triển khai móng, không thay quyền quản lý trục của Axis. Đọc lại khi trục thay đổi, kiểm tra preview trước khi áp dụng.
- Bố trí tự động: tuyến biên lệch và mở vào trong, giữa cân; chọn hai bộ thông số; giữ móng chỉnh riêng mặc định và giữ mã khi cập nhật. Phạm vi mặc định theo trục ngoài cùng; cho chọn đường bao lõm theo trục.
- Khi không có thông tin mép cột đáng tin cậy, người dùng phải nhập khoảng cách từ trục tới mép ngoài cột. Không mặc định tim dầm trùng tim trục hoặc lấy 110/150 cố định.
- Schema 2 bổ sung hệ trục và nguồn tự động; đọc được dữ liệu schema 1. Các chức năng vẫn chạy trong bản nháp cho tới Áp dụng.

## Điều chỉnh 0.3.0

Bảng cho sửa từng cấu kiện, kiểm tra trước khi cập nhật và hỗ trợ hoàn tác; chiều dài chỉ đọc. Khôi phục hình cho trường hợp xóa/sửa thủ công đầu ra CAD. Xóa toàn bộ có xác nhận, giữ nền/trục/loại/thư viện. Preview có đầu trục và dim nhịp/tổng, không sửa trục nguồn. Tiết diện mới mặc định H=600; giá trị cũ giữ nguyên. Dầm riêng không có đế/lót, dùng mã DM và bảng riêng; không cộng chiều dài DM vào bảng MB. Schema 3 đọc được schema 1/2.

## Điều chỉnh 0.3.1

Nhận Arc/Polyline có cung làm nền tham chiếu và báo đối tượng bị bỏ qua. Trục cục bộ giữ phạm vi thực, cần ít nhất hai giao điểm thực; không kéo dài qua khoảng hở. Móng tự động chỉ chạy giữa các giao thực trong phạm vi đó, phân loại biên/giữa theo đường bao. Giữ sơ đồ mã, chiều dài theo mép dầm giao, bản nháp và schema 3. Kiểm thử bổ sung trục B′ chỉ qua 3–4 và trục xiên tương ứng.

## Điều chỉnh 0.4.0

Tách thông số dầm khỏi móng băng. Dầm riêng và dầm chân thang có lót, nhô mặc định 55 mm, hai bên nếu ở giữa và một bên nếu ở biên theo hướng tuyến. Móng đơn bản chữ nhật nhập B/L/dày/lót/cao độ, đặt theo tâm, mặc định 1000×1000; mã MD, dầm chân thang DT. Bắt chiếu lên tim trục/nét nền, kéo đầu cuối khóa X/Y và nhập thêm/bớt hoặc tổng chiều dài. Cắt nét dầm/lót bên dưới phạm vi đế móng khi thể hiện, giữ nguyên mã và chiều dài. Bốn bảng thống kê riêng; schema 4 đọc 1–3.

## Điều chỉnh 0.5.0

Xuất hàng loạt chi tiết móng từ từng dòng bảng hiện tại, mỗi móng một block chi tiết trong DWG đang mở, chọn điểm đặt và xếp hàng/cột. Hai mẫu cân/lệch đã duyệt; cao độ sân lên ±0.00 và sân xuống mặt trên dầm dùng chung, có thể sửa riêng theo ID móng. Giữ nguyên block động thép, tag ATT và liên kết FIELD. Co kéo B/H/dày mép/dày chân, cập nhật chấm thép ngang theo FIELD và hatch theo biên. Cấu hình thêm vào schema 4 tương thích dữ liệu cũ. Phạm vi mẫu và luồng xuất tại [DETAIL-EXPORT.md](DETAIL-EXPORT.md).

## Điều chỉnh 0.6.0

Bổ sung mẫu dầm DM B30/B22 (b=300/220), lấy H/L từ bảng, cùng cốt mặt dầm móng chung. DT b=220 có mặt trên mặc định ±0.00, giữ bệ gạch 330×140 và lót 530×100 theo mẫu gốc theo xác nhận người dùng. Dầm có H≥150; đai DM mặc định150, DT200, giữ tag/ATT/FIELD và thép dọc gốc. Cho sửa riêng cốt mặt trên bằng mm; ô trống kế thừa chung. Dầm DM dùng lót/nhô từ bảng, DT giữ bệ/lót mẫu đã xác nhận. Xuất cùng móng trong một đợt đặt CAD.

## Điều chỉnh 0.7.0 đã duyệt

Quản lý mặt bằng hoàn chỉnh có tên trong cùng DWG. Bộ thép lưu theo tên/nhóm và khoảng H; tự chọn bộ H700 khi H≥700, cho ghi đè riêng. Làm tròn L xuất gần nhất 10 mm, giữ số đo nguồn. Bổ sung bộ lọc, ghi chú cọc tre, bảng trái hai cột, ba họ móng gạch theo vùng mẫu đã khoanh và cấu hình từng bậc mở rộng. Đầu tag số4 phải trùng tâm chấm thép. Schema5 đọc1–4; mỗi mặt bằng sở hữu đầu ra riêng.

## Bổ sung đã duyệt 0.8.0

Loại dùng chung gộp tiết diện + bộ thép + mẫu chi tiết, chọn qua danh sách cùng nhóm trong bảng dưới; tab Quản lý loại giữa Thông số / Thư viện, JSON mang theo bộ thép và mẫu để chuyển bản vẽ. Mã MB-01, DM-01(22x40), DM-CT. Gom menu vẽ móng / vẽ dầm. Nhận trục block lồng có lọc layer. Giao nét dầm theo cốt: cùng cốt vào mép dầm móng, chân thang trên cao thấy qua vùng đế; lót không nhô qua biên móng lệch. Chi tiết cách dùng và giới hạn ở README 0.8.0.

## Bổ sung đã duyệt 0.9.0

Giữ nguyên text/font/format cọc tre gốc. DK trong tên chi tiết là nguồn FIELD thép chủ số1/2; sửa tại bảng mặt bằng và bảng xuất. Mã MB/DM theo tuyến ngang trên xuống rồi tuyến dọc trái sang phải; cùng cấu tạo + L làm tròn10mm dùng cùng mã, lệch trái/phải đối xứng cùng mã và dùng nguyên một hướng mẫu gốc khi xuất, không mirror. Tuyến/vị trí vẫn riêng; xuất một chi tiết mỗi mã, SL là số tuyến tích chọn.
