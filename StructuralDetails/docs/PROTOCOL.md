# Structural detail warehouse V1

## Plan annotation catalog from 0.3.0

Plan annotations use a separate `annotations/catalog.json`, schema 1, tied to the enclosing structural warehouse LibraryId. They never enter the section detail catalog or QA catalog. Each stable template ID has immutable `annotations/templates/<id>/rNNNNNN/template.dwg` and `template.json`, SHA-256 asset/spec hashes, group, original block name/handle, display ATT and prototype leader vectors. Supported groups: strip, beam, stair, brick and pad.

Batch publication checks the expected catalog revision, takes an exclusive write lock and atomically replaces the catalog after assets are complete. Rename publishes a new revision with identical asset bytes; retirement keeps history. Resolution validates paths, identity, revision and hashes. Consumers preserve the block name and internal attribute layers, fill only TCK/TD/CD and retain self-referencing display FIELDs. Exported annotations are independent snapshots, outside managed footing outputs.

## Móng đơn từ 0.2.0

`Recipe.Kind=pad`, `Category=pad`, `Family=pad-sloped/pad-flat`, `Form=center/edge/corner`. Sáu mẫu đã hiệu chuẩn có GeometryRevision=4 và PadObjects ánh xạ handles FIELD lưới, dim B và L. Source/Values gồm B, L, H, T, R, CX, CY, SLOPED, YARD0, YARDB; các mốc PY/CROSSX/CROSSY thuộc hiệu chuẩn nguồn. Không áp recipe pad lên DWG chưa hiệu chuẩn. Không đổi ATT/tag ghi chú gốc; số lưới hai chiều theo FIELD, giữ riêng bước đai và bước lưới đế. Đế không vát được chuẩn hóa hình trước khi đăng ký, cùng bố cục ghi chú mẫu vát.

Query mẫu MC đúng kích thước so thêm L, CX, CY và tham số hình/cao độ tương thích. Mẫu gốc vẫn tự kéo trong phạm vi khai báo. Thêm mẫu gốc qua quản lý loại mẫu và bộ thép của kho; consumer chỉ đọc revision/hash bất biến. Những mẫu MC ngoài cấu tạo đã hiệu chuẩn cần recipe tương ứng trước khi tự kéo.

`catalog.json`: Schema=1, LibraryId GUID, Revision, NextCode, lịch sử Items theo Id/Revision. Mỗi revision có DWG riêng, template.json và preview.json tại `templates/<id>/r000001/`. DWG/spec/preview có SHA-256; bản spec không chứa hash của chính nó, hash đó nằm ở catalog. Catalog chỉ giữ metadata gọn; preview đầy đủ nằm trong gói mẫu.

Định danh không phụ thuộc tên người dùng hoặc thứ tự trên DWG gốc. Chụp đối tượng bằng WblockCloneObjects vào database riêng mới tạo, lấy đủ closure FIELD và remap handles vai trò. Giữ nguyên tên định nghĩa gốc; không dùng MangleName. Recipe.GeometryRevision=2 đánh dấu mẫu đăng ký lại bằng engine sửa hatch/thép. File DWG gốc không nằm trên đường đọc runtime sau khi mẫu đã xuất.

Reader lọc nhóm/dạng/B dầm/họ/phạm vi H [MinH,MaxH) và B [MinB,MaxB]. Ưu tiên kích thước sẵn, sau đó khoảng cách tới kích thước gốc trong nhóm tương thích. ExactB/ExactH khóa kích thước. Fallback cho phép kéo khi chưa khớp. Mẫu ngừng dùng bị chặn kể cả liên kết revision cũ. Sai LibraryId, thay catalog trong lúc chọn, hash sai hoặc thiếu revision đều báo lỗi.

Đường dẫn asset bắt buộc nằm trong root, không có đường dẫn tuyệt đối/traversal/reparse directory. Có khóa ghi và so revision trước xuất/ngừng dùng; catalog thay bằng rename nguyên tử cùng volume (MoveFileEx REPLACE_EXISTING|WRITE_THROUGH). Không xóa đích trước khi rename. Khi ghi gói thất bại, bản catalog cũ giữ nguyên. Các phiên bản đã ghi đủ nhưng chưa được catalog công bố không được reader sử dụng. Với kho đồng bộ qua mạng, nên để một người xuất mẫu tại một thời điểm và đồng bộ xong trước khi máy khác cập nhật; khóa file cục bộ không thay khóa giao dịch liên máy của dịch vụ đồng bộ.

Recipe gồm loại fixed/grid/dynamic, điểm gốc X/Y, mốc nguồn và công thức đích, vai trò title/outline/note/tag4/chấm thép/rigid, liên kết ATT và dynamic properties. Biểu thức chỉ dùng số/tham số, + - * / và ngoặc; không chạy mã. Lớp thép tái tạo theo span nguồn; đường kính dựa DK nguồn, số chấm ngang theo B/A. Mẫu chứa cấu tạo khác cần khai báo đúng vai trò hoặc chuẩn bị mẫu riêng; không tự phát sinh thép hông/cấu tạo chưa có.

Job chứa snapshot recipe, hash DWG, ID/revision/spec hash, tham số xuất và tên. Đọc bằng worker net48 chạy trong AutoCAD Core, rồi nhập đồ thị block/FIELD vào bản vẽ đích bằng WblockCloneObjects với Ignore sau kiểm tra các định nghĩa có tên bị trùng. Không đổi tên layer/block/style/dim/linetype; không ghi đè nguồn đích. So sánh hình học/thuộc tính của định nghĩa, bỏ handle/owner/runtime cache và sai số dưới 1e-6; chữ căn lề so AlignmentPoint thay Position là cache dựng chữ. Anonymous *U/*D do AutoCAD quản lý. Mỗi block bao ngoài chi tiết mới được addin đặt ID riêng, không thay tên định nghĩa bên trong.

Hatch snapshot trước khi chỉnh mọi boundary, dựng ANSI31 trên polyline đã kéo bằng một hatch mới rồi SwapIdWith để giữ handle. Thanh/chấm dùng phép tịnh tiến và bố trí theo từng lớp, đường kính chỉ đổi theo DK đã khai báo; chặn nguồn lẫn cao độ trước khi tạo. Template H cao có thể dùng recipe/knot/schema thép khác mà reader không cần thay tên file hoặc sửa code. Consumer mới tự ánh xạ tham số vào giao thức này.
