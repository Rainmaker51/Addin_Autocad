# FoundationStrip 0.17.0 — Móng và dầm kết cấu

0.17.0: [Điều chỉnh, sửa lỗi và cách xuất block ATT](docs/RELEASE-0.17.0.md). Sửa gộp/tách mã móng gạch, thêm tim và che nét móng dưới theo cao độ; sửa mất nét dầm ở tọa độ lớn. Bỏ dim cấu kiện tự sinh. Nền CAD có Chọn nền/Bỏ nền. Xuất thêm block ATT một chiều tại vị trí text, giữ tên block/layer chữ theo mẫu trong kho kết cấu riêng; thêm nhãn lặp không tăng số lượng.

0.16.0: [Thay đổi và cách dùng](docs/RELEASE-0.16.0.md). Xuất chi tiết mỗi nhóm một hàng, luôn giữ ghi chú gốc, kiểm tra móng đơn vát ngay trên bảng, lưu thiết lập sau khi cửa sổ xuất trả về lệnh CAD. Không tạo thêm trục/dim trục. Di chuyển mặt bằng: điểm gốc → quét chọn thêm → điểm đích. **Khôi phục → Kết nối lại mặt bằng** sau native MOVE; **Chọn điểm chèn block** đổi điểm chèn mà giữ nguyên hình. Khôi phục riêng nhãn/dim/bảng đưa đối tượng còn liên kết về mặc định và tạo lại đối tượng mất. Grip giữa chỉ hiện khi chọn; bổ sung bắt điểm dầm/móng đơn, giữ lót dầm ngoài biên và cắt cục bộ nét vát. Kết quả kiểm thử và giới hạn GUI nằm trong manifest/validation của gói. Các mục dưới là lịch sử.

0.15.0: [Điều chỉnh đã thống nhất và hướng dẫn sử dụng](docs/RELEASE-0.15.0.md). Di chuyển cả mặt bằng bằng hai điểm, bộ trục riêng, tim/mép khi vẽ/nhập tuyến theo nhóm, kéo nhãn trực tiếp, phía móng gạch theo lựa chọn, loại móng đơn vát/biên/góc, đường bao ra ngoài tối đa 110 mm, cảnh báo nền và bước thép theo từng mẫu. Kiểm thử cụ thể nằm trong manifest/validation của build. Nội dung các bản cũ bên dưới là lịch sử.


**Lỗi cũ:** Đặt vị trí → Áp dụng không dịch hình, có báo lỗi dictionary và người dùng phản ánh mất hình. Xem [hồ sơ bàn giao 02/12/2026](docs/HANDOFF-2026-12-02-PLACEMENT.md). Bản 0.15.0 thay bằng di chuyển nguyên mặt bằng có giao dịch riêng; chưa có stack trace để kết luận nguyên nhân duy nhất của lỗi dictionary phiên cũ. Snapshot phục hồi 18 cấu kiện được giữ, chưa ghi phục hồi vào DWG công trình.

Thay đổi và cập nhật: [RELEASE-0.14.0](docs/RELEASE-0.14.0.md). Dùng cùng StructuralDetails 0.2.0. Thêm block mặt bằng có COPY đồng bộ, nhóm Gộp / Tách, kéo giữa cấu kiện, đảo phía móng gạch và sáu mẫu móng đơn MC. Cập nhật kho không tự thay chi tiết đã xuất trong DWG công trình.

Addin AutoCAD 2021 x64, .NET Framework 4.8. Triển khai mặt bằng móng băng từ thông số nhập, preview tương tác, đánh mã và thống kê chiều dài.

0.12.0: **Vẽ Móng / Vẽ Dầm → chọn loại tiết diện → Vẽ trên preview hoặc Chọn điểm CAD**. Danh sách lọc theo nhóm, tìm tên/kích thước, ưu tiên loại vừa dùng và xem hình tiết diện. Loại được ghi nhớ theo từng nhóm trong mặt bằng; chọn loại không tự sửa cấu kiện đã vẽ. Móng đơn lưu thêm L đặt mới, các loại có nhô lót đầu/cuối mặc định. File loại JSON cũ vẫn đọc được.

