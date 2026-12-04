# BeamSlab 0.10.1

Sửa lỗi `The given key was not present in the dictionary` khi Áp dụng vào CAD sau khi chỉnh ô chờ. Nếu mọi biên ô chờ bị dầm che, Scene không xuất nét role `opening`, nhưng ký hiệu vát/hatch vẫn xuất các đường trên layer này. Danh sách tài nguyên trước đây chỉ lấy từ Scene nên bỏ sót layer biên ô chờ.

Danh sách tài nguyên nay bao gồm layer `opening` khi có xuất hatch/ký hiệu ô chờ, kể cả khi Scene không có nét biên ô chờ. Kiểm tra đầy đủ tài nguyên trước khi sửa hình CAD; tài nguyên thiếu được báo bằng tên tiếng Việt và hướng dẫn chọn/lưu trong Tài nguyên CAD.

Kiểm thử AutoCAD Core Console trên fixture riêng: ô chờ có toàn bộ biên nằm trong dầm, nhập đúng các tài nguyên thực sự yêu cầu, xuất lần đầu, đổi tên sang Ô THÔNG TẦNG và đổi hai độ vát, áp dụng lại và kiểm tra nhãn/dữ liệu đã lưu. Thiếu layer ô chờ được báo rõ; rollback của mặt bằng vẫn được kiểm tra. Toàn bộ bộ kiểm tra mặt bằng đạt 160 phép thử. Không dùng DWG công trình làm fixture; chưa xác nhận thao tác trên bản vẽ đang mở của người dùng.

Candidate chưa tự kích hoạt trong Manager; dùng Cập nhật file của add-in Dầm sàn để chọn DLL mới. Không cần đăng ký lại mẫu chi tiết hoặc chuyển đổi dữ liệu DWG.
