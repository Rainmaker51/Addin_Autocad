# StructuralDetails 0.3.0

Thêm **Nhãn mặt bằng** để quản lý block ATT trình bày cấu kiện cho FoundationStrip 0.17.0. Dữ liệu nằm trong kho chi tiết kết cấu riêng, không dùng danh mục QA và không lẫn danh mục mẫu chi tiết mặt cắt.

1. Mở `SDKOPEN`, chọn kho `KHO-CHI-TIET-KET-CAU`, bấm **Nhãn mặt bằng**.
2. Chọn nhóm móng băng, dầm móng, dầm chân thang, móng gạch hoặc móng đơn; nhập tên.
3. **Đăng ký từ CAD**: chọn block có ATT `TCK`, `TD`, `CD`. Chọn nét chỉ mẫu nếu cần; Enter dùng nét bên trong block. Addin chụp mẫu, không sửa DWG soạn mẫu.
4. Chỉ đổi tên: chọn mẫu, sửa tên rồi **Lưu tên**; không chọn lại hình. ID và hình được giữ, tạo revision mới.
5. Sửa hình: **Mở bản sao mẫu**, chỉnh bản sao rồi **Cập nhật hình từ CAD**. Giữ tên block gốc.
6. **Ngừng dùng / khôi phục**: tắt hoặc bật khả năng chọn mẫu, giữ các revision cũ.

Mỗi nhóm có mẫu riêng dù cùng dùng tên `GC_MBKC`. FoundationStrip chọn các mẫu này trong **Tài nguyên CAD → Block ATT trình bày**. Layer block xuất và layer nét Polyline được chọn ở FoundationStrip; layer ATT nằm trong block mẫu.

Danh mục `annotations/catalog.json` có ID kho, revision và ID mẫu ổn định. Từng revision lưu `template.dwg` và `template.json` bất biến, kiểm tra SHA-256 và khóa ghi đồng thời. Đổi tên không sửa file hình cũ. Việc sửa kho không thay block một chiều đã xuất trong công trình.
