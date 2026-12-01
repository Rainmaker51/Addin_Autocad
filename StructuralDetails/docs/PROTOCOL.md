# Structural detail warehouse V1

`catalog.json`: Schema=1, LibraryId GUID, Revision, NextCode, lịch sử Items theo Id/Revision. Mỗi revision có DWG riêng, template.json và preview.json tại `templates/<id>/r000001/`. DWG/spec/preview có SHA-256; bản spec không chứa hash của chính nó, hash đó nằm ở catalog. Catalog chỉ giữ metadata gọn; preview đầy đủ nằm trong gói mẫu.

Định danh không phụ thuộc tên người dùng hoặc thứ tự trên DWG gốc. Chụp đối tượng bằng WblockCloneObjects, lấy đủ closure FIELD và remap handles vai trò. File DWG gốc không nằm trên đường đọc runtime sau khi mẫu đã xuất.

Reader lọc nhóm/dạng/B dầm/họ/phạm vi H [MinH,MaxH) và B [MinB,MaxB]. Ưu tiên kích thước sẵn, sau đó khoảng cách tới kích thước gốc trong nhóm tương thích. ExactB/ExactH khóa kích thước. Fallback cho phép kéo khi chưa khớp. Mẫu ngừng dùng bị chặn kể cả liên kết revision cũ. Sai LibraryId, thay catalog trong lúc chọn, hash sai hoặc thiếu revision đều báo lỗi.

Đường dẫn asset bắt buộc nằm trong root, không có đường dẫn tuyệt đối/traversal/reparse directory. Có khóa ghi và so revision trước xuất/ngừng dùng; catalog thay bằng rename nguyên tử cùng volume (MoveFileEx REPLACE_EXISTING|WRITE_THROUGH). Không xóa đích trước khi rename. Khi ghi gói thất bại, bản catalog cũ giữ nguyên. Các phiên bản đã ghi đủ nhưng chưa được catalog công bố không được reader sử dụng. Với kho đồng bộ qua mạng, nên để một người xuất mẫu tại một thời điểm và đồng bộ xong trước khi máy khác cập nhật; khóa file cục bộ không thay khóa giao dịch liên máy của dịch vụ đồng bộ.

Recipe gồm loại fixed/grid/dynamic, điểm gốc X/Y, mốc nguồn và công thức đích, vai trò title/outline/note/tag4/chấm thép/rigid, liên kết ATT và dynamic properties. Biểu thức chỉ dùng số/tham số, + - * / và ngoặc; không chạy mã. Lớp thép tái tạo theo span nguồn; đường kính dựa DK nguồn, số chấm ngang theo B/A. Mẫu chứa cấu tạo khác cần khai báo đúng vai trò hoặc chuẩn bị mẫu riêng; không tự phát sinh thép hông/cấu tạo chưa có.

Job chứa snapshot recipe, hash DWG, ID/revision/spec hash, tham số xuất và tên. Đọc bằng worker net48 chạy trong AutoCAD Core, rồi nhập đồ thị block/FIELD vào bản vẽ đích bằng WblockCloneObjects. Template H cao có thể dùng recipe/knot/schema thép khác mà reader không cần thay tên file hoặc sửa code. Consumer mới tự ánh xạ tham số vào giao thức này.