**Thông số** chỉ hiện nhóm của cấu kiện đang chọn hoặc nhóm chuẩn bị vẽ; phía trên là loại, tóm tắt, cao độ, phía lệch/lót và vị trí. Tiết diện/lót, đầu cuối và hình học được thu gọn. Đổi loại cho cấu kiện giữ tuyến, hướng lệch, cao độ và chiều dài hiện tại; móng đơn chỉ lấy L loại khi đặt mới. Sửa riêng hiện trạng thái Đã chỉnh riêng. Đổi tên/tạo/sửa/nhân bản, lọc nhóm và nhập/xuất loại nằm ở **Quản lý loại**; sửa định nghĩa không tự cập nhật kích thước cấu kiện cũ. Cập nhật cùng loại là thao tác riêng, có danh sách chịu tác động. Các thuộc tính không chỉnh khi sửa nhiều dầm được giữ nguyên.

Mặt bằng đã lưu nằm ở thanh trên cùng: chọn tên → Quản lý mặt bằng → Mở/Lưu cập nhật/Đổi tên/Xóa. **Bố trí tự động** và **Thể hiện** nằm trên thanh preview. Tab **Tài nguyên CAD** chứa liên kết layer/text/dim; kho mẫu chi tiết kết cấu vẫn độc lập với QA. Bảng dưới mặc định bảy cột; **Thông số mở rộng** mở lại các cột chỉnh hàng loạt.

Lót dầm riêng/chân thang giữ đúng phạm vi dầm và nhô riêng, không nối tới mép xa đế móng. Nét lót móng băng bị cắt dưới dầm có cao độ bằng hoặc cao hơn. Bổ sung **nét tim giữa dầm**, bật/tắt ở Thể hiện, trên cả preview và CAD. Giữ trạng thái viewport/ẩn/khóa/đóng băng của layer cùng tên ở DWG đích; không chặn vì các trạng thái đó. Khác IsPlottable, màu, kiểu nét, độ dày hoặc cấu tạo block vẫn báo và chặn để không đổi bản in/ghi đè tài nguyên.

Kiểm thử và giới hạn của 0.12.0 được ghi trong manifest/validation của build; các kết quả 0.11.0 bên dưới là lịch sử.

0.11.0: bảng xuất gộp một dòng mỗi mã, thêm SL; chọn một mã sẽ xuất đủ số tuyến trong nhóm. **Chọn tất cả hợp lệ** kiểm tra trạng thái dữ liệu, không so chuỗi thông báo. DK tự hiển thị theo mẫu; nhập số để chỉnh riêng, xóa ô để trở lại tự động. Ưu tiên DK nhập riêng → bộ thép chọn riêng → DK mẫu. Không có nút bật DK tự động. **Thông số riêng** mở hộp chỉnh cao độ/bước theo mã; bảng chỉ giữ cột Theo chung/Đã chỉnh.

**Thiết lập nguồn mẫu** thu gọn kho riêng và DWG dự phòng đã hiệu chuẩn. Một lần xuất có thể dùng mẫu sẵn → kéo mẫu gốc cùng cấu tạo → DWG dự phòng cho dầm chân thang/móng gạch. Bật ưu tiên kho, bật dự phòng và chọn file một lần. Không dự phòng khi hash sai, kho khác ID, mẫu ngừng dùng hoặc bạn đã chỉ định mẫu riêng không phù hợp. Những trường hợp đó phải sửa liên kết trước.

Sửa hatch bằng chụp biên trước khi kéo và dựng lại ANSI31 trên đường bao thật, giữ pitch/góc/pattern và handle; giữ lớp bảo vệ chấm thép, tách thép giằng khỏi thép chủ, chặn vai trò trộn nhiều cao độ. Bộ mẫu khởi tạo được tái tạo từ DWG gốc và cập nhật revision mới, giữ ID/lịch sử. Mẫu móng cũ trước bản sửa bị chặn; chọn lại mẫu mới nếu mặt bằng đã pin revision cũ.

