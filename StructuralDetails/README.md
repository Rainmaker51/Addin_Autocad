[Điều chỉnh 0.8.1](docs/RELEASE-0.8.1.md).

[Điều chỉnh 0.8.0](docs/RELEASE-0.8.0.md).

# StructuralDetails 0.8.1

[Thay đổi 0.7.0](docs/RELEASE-0.7.0.md): ký hiệu sàn trong kho nhãn, gối cột lệch tim và trục nguồn; dùng với BeamSlab 0.9.0. Kho hiện hành giữ 24 mẫu chi tiết và danh mục nhãn riêng.

# Thư viện chi tiết kết cấu — StructuralDetails 0.5.0

0.5.0: [Bộ cụm dầm chính và mặt cắt gốc](docs/RELEASE-0.5.0.md), dùng cùng BeamSlab 0.7.0. Nạp nguyên cụm và co kéo/sao chép, giữ FIELD.

0.4.0: [Dầm sàn và dầm nhiều nhịp](docs/RELEASE-0.4.0.md), dùng cùng BeamSlab 0.6.0. Nạp bộ mẫu, cấu hình tai/nhịp, xuất thử và FIELD.

0.3.0: [Nhãn mặt bằng cấu kiện](docs/RELEASE-0.3.0.md). Quản lý mẫu block ATT riêng theo nhóm trong cùng kho kết cấu, tách khỏi danh mục mặt cắt và QA. Đăng ký/cập nhật từ CAD, mở bản sao, đổi tên giữ ID/hình và ngừng dùng/khôi phục. Dùng cùng FoundationStrip 0.17.0.

0.2.0 dùng cùng FoundationStrip 0.14.0: thêm recipe móng đơn `pad`, ba vị trí cột tâm/mép/góc và sáu mẫu gốc đế vát/không vát. Kéo độc lập B/L/H và kích thước cột, giữ ATT/FIELD/ghi chú và biên hatch. Lưới đế A150 độc lập đai cột A100; số thanh đồng bộ FIELD và hình, gồm kích thước lẻ. Mẫu đúng kích thước MC khóa thêm L và kích thước cột khi chọn. Kho được bổ sung sáu mẫu, giữ nguyên 16 mẫu gốc cũ và lịch sử 76 mẫu ngừng dùng. Gói candidate không tự kích hoạt trong Manager.

0.1.2: phân loại Mẫu gốc tự kéo / Mẫu đúng kích thước; bộ bố trí thép có tên lưu cùng revision; đọc ATT DK khi đăng ký; co kéo chấm thép theo FIELD và giữ vai trò tag gốc. Có cấu tạo bậc móng gạch, thử B/H và lưu kết quả thành mẫu đúng kích thước. Kho r359 có 16 mẫu gốc, 76 mẫu kích thước cũ ngừng dùng và giữ lịch sử. Dùng cùng FoundationStrip 0.13.0. Bảo trì kho không sửa DWG công trình.

0.1.1 sửa hatch và chấm thép: chụp biên trước khi kéo, dựng lại ANSI31 trên polyline đường bao, giữ pattern/góc/pitch và handle. Vai trò chấm thép chủ không lấy lẫn chấm giằng phía trên; lớp thép giữ khoảng bảo vệ theo mép dầm. Giữ nguyên tên layer/block/style/dim/linetype khi đăng ký; không thêm tiền tố clone. Khi FoundationStrip 0.11.0 chèn, tài nguyên trùng tên khác định nghĩa được báo để xử lý, không ghi đè hoặc đổi tên công trình. Những mẫu khởi tạo cũ được thay bằng revision mới, không ghi đè lịch sử. Mặt bằng pin revision cũ cần chọn lại mẫu mới.

Addin riêng, dữ liệu riêng, không dùng danh mục hay thư mục tài nguyên QA. Nút mở bảng do Manager quản lý, lệnh `SDKOPEN`; thao tác CAD qua `SDKACTION`. FoundationStrip đọc kho này mà không cần mở bảng quản lý mẫu.

