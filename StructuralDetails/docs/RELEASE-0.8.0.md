# StructuralDetails 0.8.0

- ATT CD của chi tiết dầm chính/phụ làm tròn gần nhất theo bước 10 mm, đúng giữa làm tròn lên; hình học và FIELD thanh thép giữ chiều dài thực.
- Bộ chèn BeamDetailPlacement nhận tùy chọn cô lập tài nguyên, chỉ dùng cho xuất một DWG riêng. AutoCAD MangleName và IdMapping giữ các định nghĩa cùng tên khác nhau và remap FIELD. Chèn vào bản vẽ hiện tại vẫn kiểm tra xung đột, không ghi đè tài nguyên của người dùng.
- Protocol/schema kho, ID mẫu, revision và bộ mẫu giữ nguyên. BeamSlab 0.11.0 liên kết cùng nguồn native/protocol; không cần nạp lại mẫu.
- Kết quả native/protocol và bằng chứng cụ thể nằm trong manifest. Candidate chưa kích hoạt qua Manager; các giới hạn mẫu của 0.7.0 giữ nguyên.
