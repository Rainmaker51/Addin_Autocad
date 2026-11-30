# FoundationStrip 0.6.0 — Móng băng

Addin AutoCAD 2021 x64, .NET Framework 4.8. Triển khai mặt bằng móng băng từ thông số nhập, preview tương tác, đánh mã và thống kê chiều dài. Source của công cụ này nằm hoàn toàn trong thư mục `FoundationStrip`.

Đặc tả đã duyệt: [docs/SPEC.md](docs/SPEC.md).

## Thay đổi 0.6.0

Xuất chung chi tiết móng, dầm B30 (300 mm), B22 (220 mm) và dầm chân thang vào DWG đang mở. Dầm móng cùng cốt mặt dầm móng đã thiết lập; dầm chân thang mặc định ±0.00, giữ bệ gạch 330×140 và lót 530×100 theo mẫu. Có cột cốt mặt trên riêng, H/L theo bảng, tag thép và FIELD giữ nguyên. Hướng dẫn tại [docs/DETAIL-EXPORT.md](docs/DETAIL-EXPORT.md).

## Thay đổi 0.5.0

Nút **Xuất chi tiết móng** lấy dữ liệu từ bảng hiện tại để đặt nhiều chi tiết vào chính DWG đang mở theo hai mẫu cân/lệch đã duyệt. Nhập cao độ chung, sửa riêng từng dòng, giữ tag thép/ATT/FIELD và kiểm tra hatch sau khi lưu/mở lại. Hướng dẫn và phạm vi mẫu tại [docs/DETAIL-EXPORT.md](docs/DETAIL-EXPORT.md).

## Thay đổi 0.4.0

- Ba nhóm thông số riêng: Dầm riêng, Móng đơn, Dầm chân thang; độc lập với tiết diện móng băng. Lưu bộ thông số tạo mới, nạp từ cấu kiện đã chọn, hoặc áp thông số cho các cấu kiện cùng nhóm đang chọn. Thay thông số tạo mới không tự sửa cấu kiện đã vẽ; tất cả được lưu vào DWG khi Áp dụng vào CAD.
- Dầm riêng và dầm chân thang có B/H, cao độ, dày lót, nhô cạnh và nhô đầu/cuối. Mặc định B=220, H=300, lót dày 100, nhô 55 mm. Chọn Giữa cho lót hai bên; chọn Biên trái/phải để chỉ nhô vào phía đó theo hướng A→B. Các giá trị đều nhập được.
- Móng đơn bản chữ nhật: B/L mặc định 1000×1000 mm, nhập dày móng, cao độ, lót, góc đặt. Chọn tâm trên preview hoặc trong CAD. Vẽ kích thước hai phương; bản này chưa sinh chi tiết cốt thép/cổ cột. Móng đơn sát nhau vẫn là các mã riêng, không gộp thành móng băng.
- Mã độc lập MB / DM / MD / DT; bảng CAD và worksheet Excel riêng. Móng đơn thống kê theo từng móng, B/L/dày và tổng số lượng; không cộng chiều dài móng đơn vào bảng móng băng.
- Bắt điểm có thêm phép chiếu lên đoạn tim trục/đường nền, không chỉ các đầu và giao điểm. Bật Bắt điểm để sử dụng. Trục cục bộ vẫn giữ phạm vi thật, không bắt vào đường kéo dài ảo.
- Kéo nút đầu/cuối tuân theo Khóa phương X/Y. Nhóm Kéo dài/rút ngắn chính xác: chọn đầu A/B hoặc trái/phải/trên/dưới; nhập số mm thêm/bớt, hoặc đặt tổng chiều dài theo tuyến; giữ đầu còn lại. Ví dụ MB05 kéo trái thêm 500: chọn MB05 → Bên trái → Theo tuyến → 500 → Kéo dài/rút ngắn. Muốn kéo tự do, tắt Khóa phương.
- Cắt nét dầm và lót bị khuất trong phạm vi đế móng băng/móng đơn. Đây là quy ước thể hiện mặt bằng: không xóa tuyến thiết kế, không chia mã, không trừ chiều dài thống kê. Nét ngoài phạm vi đế được giữ; không tạo cạnh bịt giả tại chỗ cắt. Không suy luận va chạm/kết cấu theo cao độ. Cấu kiện đang chọn vẫn có khung chọn để chỉnh tuyến đầy đủ.
- Schema 4 đọc schema 1–3. Dầm riêng cũ giữ B/H/cao độ và được bổ sung lót mặc định 100 dày, nhô 55 khi nạp dữ liệu cũ; xem lại và chỉnh trước khi Áp dụng. Không dùng bản 0.3.x ghi ngược DWG đã nâng schema 4. Xóa toàn bộ cũng xóa MD/DT và giữ các bộ thông số tạo mới.
## Lịch sử 0.3.1

