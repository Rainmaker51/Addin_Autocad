# StructuralDetails 0.6.0

Bản sửa hiện tại giữ số 0.6.0 theo yêu cầu người dùng, dùng đồng bộ với BeamSlab 0.6.0 build mới. Gói build cũ vẫn giữ nguyên. Bộ xử lý geometry 6 nhận thêm loại gối cột/dầm đỡ; chỉ gối cột có vùng L/4 và nét cắt cột. Mỗi đầu thanh gia cường không móc có đúng một nét ngắt đúng hướng; dim H đầu phải dịch thêm 100 mm và giữ điểm đo. Không cần đăng ký lại mẫu geometry 6 hiện hành.

Giữ các đối tượng rời của mẫu dọc, gồm thép dưới, ngắt gia cường và ngắt cột; dim đầu dầm, mặt cắt gọn đều, căn giữa ghi chú đai sau FIELD. Tạo instance mới cho block động vị trí cắt. Cốt dầm phụ hiển thị +3.900 và liên kết FIELD với ghi chú dầm.

Danh sách và số lượng mẫu chỉ tính revision hiện hành của ID đang dùng.

Đợt bảo trì theo yêu cầu người dùng: cập nhật hai mẫu dầm đang dùng bằng stable ID, giữ đủ 24 mẫu hiện hành. Xóa vĩnh viễn các ID ngừng dùng, revision cũ và bản sao phục hồi trong kho kết cấu. Giữ nguyên thư viện annotations, DWG nguồn, kho QA và các gói DLL đã niêm phong. Lựa chọn revision cũ ở consumer được làm mới về hiện hành theo cơ chế có sẵn.

Kiểm tra trên bản sao DWG Desktop; không sửa file mẫu gốc. Kết quả native, dữ liệu hình học và các DWG minh chứng nằm trong validation của build.