Giữ nguyên tên layer, block định nghĩa, kiểu chữ, kiểu nét và dim theo mẫu. Bản chụp mới không thêm tiền tố `$0$…`; khi chèn, tái sử dụng định nghĩa cùng tên tương thích, chặn xung đột khác cấu tạo trước khi ghi. Không ghi đè/đổi tên tài nguyên đã có trong công trình. Block bao ngoài mỗi chi tiết do addin tạo có tên riêng; định nghĩa/tag bên trong giữ tên mẫu. Các tên *U/*D là trạng thái block động/dim nội bộ do AutoCAD quản lý.

Không tự sửa các chi tiết đã xuất từ bản cũ. Bỏ đợt xuất lỗi bằng Undo hoặc xóa đúng block chi tiết, rồi xuất lại bằng bản mới; không xóa/đổi tên hàng loạt tài nguyên công trình để xử lý lỗi.

Kho đã duyệt: `G:\Thelighthome\2.Lighthome\0.Rainmaker_Dev\KHO-CHI-TIET-KET-CAU`. Hướng dẫn thêm/cập nhật mẫu không sửa code: [StructuralDetails](../StructuralDetails/README.md). Giao thức được liên kết nguồn vào DLL/worker, không cần kèm DLL giao diện StructuralDetails trong gói FoundationStrip. Source nghiệp vụ nằm trong FoundationStrip; phần giao thức và CAD engine dùng chung nằm trong StructuralDetails.

Đã kiểm tra 128 điều kiện dữ liệu, 27 luồng native, 12 chi tiết DWG cũ và 7 chi tiết xuất chung từ kho/DWG dự phòng cho 8 tuyến; WPF ở hai kích thước, bấm nút chọn tất cả thực tế, gộp SL và DK tự động/chỉnh riêng/xóa trở về tự động. Kiểm tra hatch theo từng đỉnh, diện tích, pitch và ảnh CAD; kiểm tra các lớp thép chủ nằm trong dầm, không lẫn giằng. Giữ tên tài nguyên gốc và tên/thuộc tính layer công trình; xung đột block khác định nghĩa bị chặn. Giữ nguyên ghi chú cọc tre và FIELD DK, không mirror mẫu lệch. Chữ FIELD vẫn liên kết khi đổi DK tiếp. Chưa nghiệm thu chuột toàn luồng Manager/Ribbon, dock/DPI hoặc máy thứ hai. Bản candidate chưa tự kích hoạt trong Manager.

Đặc tả đã duyệt: [docs/SPEC.md](docs/SPEC.md).

## Kiểm chứng bản 0.9.0 — 01/12/2026

Đạt 128 kiểm tra dữ liệu, 25 luồng native AutoCAD và WPF ở hai kích thước. Kiểm tra nút Đánh số lại và sửa DK bằng ô DataGrid thật; cùng mã giữ riêng ID/tọa độ tuyến, tách mã khi đổi DK và lưu/mở lại. Xuất 12 chi tiết từ 13 tuyến có một nhóm SL=2, chèn cùng DWG, lưu/mở lại, FIELD thép chủ vẫn trỏ ATT DK; kiểm tra nguyên văn MText cọc tre/font/định dạng/bề rộng/cao chữ từ mẫu. Móng lệch hai phía sử dụng cùng hướng mẫu gốc, không mirror. DWG gốc giữ SHA256 D52AA60407A0F2CFA9E1B65A368DB05785DDC2DD3537AA61096D5BE686B8414C.

Chưa nghiệm thu chuột toàn luồng Manager/Ribbon, dock/DPI hoặc máy thứ hai. Catalog khi kiểm tra đang chọn 0.8.0-605ed2a05c4a; bản 0.9.0 là gói ứng viên để Cập nhật file trên đúng mục FoundationStrip hiện có. Với mặt bằng cũ, bấm Đánh số lại rồi Áp dụng vào CAD để dùng quy tắc mới.

## Thay đổi 0.9.0

- Giữ nguyên MText ghi chú cọc tre đáy móng từ DWG mẫu: nội dung, font/style và định dạng trong chuỗi, chiều cao chữ, bề rộng. Chỉ dịch chuyển cùng chi tiết; không xóa rồi dựng lại Unicode. Bật/tắt hiển thị vẫn có; phần nhập lại nội dung được thay bằng mô tả giữ nguyên mẫu.
- Cột **Ø chủ / DK (mm)** nằm giữa H và L ở bảng mặt bằng; sửa từng tuyến và lưu chung vào cấu hình xuất của tuyến đó. Hộp xuất đưa **Ø chủ / DK riêng** tới cạnh H/L, trống để kế thừa loại/bộ thép. Giá trị xuất ghi vào ATT DK của block tên chi tiết; FIELD ở các tag thép chủ số1/2 tiếp tục tham chiếu ATT này. Bảng CAD/Excel cũng có DK. Đổi cấu hình xuất cần Áp dụng lại để bảng mặt bằng CAD khớp.
- **Đánh số lại**: tuyến ngang trên xuống dưới trước, tuyến dọc trái sang phải sau, MB/DM có dãy số riêng; xét theo hệ trục khi có lưới. Cùng cấu tạo và L làm tròn gần nhất 10 mm dùng chung mã; lệch trái/phải đối xứng được gộp và cùng xuất theo một hướng mẫu gốc, không đảo hướng. Khác B/H/đế/lót/cao độ/thép/DK/bước/đầu cuối hoặc ghi chú cấu tạo thì tách mã. Không gộp hình học của các tuyến ở vị trí khác nhau.
- Mặt bằng mới và Bố trí tự động dùng quy tắc mới. Mặt bằng cũ giữ mã cho tới khi bấm Đánh số lại; sau đó mã được tự cập nhật khi chỉnh thông số. Không sửa mã bằng tay trong chế độ này. Móng đơn/móng gạch giữ cách đánh riêng hiện có.
- Khi xuất, các tuyến tích chọn cùng mã chỉ tạo một chi tiết, ATT SL là số tuyến được chọn, dữ liệu kèm giữ danh sách ID từng tuyến. Bảng mặt bằng/CAD/Excel giữ từng tuyến và vị trí để tra cứu, chiều dài đo không bị thay đổi. Nếu sửa tham số trong hộp xuất làm thay đổi nhóm mã, cần chỉnh trên mặt bằng và đánh số/áp dụng trước để tên mặt bằng và chi tiết thống nhất.
- Schema7 đọc1–6; không dùng bản≤0.8.0 lưu ngược DWG đã nâng schema. File DWG mẫu gốc và bộ hiệu chuẩn được giữ, chưa triển khai kho mẫu mới.

## Kiểm chứng bản 0.8.0 — 01/12/2026

Build net48/x64 không lỗi/cảnh báo. Đạt 121 kiểm tra dữ liệu và 24 luồng native AutoCAD: thêm kiểm tra block lồng, xoay/âm/tỷ lệ không đều, ATT đổi tên và cập nhật; lưu/sao chép/mở/xóa mặt bằng với ID loại ổn định; 12 chi tiết chèn vào một DWG và lưu/mở lại. WPF kiểm tra ở 1440/1000 và hộp chi tiết 1160/850, chọn loại bằng ComboBox thật trong ô bảng; JSON mang bộ thép và DWG mẫu được nạp lại/so byte. Worker xuất chi tiết giữ nguyên hash đã kiểm tra. Mẫu DWG gốc giữ nguyên SHA256 D52AA60407A0F2CFA9E1B65A368DB05785DDC2DD3537AA61096D5BE686B8414C.

Chưa nghiệm thu thao tác chuột toàn luồng qua Manager/Ribbon, dock/DPI và máy thứ hai. Gói mới là ứng viên trong _Development; catalog đang chọn 0.7.0-eb55a19bc4b2. Cập nhật file trên đúng mục FoundationStrip hiện có khi đưa vào sử dụng, không nhập thêm một mục trùng.

## Thay đổi 0.8.0

- Tab **Quản lý loại** nằm giữa Thông số và Thư viện. Mỗi loại có ID riêng, nhóm cấu kiện, tiết diện, bộ thép thường / H≥700 và mẫu chi tiết. Tạo từ cấu kiện chọn hoặc thông số móng băng hiện tại, nhân bản, sửa tên/thông số/thép/mẫu. Với móng gạch, chỉnh các bậc trong nhóm Móng gạch rồi tạo loại từ cấu kiện đó. Đổi tên cập nhật tên đang hiển thị; thay kích thước định nghĩa chỉ sửa cấu kiện khi bấm **Cập nhật cấu kiện cùng loại**. Loại đang dùng phải đổi sang loại khác trước khi xóa.
- Bấm đúp ô **Loại** ở bảng dưới để chọn danh sách cùng nhóm. Đổi loại giữ mã, tuyến/chiều dài, vị trí, phía lệch và cao độ. Thông số sửa riêng hiện “đã chỉnh riêng”. Lựa chọn bộ thép riêng ở hộp xuất chi tiết vẫn được ưu tiên; để trống để dùng bộ thép của loại hoặc tự động theo H.
- Xuất loại chọn / toàn bộ ra một JSON phiên bản 1; nạp trên DWG/máy khác. Khi trùng chọn giữ / thay định nghĩa / nhân bản. JSON kèm bộ thép và DWG mẫu nếu đã chọn mẫu tồn tại (tối đa 20 MB); DWG được kiểm tra SHA256 và giải nén vào bộ nhớ mẫu cục bộ. Thiếu mẫu sẽ báo để chọn trước khi xuất. Chỉ các họ mẫu đã hiệu chuẩn được xuất, không biến DWG bất kỳ thành mẫu mới. Nạp thay định nghĩa chưa tự cập nhật cấu kiện đã vẽ. Lưu mặt bằng / Áp dụng và Save DWG để giữ các loại trong DWG.
- Thanh công cụ gom **Vẽ Móng** (Móng Băng / Móng Đơn / Móng Gạch) và **Vẽ Dầm** (Vẽ Dầm / Dầm Chân Thang / Dầm theo điểm CAD). Nhóm chọn/di chuyển/kéo mã/kéo dim/thu phóng nằm cạnh nhau.
- Mã mới MB-01, DM-01; dầm hiển thị DM-01(22x40) theo cm. Chân thang đầu tiên DM-CT, tiếp theo DM-CT-02…; móng đơn MD-01, gạch MG-01. Giữ mã cũ khi mở dữ liệu; Đánh số lại chủ động chuyển mã.
- Nét dầm cùng cốt tới mép dầm móng băng; thấp hơn bị che bởi đế, cao hơn đi qua vùng móng bên dưới. Nét đế/vát dưới dầm cùng/cao hơn được cắt. Lót có kiểm tra riêng theo cốt đáy dầm và không vượt mép ngoài móng lệch khi nối vào biên. Preview/CAD dùng cốt của hộp xuất chi tiết: mặc định móng/dầm -900 mm, chân thang ±0.00; cao độ Section khác 0 hoặc cốt riêng được ưu tiên. Cốt riêng trong bảng xuất cũng dùng cho mặt bằng; Áp dụng lại sau khi đổi cốt để cập nhật nét CAD.
- Quét nhận trục hỗ trợ block nội bộ lồng tới 16 cấp, tọa độ di chuyển/quay/tỷ lệ kể cả âm và không đều, ATT tên đầu trục; chọn layer tim trục khi có nhiều layer và kiểm tra nhận trước khi đưa vào preview. Giữ trục cục bộ, theo dõi thay đổi block/ATT; Cập nhật trục đọc lại nguồn. Không nhận Xref; trục phải là đoạn thẳng trên WCS XY, Z=0. Bộ nhận lưới hiện có yêu cầu hai họ trục vuông góc phù hợp.
- Schema 6 đọc 1–5, chuyển tên loại cũ sang ID và giữ thông số/mã đã vẽ. Không dùng bản ≤0.7.0 ghi ngược DWG đã lưu schema6.

## Thay đổi 0.7.0

- Mặt bằng đã lưu trong DWG: lưu/cập nhật, lưu bản mới, mở, đổi tên, xóa. Lưu toàn bộ trục/nền, móng/dầm, thông số, bộ thép và cấu hình chi tiết. Mỗi mặt bằng sở hữu đầu ra riêng; bản sao mới chưa có đầu ra. Áp dụng cập nhật đúng mặt bằng đang mở. Khi tạo bản sao và muốn vẽ ở chỗ khác, Đặt vị trí CAD trước khi Áp dụng. Xóa mặt bằng xóa đầu ra mặt bằng đó, không xóa chi tiết độc lập đã xuất. Save DWG để giữ; thao tác quản lý có Undo CAD.
- Bộ lọc Tất cả/MB/DM/MD/DT/MG trong bảng và preview; bảng xuất chi tiết có bộ lọc riêng. Lọc chỉ đổi phần đang xem, không xóa dữ liệu; các dòng đã tích xuất được giữ kể cả khi tạm ẩn.
- Thông số hai cột từ độ rộng 240 DIP để bảng trái gọn ở tỷ lệ người dùng đã chọn.
- L trong bảng xuất chi tiết và ATT CD làm tròn gần nhất 10 mm, 1506.877926 → 1510. Chiều dài/tọa độ nguồn và bảng chiều dài mặt bằng giữ chính xác.
- Quản lý bộ thép theo tên/nhóm, khoảng Min ≤ H < Max, số thanh trên/dưới, Ø chủ/đai/đế và bước. H≥700 mặc định chọn bộ mẫu 700; không có bộ phù hợp thì chặn xuất. Chọn riêng từng dòng hoặc để trống để tự chọn theo H. Ø chủ riêng cập nhật ATT DK tên dầm, tag chủ và chấm thép chủ. Bộ mặc định bám mẫu; có thể nhân bản/sửa/xóa. Phạm vi hiện tại là hai lớp thép chủ trên/dưới và cấu tạo đai của mẫu, không tự tạo thêm lớp thép hông hay tính thiết kế chịu lực.
- Ghi chú cọc tre bật/tắt và sửa nội dung khi xuất. Mặc định D60–D80 dài 2 m, 25 cọc/m², phủ cát đầu cọc dày 100 mm theo mẫu. Tag thép số 4 được đặt đúng tâm chấm thép đã chia lại theo B/a.
- Ba họ móng gạch đã khoanh trong mẫu: MG1 lệch, MG2 cân, MG3 lệch nhiều bậc. Nhập bậc từ trên xuống dạng rộng x cao (mm), cách bằng dấu ;, nhập giằng/dầm, lót, nhô và cao độ; lưu cấu hình mới từ họ mẫu đang chọn. Đặt tuyến trên preview hoặc hai điểm CAD. Mặt bằng có nét từng bậc, mã MG, thống kê riêng. Khi xuất chi tiết tạo lại đường bao bậc/hatch/dim theo số bậc đang nhập; giữ tag và FIELD của mẫu. Thêm cấu hình không có nghĩa tự hiệu chuẩn một DWG mẫu khác.
- Schema 5 đọc 1–4. Không dùng 0.6.0 hoặc cũ hơn ghi ngược DWG đã nâng schema. Giữ lệnh, GUID và Manager tool ID; không thay bản đang cài bằng tay.
## Lịch sử 0.6.0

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