- Nền CAD đọc Arc, Circle và Polyline/Polyline2d đơn có cung, kể cả trong block xoay/đổi tỷ lệ. Cung được chia đoạn tham chiếu với sai lệch dây cung tối đa khoảng 2 mm; không dùng các đoạn này tạo tuyến móng cong. Tuyến móng/trục vẫn chỉ nhận cạnh thẳng.
- Bỏ qua và báo các đối tượng nền chưa hỗ trợ thay vì hủy cả vùng chọn. Chữ, hatch, dim không được vẽ lại trong nền. Khi không có nét hợp lệ, giữ nguyên nền cũ. Nét 3D nghiêng, block quá lớn hoặc nền vượt giới hạn vẫn báo lỗi.
- Nhận trục cục bộ qua Quét nhận trục và adapter Axis: mỗi trục có ít nhất hai giao điểm thực, không yêu cầu giao hết phương còn lại. Giữ phạm vi liên tục; đoạn bị hở không tự nối.
- Bố trí tuyến từ giao điểm thực đầu tiên tới cuối cùng trong đoạn trục, cắt theo đường bao. Ví dụ B′ chỉ qua 3–4 thì không sinh móng sang 1–2 và không tính đuôi trục tới vòng tên. Đầu móng vẫn xử lý tới mép dầm giao theo quy tắc cũ.
- Trục ngắn nằm trong đường bao dùng móng cân; tuyến trên cạnh đường bao dùng móng lệch. Có thể chỉnh đầu/cuối móng trên preview như trước.
- Preview giữ đoạn trục cục bộ và tên; dim nhịp/tổng vẫn thể hiện các vị trí trục. Chưa hỗ trợ tự suy luận đường bao lõm từ lưới thiếu; chọn đường bao theo trục khi cần.
- Sau cập nhật: Cập nhật trục (hoặc Quét nhận lại có kèm block đầu trục), kiểm tra tên/phạm vi, bố trí lại trên preview rồi Áp dụng. Móng đã chỉnh riêng vẫn được giữ theo tùy chọn cũ. Nền mới cần chọn lại bằng Nền CAD để đọc thêm cung.
- Giữ schema 3 và các lệnh/ID hiện có. Không đổi thông số hoặc tự bố trí lại khi mở DWG.
## Thay đổi 0.3.0

- Sửa trực tiếp từng dòng bảng bằng bấm đúp/F2; Enter chốt, Esc hủy. Có cột riêng B/H dầm, cao độ, đế/lót và ghi chú; L tự tính và không sửa trực tiếp. Mỗi lần sửa chỉ áp vào dòng đó, có kiểm tra và Hoàn tác/Làm lại.
- **Khôi phục hình** dựng lại đầu ra từ dữ liệu khi hình CAD bị xóa/sửa thủ công. Vẫn kiểm tra nguồn trục, nền và thư viện trước khi ghi.
- **Xóa toàn bộ để làm lại** xóa cấu kiện và đầu ra do addin quản lý sau xác nhận, kể cả đầu ra đã thiếu. Giữ trục, nền, loại tiết diện và lựa chọn thư viện; bắt đầu lại MB01/DM01. Đây là thao tác ghi vào DWG, dùng Undo của CAD để phục hồi.
- Preview có tên/đầu trục, dim từng nhịp và dim tổng; bật/tắt riêng Trục và Dim trục. Không sinh thêm trục vào CAD.
- Chiều cao tiết diện mới mặc định 600 mm. Dữ liệu đã lưu 700 mm giữ nguyên.
- **Thêm dầm riêng** vẽ trên preview hoặc **Dầm theo điểm CAD**. Dùng B/H/cao độ đang nhập, không sinh đế/lót, đánh DM và thống kê riêng trong CAD/Excel. Dầm nằm trên móng được nhận liên kết với móng; thông số dầm có sẵn trong tiết diện móng vẫn sửa như trước.
- Ô **Chọn loại đã lưu** hiện hướng dẫn khi chưa có loại; nhập tên rồi Lưu loại để tạo/cập nhật loại.
- Dữ liệu schema 3; đọc được schema 1/2. Không ghi ngược bằng bản addin cũ sau khi đã nâng cấp.
## Lịch sử 0.2.0

