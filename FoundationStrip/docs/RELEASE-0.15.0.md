# FoundationStrip 0.15.0 — điều chỉnh theo phiên tổng hợp 02/12/2026

## Di chuyển toàn bộ mặt bằng

Thay Đặt vị trí CAD bằng Di chuyển mặt bằng. Áp dụng bản nháp trước, chọn điểm gốc rồi điểm đích (hoặc nhập khoảng dịch trong prompt CAD). Dịch block hình học và tất cả output riêng của mặt bằng trong cùng transaction, cập nhật Origin/revision/signature và snapshot mặt bằng đã lưu. Không dựng lại hình khi dịch. Esc trước điểm đích không ghi dữ liệu. Transaction lỗi/abort không ghi dở. Host đọc lại dữ liệu sau Undo/Redo khi không có bản nháp chưa áp dụng.

Mặt bằng có bộ trục/đầu trục/dim trục do addin tạo riêng, đi theo khi di chuyển; trục nguồn được giữ nguyên làm tham chiếu. Bản cũ cần Áp dụng bằng phiên bản mới một lần để tạo bộ trục riêng. Chưa hỗ trợ đồng bộ vị trí khi MOVE block trực tiếp ngoài addin. Preview giữ hệ tọa độ nội bộ, vị trí CAD bằng tọa độ nội bộ cộng Origin; lấy tuyến CAD sau khi dịch sẽ trừ Origin trước khi tạo cấu kiện.

Kiểm tra layer có thông báo vai trò bị thiếu thay cho truy cập dictionary không kiểm soát. Ghi stack trace/action/revision vào `%LOCALAPPDATA%/FoundationStrip/diagnostics/last-error.txt` nếu action thất bại. Không khẳng định đây là nguyên nhân duy nhất của lỗi dictionary trong phiên cũ; chưa có stack trace từ phiên đó. Không phục hồi/ghi đè DWG công trình hoặc snapshot 18 cấu kiện trong đợt phát hành này.

## Công cụ vẽ và lấy tuyến

- Bỏ Chọn cấu kiện từ CAD trong Tiện ích; bỏ Chỉ tuyến CAD và Dầm theo điểm CAD khỏi giao diện.
- Lấy tuyến CAD đặt cạnh Vẽ Móng / Vẽ Dầm. Chọn nhóm (móng băng/gạch, dầm/chân thang), chọn loại và tham chiếu tim/mép trước khi quét. Cả đợt nhập là một hành động Undo bản nháp; lỗi bất kỳ tuyến nào hủy cả đợt. Nhớ nhóm nhập và loại đã dùng theo mặt bằng.
- Bảng chọn loại có Tim / Mép trái / Mép phải dầm hoặc giằng, minh họa hướng A → B. Chọn mép dịch tim nửa bề rộng về phía đối diện, không sửa loại gốc, phía mở đế hoặc phía lót. Móng đơn chọn tim/mép/góc cột làm điểm đặt, tách khỏi vị trí cột giữa/biên/góc trên đế.
- Bỏ nút Di chuyển/Dịch nhãn trên preview. Kéo trực tiếp nhãn để đổi offset riêng; điểm nắm giữa di chuyển cấu kiện, điểm hai đầu kéo dài/rút ngắn. Giữ Undo/Redo bản nháp.
- Đảo phía móng gạch chuyển vào Thông số, chỉ hiện khi chọn móng gạch lệch. Đổi phía không sửa loại gốc/tuyến/chiều dài/cao độ.

## Bố trí tự động và nền

- Hai khoảng mép cột X/Y mặc định 110 mm; loại biên/giữa hiển thị đúng tên.
- Polyline đường bao kín, không tự cắt; cạnh theo tuyến trục và được lệch ra ngoài 0–110 mm. Addin quy về các trục tương ứng trước khi chia nhịp/phân loại biên/giữa. Không kéo đầu/cuối móng tới cạnh khung lệch. Lệch quá 110 mm/vào trong/khác hướng báo cạnh, trục gần nhất và khoảng lệch. Biên dạng lõm vẫn cần theo các nhịp trục hợp lệ.
- Đổi nhãn thành Bố trí lại cả móng đã chỉnh riêng, mặc định không tích; tích sẽ hiện số móng bị tác động, giữ cấu kiện vẽ thủ công.
- Nền thay đổi: hỏi bỏ liên kết nền cũ để tiếp tục hoặc hủy để chọn lại. Chỉ khi đồng ý mới xóa liên kết trong candidate; nếu Apply lỗi, bản nháp và dữ liệu CAD giữ nguyên. Không tự di chuyển móng theo nền. Nếu đối tượng đồng thời là nguồn trục, kiểm tra nguồn trục vẫn yêu cầu Cập nhật trục.

## Móng đơn và bước thép

Tạo/sửa loại móng đơn có đế vát/không vát; cột giữa/biên/góc; B/L, cột/cổ theo hai phương, hướng mở, dày mép/chân, lót và đầu/cuối. Đặt theo tim cột mặc định, mép/góc là tùy chọn điểm đặt. Phía cột ở biên không nhô lót, góc không nhô hai cạnh; preview tiết diện thể hiện đế vát. Kế thừa sáu mẫu MC của StructuralDetails 0.2.0, không đăng ký lại mẫu hay sửa kho.

Bỏ Bước thép chung và ô bước trong Thông số riêng. Thêm cột Bước thép (mm) sửa trực tiếp trong bảng xuất. Mặc định lấy Source.A từ mẫu mỗi dòng, không lưu giá trị tự động thành override. Nhập để chỉnh riêng; xóa về theo mẫu. Worker nhận A hiệu lực từ cùng mẫu đã kiểm tra hash. Mỗi dòng một mã nên chỉnh cho toàn bộ thành viên cùng mã; khác bước cần đánh số lại thành mã khác. Không dùng settings.Spacing cũ làm mặc định cho toàn bộ bảng.

## Kiểm thử và triển khai

Xem manifest và validation của build tương ứng; không coi kiểm thử WPF/Core là nghiệm thu chuột toàn luồng qua Manager/Ribbon/UCS/DPI hoặc máy thứ hai. Kiểm thử trên fixture riêng; giữ nguyên mẫu/kho/DWG công trình. Dùng Cập nhật file trong đúng mục FoundationStrip hiện có của Manager; không đổi catalog hoặc _Installed bằng tay. Không yêu cầu thay StructuralDetails 0.2.0 trong đợt này. Schema9 được giữ, thêm thuộc tính tùy chọn tương thích.