Kho đã thống nhất: `G:\Thelighthome\2.Lighthome\0.Rainmaker_Dev\KHO-CHI-TIET-KET-CAU`. Đường dẫn được chọn trong giao diện, lưu theo máy; không đóng cứng trong DLL. Hai máy chọn thư mục đồng bộ tương ứng. Gói DLL của addin vẫn được bàn giao qua khu `_Development` của Manager; đó là nơi lưu chương trình, khác kho dữ liệu mẫu này.

## Dùng trong addin móng

1. Trong **Xuất chi tiết**, mở **Thiết lập nguồn mẫu**, bật **Ưu tiên kho chi tiết kết cấu riêng**.
2. Chọn thư mục kho. Bảng báo mã/phiên bản mẫu, **Có mẫu sẵn** hoặc **Chưa có mẫu sẵn — tự điều chỉnh**.
3. Muốn chỉ định mẫu: chọn dòng rồi **Chọn mẫu**. Danh sách chỉ có mẫu phù hợp nhóm, dạng, B dầm và phạm vi B/H.
4. Điền thép/DK/bước/cao độ như trước, tích các dòng cần xuất, bấm **Xuất chi tiết móng**, chọn vị trí đặt trong Model.

Mẫu cân/lệch và hai khoảng H dưới 700 / từ 700 được tách khi chọn. Móng lệch trái/phải cùng dùng hướng mẫu gốc; không mirror. Sau xuất, thiết lập giữ ID kho, ID mẫu và phiên bản. Chọn lại mẫu để chuyển sang phiên bản mới; không âm thầm đổi chi tiết đã xuất. Các tuyến cùng mã phải dùng cùng mẫu/phiên bản.

Bật DWG dự phòng và chọn file đã hiệu chuẩn để xuất chung chân thang/móng gạch trong một đợt. Có thể bỏ ưu tiên kho để chỉ dùng DWG. Mặt bằng vẫn dùng tài nguyên layer/dim QA hiện có, theo cấu hình trước đây.

## Thêm mẫu mà không sửa code

1. Mở DWG soạn mẫu. Điền tên, nhóm cấu kiện, họ mẫu, dạng cân/lệch, B/BD/H gốc và phạm vi áp dụng trong **Thông số**.
2. Bấm **Đăng ký mẫu từ CAD**. Quét đủ một chi tiết gồm hình, dim, tag, tên và ghi chú. Chọn block tên có ATT, rồi polyline kín đường bao chính có B/H đã nhập. Không chọn khung trang làm đường bao chính.
3. Addin chụp riêng cụm mẫu và các đối tượng mà FIELD tham chiếu. DWG soạn gốc không bị sửa. Một bản làm việc riêng được mở để cấu hình tiếp.
4. Trong **Quy tắc**, chọn ghi chú cần giữ nguyên, các chấm thép chủ trên/dưới, chấm thép ngang và tag số 4 nếu mẫu có chúng. Chọn đúng từng lớp chấm, không chọn cả cụm thép đai. Khi chọn lớp chủ, số thanh gốc được ghi theo số chấm.
5. Kiểm tra mốc kéo X/Y. Công thức dùng B, BD, H, T, R, D, OH và S. **Cấu hình ATT / tham số block** cho đổi liên kết ATT, tham số dynamic và thông số gốc khác như tỷ lệ S, bước A, lót OL/OR, DK. Không đổi tỷ lệ S khi xuất; mẫu giữ tỷ lệ nguồn.
6. Chọn B/H/DK tại **Xuất thử**, bấm **Xuất thử**. Kiểm tra bản CAD, dim, FIELD, cao độ, số thanh, đầu tag và ghi chú.
7. Đạt yêu cầu thì **Xuất mẫu vào kho**. Thay thông số hoặc quy tắc sau thử phải thử lại trước khi xuất.