- Đường bao dầm/đế/lót nối riêng tại giao L/T/chữ thập, bỏ đầu thừa ở góc. Phần lót nhô đầu mặc định không tạo tai thừa ở nút đã nối. Mỗi góc vát dùng một nét giao chung; chiều dài thống kê vẫn theo dầm.
- Nhóm tiết diện hai cột khi đủ rộng, tự chuyển một cột khi hẹp. Hình tiết diện là ô 210 px ở góc preview, chỉ hiện khi chọn móng, có thu gọn; không còn hàng dành riêng cho hình tiết diện.
- **Chọn lưới trục** đọc lưới Axis đã quản lý; **Quét nhận trục** nhận Line/Polyline/Polyline2d cũ, có thể kèm block đầu trục một ATT. Chỉ nhận trục WCS XY, Z=0; kiểm tra các đoạn phủ đủ giao điểm, không kéo qua khoảng hở. Tên thiếu được gán tạm theo số/chữ và hiện trên preview.
- **Cập nhật trục** đọc lại nguồn nhưng không tự dịch các móng đang có. Bố trí lại hoặc chỉnh bản nháp rồi mới Áp dụng. Trục nguồn thay đổi sau lần nhận sẽ chặn áp dụng cho tới khi đọc lại.
- **Thiết lập / Bố trí móng tự động** chọn loại biên/giữa, nhập khoảng cách từ trục tới mép ngoài cột theo hai phương. Biên lệch mở vào trong, giữa cân. Tất cả trục trong phạm vi được xét; người dùng có thể xóa/sửa tuyến trên preview.
- Mặc định phạm vi là tứ giác theo các trục ngoài cùng. Mặt bằng lõm dùng **Chọn đường bao móng**: Polyline kín cạnh thẳng chạy theo các tuyến trục. Có thể chia một tuyến thành phần giữa và phần biên tại chỗ lõm.
- Gợi ý mép cột chỉ khi dữ liệu Axis mô tả cột đồng đều đặt tâm, không xoay/offset/override. Trường hợp khác phải nhập số thực tế; không tự đoán mép cột. Hệ trục xiên dùng khoảng cách đặt dầm theo pháp tuyến tuyến, cần kiểm tra lại preview.
- Chạy bố trí lại giữ mã, vị trí nhãn/dim và mặc định giữ nguyên móng tự động đã chỉnh riêng. Muốn thay các móng đó, chọn rõ tùy chọn cập nhật. Móng vẽ tay giữ nguyên; nếu chồng với phương án mới, cần xử lý xung đột trên preview.
- Lưu schema 2 trong cùng khóa NOD. Đọc được schema 1 của bản 0.1.0 và nâng cấp khi ghi. Không dùng bản 0.1.0 ghi lại DWG đã nâng schema 2.

Adapter Axis chỉ đọc `QA_AXIS_GRIDS`/`QA_AXIS_GRID` schema 1/2 theo định dạng đã đối chiếu; thuật toán nhận trục được thích nghi từ source Axis và giữ trong thư mục addin này. Không tham chiếu DLL Axis, không nhận quyền sửa/xóa hệ trục, không giả định có API công khai của Axis. Định dạng khác phải được hỗ trợ riêng. Kiểm thử native dùng fixture đúng định dạng schema 2; chưa thay nghiệm thu toàn luồng với từng lưới thực tế trên GUI.

## Nạp qua Manager

