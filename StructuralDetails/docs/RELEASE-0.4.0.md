# StructuralDetails 0.4.0

Bổ sung category `beam-slab`, hai recipe `beam-section` / `beam-line` và họ mẫu `beam-slab-section` / `beam-slab-line`. Category riêng ngăn add-in móng cũ chọn nhầm mẫu sàn; schema kho V1, ID/revision và lịch sử cũ được giữ.

Nút Nạp bộ mẫu dầm sàn đọc DWG nguồn theo chế độ chỉ đọc, nhận QA_KH_DAM/GC_CKDAM, gom một mẫu theo B/H thay cho nhiều mẫu tai. Họ dọc và mặt cắt dùng cùng bản chụp nguồn. Hiệu chuẩn hiện dành cho bộ mẫu đã cung cấp có hệ số tham số S=4. Chụp đầy đủ dependency FIELD; bỏ khung ô mẫu không liên quan; kiểm tra thay cốt/tai/nhịp và FIELD trước khi xuất vào kho.

Thân dầm được điều chỉnh theo B/H và lớp bảo vệ, tai theo cốt/dày trái-phải, một DK chung, đai theo vùng gia cường. Chi tiết dọc nhận danh sách nhịp/gối/B/H/cốt, q=Ltim–tim/4 làm tròn lên 100 từ tim gối; nhịp dưới 3000 nối suốt khi cùng DK/lớp/cốt. Thêm biểu mẫu Tai sàn / nhịp dầm và xuất thử.

Giữ nguồn CAD, ATT, FIELD và tên tài nguyên; phát hành asset/spec/preview bằng revision bất biến, checksum, khóa ghi và cập nhật danh mục nguyên tử. Lệnh bảo trì `CatalogTool --publish-beams` yêu cầu proof native/consumer, đối chiếu bộ mẫu và hash, sao lưu danh mục rồi cập nhật chỉ họ mẫu dầm sàn; không ngừng dùng mẫu móng cũ.

Co kéo toàn cụm thực hiện khi xuất/cập nhật theo tham số. Đường bao tai được dựng riêng, driver block động nguồn được giữ ẩn; chưa có tự tái dựng toàn cụm khi sửa grip thủ công trong CAD. Dầm cong dọc và cấu tạo khác mẫu cần hiệu chuẩn riêng. Không tự tính thiết kế thép. Candidate cần nghiệm thu GUI; không sửa catalog Manager hoặc bản cài.