Mẫu **Giữ nguyên kích thước** yêu cầu khớp cả B và H, không làm mẫu kéo dự phòng. Mẫu **Tham số block động** dùng tên property và công thức đã khai báo. Mẫu **Kéo theo mốc** dùng các mốc tăng dần; chặn việc đảo hình hoặc trùng mốc. Công cụ không tự quyết định sơ đồ chịu lực/bố trí thép mới: dùng cấu tạo mẫu và bộ thép người dùng đã chọn.

Không phải mọi đối tượng CAD đều kéo được. Đường cong trong hatch cần khai báo giữ hình hoặc chuẩn bị lại mẫu; đối tượng chưa hỗ trợ được báo khi thử. Thép cần khai báo vai trò trước khi đổi số lượng/DK. Sàn/vách/cột có thể đăng ký và lưu theo cùng giao thức; từng addin tiêu thụ cần nối tham số nghiệp vụ tương ứng.

## Chuẩn bị biến thể nhanh

Chọn mẫu → **Tạo biến thể** → nhập kích thước ở tab **Xuất thử** → **Xuất thử** → **Lưu kết quả thử làm biến thể** → thử lại → **Xuất mẫu vào kho**. Mẫu mới có ID riêng, giữ cùng họ, lấy hình đã kéo làm hình nguồn. Móng băng đánh dấu B có sẵn, H còn điều chỉnh được; dầm đánh dấu B/H có sẵn. Giữ mẫu gốc cho kích thước trung gian.

Bộ khởi tạo có 88 mục: 28 biến thể móng cân/lệch B900–1500 theo bước 100 cho hai khoảng H và bốn mẫu gốc; 48 biến thể dầm B22/B30 cân/lệch H250–800 theo bước 50 và tám mẫu gốc. Các mẫu H≥700 được kéo từ hệ cấu tạo nguồn hiện tại; có thể sửa cấu tạo/thép và xuất phiên bản mới trước khi sử dụng theo thiết kế cụ thể. Dầm chân thang, móng gạch và móng đơn có thể đăng ký thêm; chế độ DWG cũ vẫn có các mẫu chân thang/gạch hiện dùng.

## Cập nhật và ngừng sử dụng

**Sửa / cập nhật mẫu** mở bản làm việc sao chép; thử rồi xuất tạo r000002, r000003… Phiên bản cũ không bị ghi đè. **Ngừng dùng / khôi phục** điều khiển khả năng chọn mới, không xóa block trong bản vẽ. Không sửa trực tiếp DWG/JSON trong thư mục phiên bản; kiểm tra hash sẽ từ chối mẫu bị sửa ngoài quản lý.

Preview trong bảng là hình học, có zoom/pan/vừa khung; bản xuất thử CAD là nơi kiểm tra đầy đủ chữ, dim và hatch. Bản nháp CAD lưu ở `%LOCALAPPDATA%\StructuralDetails\working`; giữ cho công việc đang sửa, không coi là mẫu đã xuất vào kho.

## Kiểm thử và giới hạn nghiệm thu

Kiểm tra protocol/WPF hai chiều rộng; native tách mẫu, FIELD/ATT, giữ ghi chú, kéo B/H, DK/số thanh, tag4 và 88 mục khởi tạo. Chữ FIELD được đồng bộ cả giá trị hiển thị; kiểm tra sau mở lại và đổi DK tiếp vẫn giữ liên kết. ATT theo block chỉ dịch chuyển một lần, giữ vị trí chữ SH/DK so với hình tag. Kiểm tra tích hợp bằng worker của FoundationStrip và chèn/lưu/mở lại DWG, cùng hồi quy chế độ DWG cũ. Chưa nghiệm thu thao tác chuột toàn luồng Manager/Ribbon, docking/DPI hoặc máy thứ hai.

Nguồn mã của addin nằm trong thư mục này. `protocol/*.cs` được nhúng nguồn vào addin tiêu thụ; `src/CadEngine.cs` được liên kết vào worker. Không có phụ thuộc runtime vào DLL giao diện quản lý mẫu và không sửa Manager/QA.