1. Nếu đã có FoundationStrip, dùng **Cập nhật file** trên đúng mục hiện có, chọn `FoundationStrip.dll` từ package của build mới. Không nhập mục trùng. Chỉ nhập mới nếu chưa có addin.
2. Giữ cả hai lệnh quản lý `FSMOPEN` và `FSMACTION`; chỉ ghim **FSMOPEN** lên Ribbon. Không dùng Ghim tất cả. Addin không tự tạo Ribbon/Startup Suite/Registry loader.
3. Cần Manager hỗ trợ `ICadManagedAddin`, Reader V1 đã được cài ở Thành phần dùng chung. Không nhập Reader thành addin và không chép DLL Autodesk/Manager/Reader vào package.
4. Mở Móng băng, tab Thư viện, đọc lại và chọn các vai trò. Lưu lựa chọn trước lần áp dụng đầu tiên. Không có lựa chọn hardcode hoặc fallback theo tên.

Gói phát hành chưa mặc nhiên được Manager chọn. Việc cài/kích hoạt là thao tác riêng qua Manager. Nếu DLL đã nạp, mở lại CAD khi Manager yêu cầu.

## Quy trình sử dụng

1. Mở DWG Model theo mm. DWG `INSUNITS=0` được hiểu là tọa độ mm; các đơn vị khác bị chặn. Nền bản vẽ gốc giữ nguyên.
2. Chọn **Nền CAD**: Line, Polyline cạnh thẳng hoặc block cột/trục 2D. Nền hiển thị màu hiện trạng trong preview. Nền chỉ được tham chiếu, không chuyển thành cấu kiện thống kê.
3. Nhập tiết diện: đế, dầm, phần vát, cao độ và lót. Xem mặt cắt ngang minh họa. Cao dầm là tổng từ đáy đế, không phải chiều cao phần nổi trên đế.
4. Tạo tuyến bằng **Lấy tuyến CAD**, **Chỉ tuyến CAD**, **Vẽ tuyến** trên preview hoặc tọa độ số. Mặc định là tim dầm. Với móng lệch, bật **Tuyến nhập là mép ngoài dầm** để bám mép cột: addin dịch tim vào trong nửa rộng dầm theo phía đã chọn.
5. Preview: Ctrl chọn nhiều; kéo đầu/cuối; pan chuột giữa; zoom tại con trỏ; Khóa phương cho phương ngang/dọc. Tắt Khóa phương để vẽ xiên. Esc thoát vẽ/hủy đoạn chưa chốt.
6. Chọn hình hoặc dòng bảng để sửa. Thông số được cập nhật sau khoảng 0,55 giây khi hợp lệ. Chọn nhiều chỉ áp các trường vừa sửa, giữ các trường khác của từng móng. Chọn loại tiết diện là thao tác gán chung các thông số của loại. Mã chỉ sửa khi chọn đúng một móng.
7. Móng nối thẳng tương thích tự gộp. Đầu tuyến nằm trong phạm vi giao tự kéo đến mép xa dầm giao. Nếu cần chỉ rõ giao T, chọn nhánh trước, Ctrl chọn chính sau rồi dùng nút giao đầu/cuối. Nhiều dầm cùng giao tại một điểm cần kiểm tra và chỉ định lại trong preview.
8. Tách tại chỗ đổi tiết diện/cao độ: nhập khoảng cách từ đầu tuyến và thông số đoạn sau. Cùng toàn bộ thông số sẽ tự gộp. Loại tiết diện có thể lưu và áp cho các móng cùng tên; thao tác lưu loại giữ phía lệch và cao độ riêng của từng móng.
9. Di chuyển/xoay/sao chép thông số qua chọn nhiều và bộ loại. Kéo mã/dim hoặc nhập độ dịch dọc/vuông góc tuyến. Các offset được lưu tương đối theo hướng tuyến.
10. **Kiểm tra**, kiểm tra hình học/chiều dài trên preview. **Đặt vị trí CAD** là tùy chọn; mặc định giữ tọa độ nền. **Áp dụng vào CAD** tạo/cập nhật dầm, đế, lót, đường vát, mã, dimension và bảng.
11. **Xuất Excel** sau khi áp dụng để bảo đảm bảng khớp DWG. Save DWG trước khi đóng/chuyển máy. Chọn lại hình bằng **Chọn móng CAD** để sửa tiếp.

