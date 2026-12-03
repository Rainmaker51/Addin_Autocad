# StructuralDetails 0.7.0

Dùng với BeamSlab 0.9.0. Bổ sung nhóm nhãn **Ký hiệu sàn** trong kho nhãn mặt bằng: đăng ký block có ATT `CAO_DO`, `C_DAY_SAN`, giữ block động, trạng thái hiển thị, tỷ lệ, thuộc tính và layer gốc. Các nhóm dầm/móng tiếp tục dùng TCK, TD, CD.

Bộ xử lý dầm giữ riêng trục và độ lệch tâm cột, co kéo theo mép cột thực; không sinh số trục thay thế khi thiếu tên trục nguồn. Dùng lại bộ mẫu dầm geometry6 hiện tại, không cần đăng ký lại mẫu dầm.

Ký hiệu nguồn `QA_KH_COS CAO DO` từ bản sao `Mẫu mặt bằng kết cấu.dwg` được kiểm tra xuất/lưu/mở lại và đăng ký vào kho nhãn qua AnnotationStore. ID ổn định `f0dfcfc108ad4ad88ecf33dd4063e029`; trạng thái KH_MBKC, tỷ lệ 75. Kho chi tiết vẫn giữ đủ 24 mẫu đang dùng; mẫu ký hiệu là nhóm dữ liệu riêng trong `annotations`, không thay đổi 24 mẫu này.

Không sửa catalog Manager hoặc `_Installed` bằng tay. Nhập DLL mới vào đúng mục StructuralDetails đã có trong Manager; bản đang chạy trong AutoCAD chỉ đổi sau khi nạp phiên mới. Các quy tắc về xung đột tên tài nguyên vẫn giữ nguyên.
