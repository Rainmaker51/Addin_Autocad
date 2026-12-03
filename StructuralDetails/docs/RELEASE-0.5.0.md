# StructuralDetails 0.5.0

Dùng cùng BeamSlab 0.7.0. Quy tắc nghiệp vụ và cách dùng tại [BeamSlab 0.7.0](../../BeamSlab/docs/RELEASE-0.7.0.md).

- Hai lệnh nạp riêng trong bảng kho: **Nạp mặt cắt dầm phụ** và **Nạp mẫu dầm chính đầy đủ**. Mặt cắt chỉ giữ một mẫu gốc theo b220, kéo H; nét bê tông vẫn là block động gốc.
- Mẫu dọc mới geometry revision 5 lưu BeamAssembly cùng danh sách handle theo vai trò. Capture remap mọi handle vai trò và closure FIELD sang bản chụp. Đăng ký mẫu dọc từ DWG một cụm đầy đủ có công xôn, mặt cắt, trục và các tag nguồn; không hardcode handle/đường dẫn Desktop.
- Bộ dựng sao chép các đối tượng nguồn, co kéo theo mốc, hợp thanh gia cường, đánh số dùng lại theo dạng/kích thước và dựng danh sách mặt cắt tương ứng bằng các cụm nguồn.
- Giữ phần tai sàn mặt cắt dầm chính khi kéo H. Giữ các block đai cùng dim và công thức số lượng nguồn. FIELD từ tên dầm được liên kết về block master của chi tiết mới.
- Cập nhật cache hiển thị FIELD sau mỗi lượt đánh giá để các chuỗi master DK → tag thép → ghi chú mặt cắt đồng bộ trong cùng lần xuất.
- Không sửa asset/revision đã xuất. Mẫu cũ vẫn có lịch sử; BeamSlab mới yêu cầu mẫu beam-slab geometry revision 5. Các nhóm móng và nhãn không đổi schema.

Xuất thử nhịp/gối có thêm công xôn trái/phải tính từ tim gối. H lấy từ thông số thử, đồng nhất toàn dầm. Bước đai dầm chính cố định a150/a200 theo quy tắc đã chốt.