**Đánh số lại** ưu tiên thứ tự các móng đang chọn rồi đến các móng còn lại theo danh sách dữ liệu; không có lựa chọn thì dùng thứ tự danh sách. Không dùng thứ tự sắp xếp hiển thị tạm của DataGrid. Cùng một móng không được tính thêm do có hình biểu diễn/bảng. Tổng L có bao gồm đoạn giao của các tuyến.

## Thư viện và dữ liệu

- Vai trò bắt buộc: layer dầm, đế, lót, vát, mã/bảng, dim; text style và dim style. Không dùng hatch/block thư viện trong bản này; hình móng được sinh theo thông số.
- Reader V1 phân giải đúng asset và kiểm tra snapshot trước khi commit. Kho pending, mất kết nối, sai hash, ID loại hoặc sai loại đều chặn thực hiện.
- Cấu hình dùng chung `Catalog/addin-settings/<ManagerToolId>.json`, lấy ID thật bằng mục DLL trong catalog. SchemaVersion 1, Revision, SourceId, Bindings lưu SourceId/Kind/Id. Ghi có khóa, kiểm tra revision, nguyên tử; giữ trường không liên quan. QA nhận diện các ID chuỗi theo cơ chế cấu hình addin hiện hành.
- Đọc lại cấu hình khi mở/đọc thư viện và kiểm tra revision khi áp dụng; không ghi đè lựa chọn đã bị QA chuyển từ cache. Cấu hình đang lưu là lựa chọn dùng chung có hiệu lực.
- Định nghĩa trùng tên khác nội dung bị chặn; không đổi tên dim thư viện hoặc tự ghi đè định nghĩa đang dùng. Dim dùng đúng scale/thiết lập của dim style đã chọn; tỷ lệ mặt bằng dùng cho chiều cao mã và bảng, không nhân dim scale lần hai.
- Móng, loại, nền, hệ trục tham chiếu, cấu hình, revision và các handle/signature đầu ra lưu trong NOD `FOUNDATION_STRIP_V1`, schema 3. Bản nháp chưa áp dụng chỉ nằm trong phiên, được giữ khi chuyển giữa các DWG đang mở. Đóng DWG khi chưa áp dụng sẽ mất bản nháp.
- Khi áp dụng, chỉ xóa/tạo lại đầu ra thuộc dữ liệu của addin. Hình CAD bị sửa/xóa thủ công hoặc nguồn nền bị thay đổi được phát hiện và chặn. Chọn lại nền nếu nguồn đổi; dùng Khôi phục hình nếu muốn dựng lại theo dữ liệu addin. Đọc lại DWG không mặc nhiên chấp nhận hình ngoài dữ liệu.
- Tỷ lệ splitter lưu tại `%LOCALAPPDATA%/FoundationStrip/layout.json`, không lưu trong package hoặc cấu hình kho.

## Kiểm thử và giới hạn

Kết quả cụ thể nằm trong `validation` của build bàn giao. Có test dữ liệu, hình học, XLSX, render WPF và native AutoCAD: tạo/cập nhật/lưu/mở DWG, signature và phát hiện sửa ngoài.

Chưa nghiệm thu đầy đủ thao tác chuột toàn luồng qua Manager trên GUI, dock/DPI và chuyển máy vật lý thứ hai. Không coi render WPF/Core Console là nghiệm thu GUI hoàn chỉnh. Bản 0.2.0 là ứng viên để thử và nghiệm thu.

Giới hạn nghiệp vụ: móng cạnh thẳng 2D; chưa có tuyến cong, tự nhận dạng trục/cột theo ngữ nghĩa, tự tính chịu lực, chi tiết thép, thể tích bê tông/lót, COPYCLIP/WBLOCK một phần graph hoặc tự tái lập dữ liệu từ hình đã explode. Các vị trí giao nhiều tuyến/biên hạn chế cần người dùng kiểm tra preview; tính toán giao không thay kiểm tra cấu tạo kết cấu.

## Build

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File FoundationStrip/tools/Build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File FoundationStrip/tools/Test-Native.ps1
```

`ManagerRepo` là tham số đường dẫn máy hiện tại; mặc định repo cùng cấp. Build có tham chiếu `Private=false` đến dependency chung. Package chuẩn nằm trong kho `_Development/FoundationStrip/versions/<version>/build-<fingerprint>/package`; không lấy DLL trong bin làm bản cài cuối.
