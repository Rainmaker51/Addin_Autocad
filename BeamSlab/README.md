# BeamSlab 0.10.0 — Dầm sàn kết cấu

[Điều chỉnh 0.10.0](docs/RELEASE-0.10.0.md): tách tuyến độc lập, mã tầng, nhãn 200, CHITIET, khung không scale/không chặn quá khổ, ô chờ theo mẫu và màu cao độ preview. Giữ StructuralDetails 0.7.0.

[Thay đổi và cách dùng 0.9.0](docs/RELEASE-0.9.0.md). Dùng cùng StructuralDetails 0.7.0: danh sách tầng trong DWG, phân loại dầm, gối lệch tim, tag ATT và bố cục khung chi tiết.

0.7.0: [Triển khai bằng cụm CAD mẫu](docs/RELEASE-0.7.0.md), dùng cùng StructuralDetails 0.5.0. Dầm chính b220 nhiều nhịp/công xôn; dầm phụ giữ block động gốc.

[Tổng hợp điều chỉnh bản 0.6.0](docs/RELEASE-0.6.0.md).

Ứng viên mặt bằng cho AutoCAD 2021 x64 và .NET Framework 4.8. Mã và dữ liệu lưu trong DWG độc lập với FoundationStrip. [Đặc tả](docs/SPEC.md) mô tả đầy đủ các hành vi dự kiến.

## Lần chạy thử

1. Nhập gói qua CAD Tool Manager. Chỉ ghim **BSOPEN** để mở Palette. **BSACTION** điều phối thao tác từ Palette.
2. Dùng DWG Model theo mm hoặc không khai đơn vị. Mở **Tài nguyên CAD**, đọc kho, gán và lưu các layer, kiểu chữ và hatch cần dùng.
3. Chọn **Nguồn CAD → Quét nhận trục**. Chọn layer tim trục nếu vùng quét chứa nhiều layer. Nhập cốt mặt trên và chiều dày sàn mặc định, bấm **Bố trí tự động**. Dầm giữa bám tim trục, dầm bao bám mép ngoài trục.
4. Vẽ bổ sung dầm trên preview hoặc chọn tuyến Line/ARC/polyline 2D bằng **Lấy tuyến CAD**. Dầm chia kín khoang thì ô sàn tự tách. Khi xóa dầm ngăn, các ô tự liền và thống nhất cốt/chiều dày theo vùng chồng lấn lớn nhất. Xóa ô sàn không lưu vùng cấm; thêm dầm tạo khoang kín sẽ tạo lại sàn.
5. Trong **Vẽ Sàn**, dùng đường bao sàn, chọn ô chờ và chỉnh cốt hoặc chiều dày riêng theo ô. Chạy **Kiểm tra**, sau đó **Áp dụng vào CAD**. Lưu DWG để giữ kết quả.

## Phạm vi ứng viên

- Đã có Palette riêng, thao tác quét trục, bố trí dầm và sàn, lưu tầng riêng, chỉnh dầm/ô, nét thấy/nét khuất, nhãn lặp, chọn tài nguyên qua Reader V1, xuất bảng CSV và ghi đầu ra thuộc mặt bằng.
- Cung dầm CAD giữ hình học giải tích khi ghi các mép dầm. Phần dò khoang dùng biên xấp xỉ với dung sai hình học. Cần nghiệm thu thêm lưới trục có phạm vi lõm hoặc trục cục bộ phức tạp, các trường hợp biên cong tiếp xúc hẹp và tổ hợp giao nhiều cao độ.
- Hình học được cập nhật trong block gốc. Nhãn và bảng liên kết riêng trong Model, giữ vị trí trình bày khi áp dụng lại. Menu Khôi phục có kết nối lại, đổi điểm chèn, nhãn/bảng về mặc định, dựng lại hình và xóa để làm lại.
- Có xuất chi tiết dầm qua kho StructuralDetails; có xuất block ATT theo mẫu trình bày; chưa có xuất XLSX. Cần đối chiếu bản ứng viên với tiêu chí trong đặc tả khi nghiệm thu thao tác GUI qua Manager.

## Build và kiểm tra

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File BeamSlab/tools/Build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File BeamSlab/tools/Test-Native.ps1
```

Kiểm tra native dùng bản sao DWG trắng trong phiên riêng. Các kiểm tra dùng tài nguyên fixture để xác minh hình học và DWG; nghiệm thu liên kết với kho thật, Manager, Ribbon và thao tác chuột trong AutoCAD GUI là bước riêng.
